using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Application.Orders;
using TradeBase.Orders.Contracts;
using TradeBase.Orders.Domain.Orders;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Infrastructure.Contracts;

/// <summary>
/// Orders' answer to other modules. A thin adapter over the application handlers, running in
/// the caller's scope, so the caller's commit saves the staged changes (F5).
/// </summary>
internal sealed class OrderService(
    IOrderRepository orders,
    ConfirmOrderPaymentHandler confirm,
    StartOrderProcessingHandler startProcessing,
    MarkOrderShippedHandler markShipped,
    MarkOrderDeliveredHandler markDelivered) : IOrderService
{
    /// <remarks>
    /// Loaded through the repository, not the read store: a caller that reads the order and
    /// then confirms it works on the same tracked instance, whose row version protects the
    /// change (D3).
    /// </remarks>
    public async Task<OrderInfo?> GetOrderAsync(OrderId orderId, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
        {
            return null;
        }

        return ToInfo(order);
    }

    public async Task<IReadOnlyList<OrderInfo>> ListOrdersAwaitingShipmentAsync(
        WarehouseId? warehouseId,
        int max,
        CancellationToken cancellationToken)
    {
        var confirmed = await orders.ListConfirmedAsync(warehouseId, max, cancellationToken);
        return confirmed.Select(ToInfo).ToList();
    }

    public Task<Result> ConfirmPaymentAsync(OrderId orderId, UserId paidBy, CancellationToken cancellationToken) =>
        confirm.HandleAsync(orderId, paidBy, cancellationToken);

    public Task<Result> StartProcessingAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        startProcessing.HandleAsync(orderId, performedBy, cancellationToken);

    public Task<Result> MarkShippedAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        markShipped.HandleAsync(orderId, performedBy, cancellationToken);

    public Task<Result> MarkDeliveredAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken) =>
        markDelivered.HandleAsync(orderId, performedBy, cancellationToken);

    private static OrderInfo ToInfo(Order order)
    {
        var lines = order.Items.Select(item => new OrderLineInfo(item.Id.Value, item.ProductId, item.Quantity)).ToList();
        return new OrderInfo(
            order.Id, order.CustomerId, order.WarehouseId, ToContract(order.Status), order.Total, order.PaymentDeadline, lines);
    }

    // The contract has its own enum so other modules never reference Orders.Domain.
    private static OrderState ToContract(OrderStatus status) => status switch
    {
        OrderStatus.PendingPayment => OrderState.PendingPayment,
        OrderStatus.Confirmed => OrderState.Confirmed,
        OrderStatus.Processing => OrderState.Processing,
        OrderStatus.Shipped => OrderState.Shipped,
        OrderStatus.Delivered => OrderState.Delivered,
        OrderStatus.Cancelled => OrderState.Cancelled,
        OrderStatus.Expired => OrderState.Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown order status."),
    };
}
