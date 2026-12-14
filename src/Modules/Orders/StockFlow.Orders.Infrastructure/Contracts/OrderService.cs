using StockFlow.Orders.Application.Abstractions;
using StockFlow.Orders.Application.Orders;
using StockFlow.Orders.Contracts;
using StockFlow.Orders.Domain.Orders;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Orders.Infrastructure.Contracts;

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
        return order is null
            ? null
            : new OrderInfo(
                order.Id,
                order.CustomerId,
                order.WarehouseId,
                ToContract(order.Status),
                order.Total,
                order.PaymentDeadline,
                order.Items.Select(item => new OrderLineInfo(item.Id.Value, item.ProductId, item.Quantity)).ToList());
    }

    public Task<Result> ConfirmPaymentAsync(OrderId orderId, CancellationToken cancellationToken) =>
        confirm.HandleAsync(orderId, cancellationToken);

    public Task<Result> StartProcessingAsync(OrderId orderId, CancellationToken cancellationToken) =>
        startProcessing.HandleAsync(orderId, cancellationToken);

    public Task<Result> MarkShippedAsync(OrderId orderId, CancellationToken cancellationToken) =>
        markShipped.HandleAsync(orderId, cancellationToken);

    public Task<Result> MarkDeliveredAsync(OrderId orderId, CancellationToken cancellationToken) =>
        markDelivered.HandleAsync(orderId, cancellationToken);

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
