namespace StockFlow.Fulfillment.Domain.Shipments;

/// <summary>
/// The warehouse's view of an order (spec 3.5, D2). Only one step at a time, always forward:
/// <c>Pending → Picking → Packed → Shipped → Delivered</c>.
/// </summary>
public enum ShipmentStatus
{
    /// <summary>Created and waiting in the warehouse's queue. The order is already Processing (FU1).</summary>
    Pending,

    /// <summary>Someone is collecting the items from the shelves.</summary>
    Picking,

    /// <summary>Boxed and labelled, waiting for the carrier.</summary>
    Packed,

    /// <summary>Handed to the carrier. The reserved stock has left the warehouse.</summary>
    Shipped,

    /// <summary>The customer received it. Final.</summary>
    Delivered,
}
