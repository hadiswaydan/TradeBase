using TradeBase.Orders.Application.Checkout;
using TradeBase.Orders.Application.Orders;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Orders.UnitTests.Application;

/// <summary>One set of fakes plus a factory per handler, like Inventory's <c>InventoryWorld</c>.</summary>
internal sealed class OrdersWorld
{
    public FakeQuoteRepository Quotes { get; } = new();

    public FakeOrderRepository Orders { get; } = new();

    public FakeProductCatalog Catalog { get; } = new();

    public FakeInventoryService Inventory { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public TestClock Clock { get; } = new();

    public Guid CustomerId { get; } = SharedKernel.Ids.CustomerId.New().Value;

    public RequestQuoteHandler RequestQuote() => new(new RequestQuoteValidator(), Catalog, Inventory, Quotes, UnitOfWork, Clock);

    public AcceptQuoteHandler AcceptQuote() => new(Quotes, Orders, Catalog, Inventory, UnitOfWork, Clock);

    public RejectQuoteHandler RejectQuote() => new(Quotes, UnitOfWork, Clock);

    public CancelOrderHandler CancelOrder() => new(Orders, Inventory, UnitOfWork, Clock);

    public ExpireOrderHandler ExpireOrder() => new(Orders, Inventory, UnitOfWork, Clock);

    public ConfirmOrderPaymentHandler ConfirmPayment() => new(Orders, Clock);

    /// <summary>Requests a quote for these lines and returns its ID; fails the test if it can't.</summary>
    public async Task<Guid> QuoteAsync(params (ProductId Product, int Quantity)[] lines)
    {
        var result = await RequestQuote().HandleAsync(
            new RequestQuoteCommand(CustomerId, lines.Select(line => new CheckoutLineInput(line.Product.Value, line.Quantity)).ToList()),
            CancellationToken.None);
        return result.Value.QuoteId;
    }

    public Task<TradeBase.SharedKernel.Results.Result<AcceptQuoteResponse>> AcceptAsync(Guid quoteId) =>
        AcceptQuote().HandleAsync(new AcceptQuoteCommand(quoteId, CustomerId, TestData.User.Value), CancellationToken.None);
}
