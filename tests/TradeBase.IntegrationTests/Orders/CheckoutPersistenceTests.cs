using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.Catalog.Application.Products;
using TradeBase.Inventory.Application.Abstractions;
using TradeBase.Inventory.Application.Queries;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Application.Checkout;
using TradeBase.Orders.Application.Orders;
using TradeBase.IntegrationTests.Outbox;
using TradeBase.Orders.Application.Queries;
using TradeBase.Orders.Contracts;
using TradeBase.Orders.Contracts.IntegrationEvents;
using TradeBase.Orders.Domain.Orders;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.IntegrationTests.Orders;

/// <summary>
/// Checkout end to end through real SQL Server, across three modules. Tests share one database,
/// so each creates its own products; a product another test never stocked is available nowhere
/// else, so warehouse selection only ever sees this test's warehouses.
/// </summary>
public class CheckoutPersistenceTests(OrdersDatabaseFixture database) : IClassFixture<OrdersDatabaseFixture>
{
    private readonly Guid _customer = Guid.CreateVersion7();

    // The customer's user who places, cancels and pays, for the order's history.
    private readonly Guid _user = Guid.CreateVersion7();

    [Fact]
    public async Task AcceptingAQuote_SavesTheOrder_AndReservesItsStock_InOneCommit()
    {
        var warehouse = await database.RegisterWarehouseAsync();
        var keyboard = await database.CreateProductAsync(50m);
        await database.ReceiveAsync(warehouse, keyboard, 6);

        var quote = await RequestQuoteAsync(_customer, (keyboard, 10));
        Assert.Equal(6, quote.Lines.Single().Offered);

        var accepted = await AcceptAsync(_customer, quote.QuoteId);
        Assert.True(accepted.Value.OrderPlaced);

        var order = await database.InScopeAsync(services => services.GetRequiredService<GetOrderHandler>()
            .HandleAsync(accepted.Value.OrderId!.Value, _customer, CancellationToken.None));
        Assert.Equal("PendingPayment", order.Value.Status);
        Assert.Equal(300m, order.Value.Total);
        Assert.Equal(warehouse.Value, order.Value.WarehouseId);
        var item = Assert.Single(order.Value.Items);
        Assert.Equal((6, 50m, 300m), (item.Quantity, item.UnitPrice, item.LineTotal));
        Assert.Equal("PendingPayment", Assert.Single(order.Value.History).To);

        // Inventory's side of the same transaction.
        var stock = await StockAsync(warehouse, keyboard);
        Assert.Equal((6, 6, 0), (stock.OnHand, stock.Reserved, stock.Available));

        var closed = await GetQuoteAsync(_customer, quote.QuoteId);
        Assert.Equal("Accepted", closed.Status);
        Assert.Equal(accepted.Value.OrderId, closed.OrderId);

        // The outbox's side of the same transaction (OB2).
        var orderPlaced = Assert.IsType<OrderPlacedIntegrationEvent>(
            Assert.Single(await OutboxContents.EventsMentioningAsync(database.Services, _customer)));
        Assert.Equal(accepted.Value.OrderId, orderPlaced.OrderId);
        Assert.Equal((300m, "EUR"), (orderPlaced.Total, orderPlaced.Currency));
    }

    [Fact]
    public async Task AQuoteMadeStale_ByAnotherOrder_IsRefreshed_NotShrunk()
    {
        // domain-decisions.md, "Concurrency exercise": offered 6, someone else takes 4, accept.
        var warehouse = await database.RegisterWarehouseAsync();
        var keyboard = await database.CreateProductAsync(50m);
        await database.ReceiveAsync(warehouse, keyboard, 6);

        var mine = await RequestQuoteAsync(_customer, (keyboard, 6));
        var theirs = await RequestQuoteAsync(Guid.CreateVersion7(), (keyboard, 4));
        Assert.True((await AcceptAsync(theirs.CustomerId, theirs.QuoteId)).Value.OrderPlaced);

        var result = await AcceptAsync(_customer, mine.QuoteId);

        Assert.False(result.Value.OrderPlaced);
        Assert.Equal(2, result.Value.RefreshedQuote!.Lines.Single().Offered);
        Assert.Equal("Superseded", (await GetQuoteAsync(_customer, mine.QuoteId)).Status);
        Assert.Equal(4, (await StockAsync(warehouse, keyboard)).Reserved);
    }

