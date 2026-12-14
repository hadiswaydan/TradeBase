using StockFlow.Orders.Domain.Common;
using StockFlow.Orders.Domain.Quotes;
using StockFlow.SharedKernel.Ids;
using static StockFlow.Orders.UnitTests.TestData;

namespace StockFlow.Orders.UnitTests.Domain;

public class CheckoutQuoteTests
{
    private static readonly ProductId Keyboard = ProductId.New();
    private static readonly ProductId Monitor = ProductId.New();
    private static readonly WarehouseId Warehouse = WarehouseId.New();

    [Fact]
    public void Prepare_KeepsZeroLines_SoTheCustomerSeesWhatIsMissing()
    {
        var quote = Quote(keyboardsAvailable: 6);

        Assert.Equal(QuoteStatus.Open, quote.Status);
        Assert.Equal(Warehouse, quote.WarehouseId);
        Assert.Equal([(10, 6), (3, 0)], quote.Lines.Select(line => (line.Requested, line.Offered)));
        Assert.Single(quote.OfferedLines);
        Assert.Equal(Eur(300m), quote.OfferedTotal);
        Assert.Equal(Now + CheckoutQuote.ValidFor, quote.ExpiresAt);
    }

    [Fact]
    public void Prepare_WithNothingAvailable_Fails()
    {
        var result = CheckoutQuote.Prepare(Customer, [Wanted(Keyboard, 10, 50m)], [Stock(Warehouse, 1, (Keyboard, 0))], Now);

        Assert.Equal(OrdersErrors.NothingAvailable, result.Error);
    }

    [Fact]
    public void CanAccept_UntilExpiry_ButNotAfter()
    {
        var quote = Quote(keyboardsAvailable: 6);

        Assert.True(quote.CheckCanAccept(quote.ExpiresAt).IsSuccess);
        Assert.Equal(OrdersErrors.QuoteExpired, quote.CheckCanAccept(quote.ExpiresAt.AddTicks(1)).Error);
    }

    [Fact]
    public void StillHolds_WhenStockIsUnchangedOrHigher()
    {
        var quote = Quote(keyboardsAvailable: 6);

        Assert.True(quote.StillHolds(CurrentCatalog(), Stock(Warehouse, 1, (Keyboard, 6))));
        Assert.True(quote.StillHolds(CurrentCatalog(), Stock(Warehouse, 1, (Keyboard, 50))));
    }

    [Fact]
    public void DoesNotHold_WhenSomeoneReservedPartOfTheStock()
    {
        // Spec section 10: 6 offered, another customer reserves 4, only 2 left.
        var quote = Quote(keyboardsAvailable: 6);

        Assert.False(quote.StillHolds(CurrentCatalog(), Stock(Warehouse, 1, (Keyboard, 2))));
    }

    [Fact]
    public void DoesNotHold_WhenThePriceChanged_OrTheProductWasArchived()
    {
        var quote = Quote(keyboardsAvailable: 6);
        var stock = Stock(Warehouse, 1, (Keyboard, 6));

        Assert.False(quote.StillHolds([Wanted(Keyboard, 10, 55m), Wanted(Monitor, 3, 200m)], stock));
        Assert.False(quote.StillHolds([Wanted(Keyboard, 10, 50m, orderable: false), Wanted(Monitor, 3, 200m)], stock));
    }

    [Fact]
    public void DoesNotHold_WhenTheWarehouseIsNoLongerActive()
    {
        var quote = Quote(keyboardsAvailable: 6);

        Assert.False(quote.StillHolds(CurrentCatalog(), stockNow: null));
    }

    [Fact]
    public void Accept_RecordsTheOrder_AndClosesTheQuote()
    {
        var quote = Quote(keyboardsAvailable: 6);
        var orderId = OrderId.New();

        quote.Accept(orderId, Now);

        Assert.Equal(QuoteStatus.Accepted, quote.Status);
        Assert.Equal(orderId, quote.OrderId);
        Assert.Equal(OrdersErrors.QuoteAlreadyAccepted, quote.CheckCanAccept(Now).Error);
        Assert.Throws<InvalidOperationException>(() => quote.Accept(OrderId.New(), Now));
    }

    [Fact]
    public void Supersede_PointsToTheNewQuote_AndBlocksAcceptance()
    {
        var quote = Quote(keyboardsAvailable: 6);
        var newer = QuoteId.New();

        quote.Supersede(newer, Now);

        Assert.Equal(QuoteStatus.Superseded, quote.Status);
        Assert.Equal(newer, quote.SupersededBy);
        Assert.Equal(OrdersErrors.QuoteNotOpen, quote.CheckCanAccept(Now).Error);
    }

    [Fact]
    public void Reject_IsIdempotent_ButNotAllowedOnceAccepted()
    {
        var rejected = Quote(keyboardsAvailable: 6);
        Assert.True(rejected.Reject(Now).IsSuccess);
        Assert.True(rejected.Reject(Now).IsSuccess);
        Assert.Equal(QuoteStatus.Rejected, rejected.Status);

        var accepted = Quote(keyboardsAvailable: 6);
        accepted.Accept(OrderId.New(), Now);
        Assert.Equal(OrdersErrors.QuoteAlreadyAccepted, accepted.Reject(Now).Error);
    }

    private static RequestedProduct[] CurrentCatalog() => [Wanted(Keyboard, 10, 50m), Wanted(Monitor, 3, 200m)];

    private static CheckoutQuote Quote(int keyboardsAvailable) =>
        CheckoutQuote.Prepare(
            Customer,
            CurrentCatalog(),
            [Stock(Warehouse, 1, (Keyboard, keyboardsAvailable), (Monitor, 0))],
            Now).Value;
}
