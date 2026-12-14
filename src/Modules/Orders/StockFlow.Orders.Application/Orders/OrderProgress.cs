using StockFlow.Orders.Application.Abstractions;
using StockFlow.Orders.Domain.Common;
using StockFlow.Orders.Domain.Orders;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Orders.Application.Orders;

// Status changes other modules trigger, through IOrderService. Like Inventory's reservation use
// cases they DON'T commit: the calling module's use case commits once for both modules (F5).
// "Record the payment and confirm the order" must be one transaction (spec section 5).

/// <summary>Payments: the payment succeeded.</summary>
public sealed class ConfirmOrderPaymentHandler(IOrderRepository orders, TimeProvider clock)
{
    public Task<Result> HandleAsync(OrderId orderId, CancellationToken cancellationToken) =>
        OrderChange.ApplyAsync(orders, orderId, order => order.Confirm(clock.GetUtcNow(), OrderActors.Payments), cancellationToken);
}

/// <summary>Fulfillment: the shipment was created.</summary>
public sealed class StartOrderProcessingHandler(IOrderRepository orders, TimeProvider clock)
{
    public Task<Result> HandleAsync(OrderId orderId, CancellationToken cancellationToken) =>
        OrderChange.ApplyAsync(orders, orderId, order => order.StartProcessing(clock.GetUtcNow(), OrderActors.Fulfillment), cancellationToken);
}

/// <summary>Fulfillment: the shipment left the warehouse.</summary>
public sealed class MarkOrderShippedHandler(IOrderRepository orders, TimeProvider clock)
{
    public Task<Result> HandleAsync(OrderId orderId, CancellationToken cancellationToken) =>
        OrderChange.ApplyAsync(orders, orderId, order => order.MarkAsShipped(clock.GetUtcNow(), OrderActors.Fulfillment), cancellationToken);
}

/// <summary>Fulfillment: the shipment arrived.</summary>
public sealed class MarkOrderDeliveredHandler(IOrderRepository orders, TimeProvider clock)
{
    public Task<Result> HandleAsync(OrderId orderId, CancellationToken cancellationToken) =>
        OrderChange.ApplyAsync(orders, orderId, order => order.MarkAsDelivered(clock.GetUtcNow(), OrderActors.Fulfillment), cancellationToken);
}

/// <summary>The shared shape: load the order, apply one domain method, stage the change.</summary>
internal static class OrderChange
{
    public static async Task<Result> ApplyAsync(
        IOrderRepository orders,
        OrderId orderId,
        Func<Order, Result> change,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderId);

        var order = await orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
        {
            return OrdersApplicationErrors.OrderNotFound(orderId.Value);
        }

        return change(order);
    }
}