    [Fact]
    public async Task APriceChangeAfterTheQuote_RefreshesIt()
    {
        var warehouse = await database.RegisterWarehouseAsync();
        var keyboard = await database.CreateProductAsync(50m);
        await database.ReceiveAsync(warehouse, keyboard, 6);
        var quote = await RequestQuoteAsync(_customer, (keyboard, 2));

        await database.InScopeAsync(services => services.GetRequiredService<ChangeProductPriceHandler>()
            .HandleAsync(new ChangeProductPriceCommand(keyboard.Value, 60m), CancellationToken.None));
        var result = await AcceptAsync(_customer, quote.QuoteId);

        Assert.Equal(120m, result.Value.RefreshedQuote!.OfferedTotal);
        Assert.Equal(0, (await StockAsync(warehouse, keyboard)).Reserved);
    }

    [Fact]
    public async Task TwoAcceptsOfTheSameQuoteAtOnce_ProduceOneOrder()
    {
        var warehouse = await database.RegisterWarehouseAsync();
        var keyboard = await database.CreateProductAsync(50m);
        await database.ReceiveAsync(warehouse, keyboard, 10);
        var quote = await RequestQuoteAsync(_customer, (keyboard, 3));

        // Each runs in its own scope; the loser's commit fails (row version or unique index)
        // and the runner retries it, which then finds the quote accepted.
        var results = await Task.WhenAll(
            AcceptThroughRunnerAsync(_customer, quote.QuoteId),
            AcceptThroughRunnerAsync(_customer, quote.QuoteId));

        Assert.All(results, result => Assert.True(result.Value.OrderPlaced));
        Assert.Equal(results[0].Value.OrderId, results[1].Value.OrderId);
        Assert.Equal(3, (await StockAsync(warehouse, keyboard)).Reserved);

        // The loser's OrderPlaced was rolled back with its order: one order, one event.
        Assert.Single(await OutboxContents.EventsMentioningAsync(database.Services, _customer));
    }

    [Fact]
    public async Task Cancelling_GivesTheStockBack_AndRecordsTheHistory()
    {
        var (warehouse, keyboard, orderId) = await PlaceOrderAsync(quantity: 4);

        var cancelled = await database.InScopeAsync(services => services.GetRequiredService<CancelOrderHandler>()
            .HandleAsync(new CancelOrderCommand(orderId, _customer, _user), CancellationToken.None));

        Assert.True(cancelled.IsSuccess);
        Assert.Equal(0, (await StockAsync(warehouse, keyboard)).Reserved);
        var order = await database.InScopeAsync(services => services.GetRequiredService<GetOrderHandler>()
            .HandleAsync(orderId, _customer, CancellationToken.None));
        Assert.Equal(["PendingPayment", "Cancelled"], order.Value.History.Select(entry => entry.To));
    }

    [Fact]
    public async Task TheWorker_FindsOverdueOrders_ExpiresThem_AndReleasesTheirStock()
    {
        var (warehouse, keyboard, orderId) = await PlaceOrderAsync(quantity: 4);

        database.Clock.Offset = Order.PaymentWindow + TimeSpan.FromMinutes(1);
        try
        {
            var overdue = await database.Runner.RunAsync<ListOverdueOrdersHandler, IReadOnlyList<Guid>>(
                handler => handler.HandleAsync(1000, CancellationToken.None));
            Assert.Contains(orderId, overdue);

            var expired = await database.Runner.RunAsync<ExpireOrderHandler, Result<bool>>(
                handler => handler.HandleAsync(orderId, CancellationToken.None));
            Assert.True(expired.Value);
        }
        finally
        {
            database.Clock.Offset = TimeSpan.Zero;
        }

        Assert.Equal(0, (await StockAsync(warehouse, keyboard)).Reserved);
        var order = await database.InScopeAsync(services => services.GetRequiredService<GetOrderHandler>()
            .HandleAsync(orderId, _customer, CancellationToken.None));
        Assert.Equal("Expired", order.Value.Status);
    }

