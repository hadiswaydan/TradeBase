using StockFlow.Inventory.Contracts;
using StockFlow.Orders.Application.Checkout;
using StockFlow.Orders.Application.Orders;
using StockFlow.Orders.Domain.Common;
using StockFlow.Orders.Domain.Orders;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.UnitTests.Application;

public class OrderHandlerTests
{
    private readonly OrdersWorld _world = new();

    [Fact]
    public async Task Cancel_ReleasesTheReservation_OnlyOnce()
    {
        var order = await PlaceOrderAsync();

        var first = await CancelAsync(order);
        var second = await CancelAsync(order);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal([(order.Id, StockReleaseReason.Cancelled)], _world.Inventory.Releases);
    }

    [Fact]
    public async Task Cancel_APaidOrder_FailsAndReleasesNothing()
    {
        var order = await PlaceOrderAsync();
        await _world.ConfirmPayment().HandleAsync(order.Id, TestData.User, CancellationToken.None);
        var commitsBefore = _world.UnitOfWork.Commits;

        var result = await CancelAsync(order);

        Assert.Equal(OrdersErrors.OrderAlreadyPaid, result.Error);
        Assert.Empty(_world.Inventory.Releases);
        Assert.Equal(commitsBefore, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Cancel_SomeoneElsesOrder_LooksLikeItDoesNotExist()
    {
        var order = await PlaceOrderAsync();

        var result = await _world.CancelOrder().HandleAsync(
            new CancelOrderCommand(order.Id.Value, Guid.CreateVersion7(), TestData.User.Value),
            CancellationToken.None);

        Assert.Equal("Orders.OrderNotFound", result.Error.Code);
        Assert.Equal(OrderStatus.PendingPayment, order.Status);
    }

    [Fact]
    public async Task Expire_AfterTheDeadline_ExpiresTheOrder_AndReleasesItsStock()
    {
        var order = await PlaceOrderAsync();
        _world.Clock.Advance(Order.PaymentWindow + TimeSpan.FromSeconds(1));

        var result = await _world.ExpireOrder().HandleAsync(order.Id.Value, CancellationToken.None);

        Assert.True(result.Value);
        Assert.Equal(OrderStatus.Expired, order.Status);
        Assert.Equal([(order.Id, StockReleaseReason.Expired)], _world.Inventory.Releases);
    }

    [Fact]
    public async Task Expire_AnOrderThatWasPaidMeanwhile_DoesNothing()
    {
        // D3: payment won the race; the Worker's list was stale.
        var order = await PlaceOrderAsync();
        await _world.ConfirmPayment().HandleAsync(order.Id, TestData.User, CancellationToken.None);
        _world.Clock.Advance(Order.PaymentWindow + TimeSpan.FromSeconds(1));

        var result = await _world.ExpireOrder().HandleAsync(order.Id.Value, CancellationToken.None);

        Assert.False(result.Value);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Empty(_world.Inventory.Releases);
    }

    [Fact]
    public async Task ConfirmPayment_StagesTheChange_ButLeavesTheCommitToPayments()
    {
        var order = await PlaceOrderAsync();
        var commitsBefore = _world.UnitOfWork.Commits;

        var result = await _world.ConfirmPayment().HandleAsync(order.Id, TestData.User, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(commitsBefore, _world.UnitOfWork.Commits);
    }

    private async Task<Order> PlaceOrderAsync()
    {
        var product = ProductId.New();
        _world.Catalog.Set(product, 10m);
        _world.Inventory.SetStock(WarehouseId.New(), 1, product, 5);

        var quoteId = await _world.QuoteAsync((product, 5));
        var accepted = await _world.AcceptAsync(quoteId);
        return _world.Orders.Orders.Single(order => order.Id.Value == accepted.Value.OrderId);
    }

    private Task<StockFlow.SharedKernel.Results.Result> CancelAsync(Order order) =>
        _world.CancelOrder().HandleAsync(new CancelOrderCommand(order.Id.Value, _world.CustomerId, TestData.User.Value), CancellationToken.None);
}
