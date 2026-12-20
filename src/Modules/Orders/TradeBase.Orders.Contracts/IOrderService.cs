using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Contracts;

/// <summary>
/// What other modules may ask Orders. Payments confirms orders (spec 3.4); Fulfillment reports
/// progress (D2). Neither ever loads an <c>Order</c>: they see only these operations and records.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nothing here commits</b>, like Inventory's contract. "Record the successful payment and
/// confirm the order" is one transaction (spec section 5), owned by Payments' use case, which
/// commits once for both modules (F5).
/// </para>
/// <para>
/// <b>The status changes are idempotent</b>: repeating one that already happened succeeds and
/// changes nothing, so a retried message can't break an order.
/// </para>
/// </remarks>
public interface IOrderService
{
    /// <summary>The order as other modules need it, or null if it doesn't exist.</summary>
    Task<OrderInfo?> GetOrderAsync(OrderId orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Paid orders that no shipment has started yet (status Confirmed), oldest first: the
    /// warehouse's work queue. Creating a shipment moves an order to Processing, so it leaves
    /// this list in the same commit (D2).
    /// </summary>
    /// <param name="warehouseId">Only this warehouse's orders, or every warehouse's if null.</param>
    Task<IReadOnlyList<OrderInfo>> ListOrdersAwaitingShipmentAsync(
        WarehouseId? warehouseId,
        int max,
        CancellationToken cancellationToken);

    // The status changes below take the user who acted, for the order's history (O7).

    /// <summary>
    /// Payment succeeded: PendingPayment → Confirmed. Fails if the order expired, was cancelled,
    /// or its payment deadline has passed (D3).
    /// </summary>
    /// <param name="paidBy">The customer's user who paid.</param>
    Task<Result> ConfirmPaymentAsync(OrderId orderId, UserId paidBy, CancellationToken cancellationToken);

    /// <summary>Shipment created: Confirmed → Processing.</summary>
    /// <param name="performedBy">The employee who created the shipment.</param>
    Task<Result> StartProcessingAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken);

    /// <summary>Shipment left the warehouse: Processing → Shipped.</summary>
    /// <param name="performedBy">The employee who shipped it.</param>
    Task<Result> MarkShippedAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken);

    /// <summary>Shipment arrived: Shipped → Delivered.</summary>
    /// <param name="performedBy">The employee who recorded the delivery.</param>
    Task<Result> MarkDeliveredAsync(OrderId orderId, UserId performedBy, CancellationToken cancellationToken);
}

/// <summary>An order as other modules see it.</summary>
/// <param name="Total">What Payments must charge.</param>
/// <param name="PaymentDeadline">After this, payment can't confirm the order (D3).</param>
public sealed record OrderInfo(
    OrderId OrderId,
    CustomerId CustomerId,
    WarehouseId WarehouseId,
    OrderState State,
    Money Total,
    DateTimeOffset PaymentDeadline,
    IReadOnlyList<OrderLineInfo> Lines);

/// <param name="OrderItemId">What a shipment item points to (spec 3.5).</param>
public sealed record OrderLineInfo(Guid OrderItemId, ProductId ProductId, int Quantity);

/// <summary>
/// The order's status, for other modules. Its own enum, so other modules never reference
/// Orders.Domain; Orders translates at the boundary (same reason as Inventory's
/// <c>StockReleaseReason</c>).
/// </summary>
public enum OrderState
{
    PendingPayment,
    Confirmed,
    Processing,
    Shipped,
    Delivered,
    Cancelled,
    Expired,
}