    [Fact]
    public async Task PaymentAndCancellationRacing_OnlyOneCanWin()
    {
        // D3: the order's row version. Payments loads and confirms; meanwhile the customer
        // cancels and commits first; Payments' commit must then fail instead of overwriting.
        var (_, _, orderId) = await PlaceOrderAsync(quantity: 1);

        await using var paymentScope = database.Services.CreateAsyncScope();
        var orders = paymentScope.ServiceProvider.GetRequiredService<IOrderService>();
        Assert.True((await orders.ConfirmPaymentAsync(new OrderId(orderId), new UserId(_user), CancellationToken.None)).IsSuccess);

        var cancelled = await database.InScopeAsync(services => services.GetRequiredService<CancelOrderHandler>()
            .HandleAsync(new CancelOrderCommand(orderId, _customer, _user), CancellationToken.None));
        Assert.True(cancelled.IsSuccess);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            paymentScope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ACustomersOrderList_ShowsOnlyTheirOrders_NewestFirst()
    {
        var (_, _, first) = await PlaceOrderAsync(quantity: 1);
        var (_, _, second) = await PlaceOrderAsync(quantity: 2);

        var page = await database.InScopeAsync(services => services.GetRequiredService<ListCustomerOrdersHandler>()
            .HandleAsync(new ListCustomerOrdersQuery(_customer), CancellationToken.None));

        Assert.Equal([second, first], page.Value.Items.Select(order => order.OrderId));
        Assert.Equal(1, page.Value.Items[0].ItemCount);
    }

    private async Task<(WarehouseId Warehouse, ProductId Product, Guid OrderId)> PlaceOrderAsync(int quantity)
    {
        var warehouse = await database.RegisterWarehouseAsync();
        var product = await database.CreateProductAsync(10m);
        await database.ReceiveAsync(warehouse, product, 10);
        var quote = await RequestQuoteAsync(_customer, (product, quantity));
        var accepted = await AcceptAsync(_customer, quote.QuoteId);
        return (warehouse, product, accepted.Value.OrderId!.Value);
    }

    private async Task<QuoteDetails> RequestQuoteAsync(Guid customer, params (ProductId Product, int Quantity)[] lines)
    {
        var result = await database.InScopeAsync(services => services.GetRequiredService<RequestQuoteHandler>()
            .HandleAsync(
                new RequestQuoteCommand(customer, lines.Select(line => new CheckoutLineInput(line.Product.Value, line.Quantity)).ToList()),
                CancellationToken.None));
        return result.Value;
    }

    private Task<Result<AcceptQuoteResponse>> AcceptAsync(Guid customer, Guid quoteId) =>
        database.InScopeAsync(services => services.GetRequiredService<AcceptQuoteHandler>()
            .HandleAsync(new AcceptQuoteCommand(quoteId, customer, _user), CancellationToken.None));

    private Task<Result<AcceptQuoteResponse>> AcceptThroughRunnerAsync(Guid customer, Guid quoteId) =>
        database.Runner.RunAsync<AcceptQuoteHandler, Result<AcceptQuoteResponse>>(
            handler => handler.HandleAsync(new AcceptQuoteCommand(quoteId, customer, _user), CancellationToken.None));

    private async Task<QuoteDetails> GetQuoteAsync(Guid customer, Guid quoteId) =>
        (await database.InScopeAsync(services => services.GetRequiredService<GetQuoteHandler>()
            .HandleAsync(quoteId, customer, CancellationToken.None))).Value;

    private async Task<StockLevel> StockAsync(WarehouseId warehouse, ProductId product)
    {
        var stock = await database.InScopeAsync(services => services.GetRequiredService<GetWarehouseStockHandler>()
            .HandleAsync(warehouse.Value, CancellationToken.None));
        return stock.Value.Single(level => level.ProductId == product.Value);
    }
}
