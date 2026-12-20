using TradeBase.Orders.Domain.Common;
using TradeBase.Orders.Domain.Orders;
using TradeBase.Orders.Domain.Quotes;
using TradeBase.SharedKernel.Ids;
using static TradeBase.Orders.UnitTests.TestData;

namespace TradeBase.Orders.UnitTests.Domain;

public class OrderTests
{
    [Fact]
    public void Place_StartsPendingPayment_WithTotal_Deadline_AndFirstHistoryEntry()
    {
        var order = NewOrder();

        Assert.Equal(OrderStatus.PendingPayment, order.Status);
        Assert.Equal(Eur(340m), order.Total); // 6 × 50 + 2 × 20
        Assert.Equal(Now + Order.PaymentWindow, order.PaymentDeadline);
        var entry = Assert.Single(order.History);
        Assert.Null(entry.From);
        Assert.Equal(OrderStatus.PendingPayment, entry.To);
        Assert.Equal(OrderActors.User(User), entry.ChangedBy);
    }

    [Fact]
    public void Place_RaisesOrderPlaced_ForTheOutbox()
    {
        var order = NewOrder();

        var placed = Assert.IsType<OrderPlaced>(Assert.Single(order.DomainEvents));
        Assert.Equal(new OrderPlaced(order.Id, Customer, Eur(340m), Now), placed);
    }

    [Fact]
    public void Confirm_BeforeOrAtTheDeadline_Confirms()
    {
        var order = NewOrder();

        Assert.True(order.Confirm(order.PaymentDeadline, User).IsSuccess);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal((OrderStatus?)OrderStatus.PendingPayment, order.History[^1].From);
    }

    [Fact]
    public void Confirm_AfterTheDeadline_IsRefused_EvenIfNotExpiredYet()
    {
        // D3: a late payment can't win, whether or not the Worker has run.
        var order = NewOrder();

        var result = order.Confirm(order.PaymentDeadline.AddSeconds(1), User);

        Assert.Equal(OrdersErrors.PaymentDeadlinePassed, result.Error);
        Assert.Equal(OrderStatus.PendingPayment, order.Status);
    }

    [Fact]
    public void Confirm_Twice_ChangesNothingTheSecondTime()
    {
        var order = NewOrder();
        order.Confirm(Now, User);

        Assert.True(order.Confirm(Now, User).IsSuccess);
        Assert.Equal(2, order.History.Count);
    }

    [Fact]
    public void Cancel_Pending_Cancels_AndASecondCancelIsHarmless()
    {
        var order = NewOrder();

        Assert.Equal(CancelOutcome.Cancelled, order.Cancel(Now, User).Value);
        Assert.Equal(CancelOutcome.AlreadyCancelled, order.Cancel(Now, User).Value);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(2, order.History.Count);
    }

    [Fact]
    public void Cancel_AfterPayment_IsRefused()
    {
        var order = NewOrder();
        order.Confirm(Now, User);

        Assert.Equal(OrdersErrors.OrderAlreadyPaid, order.Cancel(Now, User).Error);
    }

    [Fact]
    public void Cancel_AnExpiredOrder_IsRefused()
    {
        var order = NewOrder();
        order.Expire(order.PaymentDeadline.AddSeconds(1));

        Assert.Equal(OrdersErrors.OrderAlreadyExpired, order.Cancel(Now, User).Error);
    }

    [Fact]
    public void Expire_OnlyAfterTheDeadline_AndOnlyWhilePending()
    {
        var order = NewOrder();

        Assert.Equal(OrdersErrors.PaymentDeadlineNotReached, order.Expire(order.PaymentDeadline).Error);
        Assert.True(order.Expire(order.PaymentDeadline.AddSeconds(1)).IsSuccess);
        Assert.Equal(OrderStatus.Expired, order.Status);
        Assert.Equal(OrderActors.System, order.History[^1].ChangedBy);

        var paid = NewOrder();
        paid.Confirm(Now, User);
        Assert.Equal(OrdersErrors.OrderNotPendingPayment, paid.Expire(paid.PaymentDeadline.AddHours(1)).Error);
    }

    [Fact]
    public void Fulfillment_StepsHappenInOrder_AndEachIsRecorded()
    {
        var order = NewOrder();

        Assert.Equal("Orders.InvalidStatusTransition", order.StartProcessing(Now, Clerk).Error.Code);

        order.Confirm(Now, User);
        Assert.Equal("Orders.InvalidStatusTransition", order.MarkAsShipped(Now, Clerk).Error.Code);

        Assert.True(order.StartProcessing(Now, Clerk).IsSuccess);
        Assert.True(order.MarkAsShipped(Now, Clerk).IsSuccess);
        Assert.True(order.MarkAsDelivered(Now, Clerk).IsSuccess);
        Assert.True(order.MarkAsDelivered(Now, Clerk).IsSuccess);
        Assert.Equal(OrderActors.User(Clerk), order.History[^1].ChangedBy);

        Assert.Equal(
            [OrderStatus.PendingPayment, OrderStatus.Confirmed, OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered],
            order.History.Select(change => change.To));
    }

    [Fact]
    public void Place_RejectsEmptyOrDuplicatedLines()
    {
        var product = ProductId.New();

        Assert.Throws<ArgumentException>(() => Order.Place(Customer, WarehouseId.New(), QuoteId.New(), [], User, Now));
        Assert.Throws<ArgumentException>(() => Order.Place(
            Customer,
            WarehouseId.New(),
            QuoteId.New(),
            [Line(product, 1, 10m), Line(product, 2, 10m)],
            User,
            Now));
    }

    private static Order NewOrder() =>
        Order.Place(Customer, WarehouseId.New(), QuoteId.New(), [Line(ProductId.New(), 6, 50m), Line(ProductId.New(), 2, 20m)], User, Now);

    private static OrderLine Line(ProductId productId, int quantity, decimal price) =>
        new(productId, "SKU-1", "Product", Eur(price), quantity);
}
