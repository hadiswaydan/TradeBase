using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Fulfillment.Domain.Shipments;

/// <summary>
/// Getting one paid order from the shelves to the customer (spec 3.5). One order has one
/// shipment (spec 1.6), from the order's one warehouse (spec 1.6.2).
/// </summary>
/// <remarks>
/// A shipment never changes the order's items, prices or totals (D2). It doesn't touch stock
/// either: the use case asks Inventory to consume the reservation when the shipment ships.
/// </remarks>
public sealed class Shipment : AggregateRoot<ShipmentId>
{
    private readonly List<ShipmentItem> _items;

    private Shipment(
        ShipmentId id,
        OrderId orderId,
        CustomerId customerId,
        WarehouseId warehouseId,
        List<ShipmentItem> items,
        DateTimeOffset createdAt)
        : base(id)
    {
        OrderId = orderId;
        CustomerId = customerId;
        WarehouseId = warehouseId;
        Status = ShipmentStatus.Pending;
        CreatedAt = createdAt;
        _items = items;
    }

    // For EF Core only; see Product. EF fills _items from its table.
#pragma warning disable CS8618
    private Shipment()
        : base(default!)
    {
        _items = [];
    }
#pragma warning restore CS8618

    /// <summary>Unique: one shipment per order.</summary>
    public OrderId OrderId { get; }

    /// <summary>Copied from the order, so a customer can see their shipment without a call to Orders (O8).</summary>
    public CustomerId CustomerId { get; }

    /// <summary>The order's warehouse: the one that holds its reservation.</summary>
    public WarehouseId WarehouseId { get; }

    public ShipmentStatus Status { get; private set; }

    /// <summary>Set when the shipment ships. Null before that.</summary>
    public TrackingNumber? TrackingNumber { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? ShippedAt { get; private set; }

    public DateTimeOffset? DeliveredAt { get; private set; }

    public IReadOnlyList<ShipmentItem> Items => _items.AsReadOnly();

    /// <summary>Creates a pending shipment for every line of a paid order.</summary>
    public static Shipment Create(
        OrderId orderId,
        CustomerId customerId,
        WarehouseId warehouseId,
        IReadOnlyList<ShipmentItem> items,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(orderId);
        ArgumentNullException.ThrowIfNull(customerId);
        ArgumentNullException.ThrowIfNull(warehouseId);
        ArgumentNullException.ThrowIfNull(items);

        // Orders never places an empty order, nor one with the same item twice or a zero
        // quantity, so any of these here is a bug.
        if (items.Count == 0)
        {
            throw new ArgumentException("A shipment needs at least one item.", nameof(items));
        }

        if (items.Select(item => item.OrderItemId).Distinct().Count() != items.Count)
        {
            throw new ArgumentException("Each order item can appear only once in a shipment.", nameof(items));
        }

        foreach (var item in items)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(item.Quantity, nameof(items));
        }

        return new Shipment(ShipmentId.New(), orderId, customerId, warehouseId, items.ToList(), now);
    }

    /// <summary>Someone starts collecting the items. Idempotent.</summary>
    public Result StartPicking() => Advance(ShipmentStatus.Pending, ShipmentStatus.Picking);

    /// <summary>Everything is boxed. Idempotent.</summary>
    public Result MarkPacked() => Advance(ShipmentStatus.Picking, ShipmentStatus.Packed);

    /// <summary>
    /// Handed to the carrier. Only a packed shipment can ship, and only once: unlike the other
    /// steps, a repeat is refused, because shipping also takes the stock out of the warehouse (FU4).
    /// Raises <see cref="ShipmentShipped"/>.
    /// </summary>
    public Result Ship(TrackingNumber trackingNumber, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trackingNumber);

        if (Status != ShipmentStatus.Packed)
        {
            return FulfillmentErrors.InvalidTransition(Status, ShipmentStatus.Shipped);
        }

        Status = ShipmentStatus.Shipped;
        TrackingNumber = trackingNumber;
        ShippedAt = now;
        Raise(new ShipmentShipped(Id, OrderId, CustomerId, trackingNumber, now));
        return Result.Success();
    }

    /// <summary>The customer received it (spec 1.6.6: recorded separately from shipping). Idempotent.</summary>
    public Result MarkDelivered(DateTimeOffset now)
    {
        var advanced = Advance(ShipmentStatus.Shipped, ShipmentStatus.Delivered);
        if (advanced.IsSuccess && DeliveredAt is null)
        {
            DeliveredAt = now;
        }

        return advanced;
    }

    /// <summary>
    /// The steps share one shape, like the order's: exactly one allowed previous status, and
    /// repeating a step that already happened changes nothing.
    /// </summary>
    private Result Advance(ShipmentStatus from, ShipmentStatus to)
    {
        if (Status == to)
        {
            return Result.Success();
        }

        if (Status != from)
        {
            return FulfillmentErrors.InvalidTransition(Status, to);
        }

        Status = to;
        return Result.Success();
    }
}
