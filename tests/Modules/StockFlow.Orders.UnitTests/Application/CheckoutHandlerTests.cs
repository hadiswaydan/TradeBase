using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Inventory.Contracts;
using StockFlow.Orders.Application;
using StockFlow.Orders.Application.Checkout;
using StockFlow.Orders.Domain.Common;
using StockFlow.Orders.Domain.Quotes;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Orders.UnitTests.Application;

public class CheckoutHandlerTests
{
    private readonly OrdersWorld _world = new();
    private readonly ProductId _keyboard = ProductId.New();
    private readonly ProductId _monitor = ProductId.New();
    private readonly WarehouseId _warehouse = WarehouseId.New();

    public CheckoutHandlerTests()
    {
        _world.Catalog.Set(_keyboard, 50m);
        _world.Catalog.Set(_monitor, 200m);
        _world.Inventory.SetStock(_warehouse, 1, _keyboard, 6);
        _world.Inventory.SetStock(_warehouse, 1, _monitor, 0);
    }

    [Fact]
    public async Task RequestQuote_OffersWhatTheWarehouseHas_AndReservesNothing()
    {
        var result = await _world.RequestQuote().HandleAsync(
            new RequestQuoteCommand(_world.CustomerId, [new(_keyboard.Value, 10), new(_monitor.Value, 3)]),
            CancellationToken.None);

        var quote = result.Value;
        Assert.Equal("Open", quote.Status);
        Assert.Equal(_warehouse.Value, quote.WarehouseId);
        Assert.Equal([(10, 6), (3, 0)], quote.Lines.Select(line => (line.Requested, line.Offered)));
        Assert.Equal(300m, quote.OfferedTotal);
        Assert.Single(_world.Quotes.Quotes);
        Assert.Empty(_world.Inventory.Reservations);
        Assert.Equal(1, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task RequestQuote_ForAnUnknownProduct_IsNotFound()
    {
        var result = await _world.RequestQuote().HandleAsync(
            new RequestQuoteCommand(_world.CustomerId, [new(Guid.CreateVersion7(), 1)]),
            CancellationToken.None);

        Assert.Equal("Orders.ProductNotFound", result.Error.Code);
    }

    [Fact]
    public async Task RequestQuote_WhenNothingIsAvailable_FailsAndSavesNothing()
    {
        var result = await _world.RequestQuote().HandleAsync(
            new RequestQuoteCommand(_world.CustomerId, [new(_monitor.Value, 3)]),
            CancellationToken.None);

        Assert.Equal(OrdersErrors.NothingAvailable, result.Error);
        Assert.Empty(_world.Quotes.Quotes);
        Assert.Equal(0, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task RequestQuote_WithTheSameProductTwice_IsAValidationError()
    {
        var result = await _world.RequestQuote().HandleAsync(
            new RequestQuoteCommand(_world.CustomerId, [new(_keyboard.Value, 1), new(_keyboard.Value, 2)]),
            CancellationToken.None);

        Assert.Equal(ErrorKind.Validation, result.Error.Kind);
    }

    [Fact]
    public async Task Accept_WhenNothingChanged_PlacesTheOrder_AndReservesTheOfferedQuantities()
    {
        var quoteId = await _world.QuoteAsync((_keyboard, 10), (_monitor, 3));

        var result = await _world.AcceptAsync(quoteId);

        Assert.True(result.Value.OrderPlaced);
        var order = Assert.Single(_world.Orders.Orders);
        Assert.Equal(result.Value.OrderId, order.Id.Value);

        // Spec 1.3.7 and 1.3.10: the monitor (offered 0) is left out; the order has the 6 accepted, not the 10 asked.
        var item = Assert.Single(order.Items);
        Assert.Equal((_keyboard, 6), (item.ProductId, item.Quantity));
        Assert.Equal([new StockLine(_keyboard, 6)], _world.Inventory.Reservations[order.Id]);

        var quote = _world.Quotes.Quotes.Single();
        Assert.Equal(QuoteStatus.Accepted, quote.Status);
        Assert.Equal(order.Id, quote.OrderId);

        // One commit for the quote, one for "order + reservation + quote accepted" together.
        Assert.Equal(2, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Accept_AfterSomeoneElseReserved_ReturnsARefreshedQuote_AndPlacesNoOrder()
    {
        // Spec section 10: offered 6; another customer reserves 4; the first customer accepts.
        var quoteId = await _world.QuoteAsync((_keyboard, 10));
        _world.Inventory.SetStock(_warehouse, 1, _keyboard, 2);

        var result = await _world.AcceptAsync(quoteId);

        Assert.False(result.Value.OrderPlaced);
        var refreshed = result.Value.RefreshedQuote!;
        Assert.Equal(2, refreshed.Lines.Single().Offered);
        Assert.Empty(_world.Orders.Orders);
        Assert.Empty(_world.Inventory.Reservations);

        // The old quote did not silently become a 2-keyboard order: it points to the new one.
        var old = _world.Quotes.Quotes.Single(quote => quote.Id.Value == quoteId);
        Assert.Equal(QuoteStatus.Superseded, old.Status);
        Assert.Equal(refreshed.QuoteId, old.SupersededBy!.Value);
    }

    [Fact]
    public async Task Accept_AfterAPriceChange_ReturnsARefreshedQuote_AtTheNewPrice()
    {
        var quoteId = await _world.QuoteAsync((_keyboard, 6));
        _world.Catalog.Set(_keyboard, 55m);

        var result = await _world.AcceptAsync(quoteId);

        Assert.Equal(55m, result.Value.RefreshedQuote!.Lines.Single().UnitPrice);
        Assert.Empty(_world.Orders.Orders);
    }

    [Fact]
    public async Task Accept_WhenInventoryRefusesAtTheLastMoment_AlsoRefreshes()
    {
        // Orders' read said 6 were available; by the time Inventory checked, someone took some.
        var quoteId = await _world.QuoteAsync((_keyboard, 6));
        _world.Inventory.NextReserveFails = Error.BusinessRule(InventoryErrorCodes.InsufficientStock, "Not enough.");

        var result = await _world.AcceptAsync(quoteId);

        Assert.NotNull(result.Value.RefreshedQuote);
        Assert.Empty(_world.Orders.Orders);
    }

    [Fact]
    public async Task Accept_Twice_ReturnsTheSameOrder()
    {
        var quoteId = await _world.QuoteAsync((_keyboard, 6));

        var first = await _world.AcceptAsync(quoteId);
        var second = await _world.AcceptAsync(quoteId);

        Assert.Equal(first.Value.OrderId, second.Value.OrderId);
        Assert.Single(_world.Orders.Orders);
        Assert.Single(_world.Inventory.Reservations);
    }

    [Fact]
    public async Task Accept_AfterFiveMinutes_FailsAsExpired()
    {
        var quoteId = await _world.QuoteAsync((_keyboard, 6));
        _world.Clock.Advance(CheckoutQuote.ValidFor + TimeSpan.FromSeconds(1));

        var result = await _world.AcceptAsync(quoteId);

        Assert.Equal(OrdersErrors.QuoteExpired, result.Error);
    }

    [Fact]
    public async Task Accept_SomeoneElsesQuote_LooksLikeItDoesNotExist()
    {
        var quoteId = await _world.QuoteAsync((_keyboard, 6));

        var result = await _world.AcceptQuote().HandleAsync(
            new AcceptQuoteCommand(quoteId, Guid.CreateVersion7(), TestData.User.Value),
            CancellationToken.None);

        Assert.Equal("Orders.QuoteNotFound", result.Error.Code);
    }

    [Fact]
    public async Task Accept_LosingTheOneOrderPerQuoteRace_AsksForARetry()
    {
        var quoteId = await _world.QuoteAsync((_keyboard, 6));
        _world.UnitOfWork.FailWith = new UniqueConstraintViolationException(
            OrdersConstraints.OrderPerQuoteIndex,
            new InvalidOperationException("duplicate"));

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _world.AcceptAsync(quoteId));
    }

    [Fact]
    public async Task Reject_ClosesTheQuote()
    {
        var quoteId = await _world.QuoteAsync((_keyboard, 6));

        var result = await _world.RejectQuote().HandleAsync(new RejectQuoteCommand(quoteId, _world.CustomerId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(QuoteStatus.Rejected, _world.Quotes.Quotes.Single().Status);
    }
}
