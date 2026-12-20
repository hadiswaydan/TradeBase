namespace TradeBase.Orders.Domain.Orders;

/// <summary>
/// The commercial lifecycle (D2). Logistics detail (picking, packing) belongs to Fulfillment's
/// shipment, not here.
/// <code>
/// PendingPayment ─► Confirmed ─► Processing ─► Shipped ─► Delivered
///       │
///       ├─► Cancelled   (terminal; customer, before payment, spec 1.5)
///       └─► Expired     (terminal; payment deadline passed, D3)
/// </code>
/// </summary>
public enum OrderStatus
{
    PendingPayment,
    Confirmed,
    Processing,
    Shipped,
    Delivered,
    Cancelled,
    Expired,
}

/// <summary>What <see cref="Order.Cancel"/> did, so the use case knows whether to release stock.</summary>
public enum CancelOutcome
{
    /// <summary>The order was pending and is now cancelled: release its reservation.</summary>
    Cancelled,

    /// <summary>It was already cancelled: nothing to do (spec 1.5, idempotent).</summary>
    AlreadyCancelled,
}
