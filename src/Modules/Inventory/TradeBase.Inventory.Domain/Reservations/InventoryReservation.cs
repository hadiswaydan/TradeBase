using TradeBase.Inventory.Domain.Common;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Inventory.Domain.Reservations;

/// <summary>
/// A promise of stock to one order, in one warehouse.
/// </summary>
/// <remarks>
/// <para>
/// <b>The reservation does not touch balances.</b> It is a separate aggregate. Reserving stock
/// for an order means two things in one transaction: <c>InventoryBalance.Reserve</c> for each
/// item, and creating this reservation. The Inventory use case coordinates both; callers in
/// other modules never see either (Inventory design, 4.3).
/// </para>
/// <para>
/// One reservation per order is guaranteed by a unique index on <see cref="OrderId"/>, because
/// this aggregate can't see other reservations.
/// </para>
/// </remarks>
public sealed class InventoryReservation : AggregateRoot<ReservationId>
{
    private readonly List<ReservationItem> _items;

    private InventoryReservation(
        ReservationId id,
        OrderId orderId,
        WarehouseId warehouseId,
        List<ReservationItem> items,
        DateTimeOffset expiresAt,
        DateTimeOffset createdAt)
        : base(id)
    {
        OrderId = orderId;
        WarehouseId = warehouseId;
        _items = items;
        ExpiresAt = expiresAt;
        CreatedAt = createdAt;
        Status = ReservationStatus.Active;
    }

    // For EF Core only; see Warehouse. EF fills _items from the ReservationItems table.
#pragma warning disable CS8618
    private InventoryReservation()
        : base(default!)
    {
        _items = [];
    }
#pragma warning restore CS8618

    public OrderId OrderId { get; }

    public WarehouseId WarehouseId { get; }

    public ReservationStatus Status { get; private set; }

    /// <summary>Set when released; null otherwise.</summary>
    public ReleaseReason? ReleaseReason { get; private set; }

    /// <summary>
    /// A copy of the order's payment deadline. Informational only: nothing in Inventory releases
    /// stock because this time passed. Orders decides when an order expires (D3).
    /// </summary>
    public DateTimeOffset ExpiresAt { get; }

    public DateTimeOffset CreatedAt { get; }

    /// <summary>When the reservation was released or consumed; null while active.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>Fixed at creation. Read-only so outside code can't add or remove items.</summary>
    public IReadOnlyList<ReservationItem> Items => _items.AsReadOnly();

    /// <summary>
    /// Creates an active reservation. The items have already been validated at the contract
    /// boundary, so an empty or duplicated list here is a bug and throws.
    /// </summary>
    public static InventoryReservation Create(
        OrderId orderId,
        WarehouseId warehouseId,
        IEnumerable<ReservationItem> items,
        DateTimeOffset expiresAt,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(orderId);
        ArgumentNullException.ThrowIfNull(warehouseId);
        ArgumentNullException.ThrowIfNull(items);

        var itemList = items.ToList();
        if (itemList.Count == 0)
        {
            throw new ArgumentException("A reservation needs at least one item.", nameof(items));
        }

        if (itemList.Select(item => item.ProductId).Distinct().Count() != itemList.Count)
        {
            throw new ArgumentException("Each product can appear only once in a reservation.", nameof(items));
        }

        if (expiresAt <= now)
        {
            throw new ArgumentException("A reservation must expire after it is created.", nameof(expiresAt));
        }

        return new InventoryReservation(ReservationId.New(), orderId, warehouseId, itemList, expiresAt, now);
    }

    /// <summary>
    /// Ends the reservation without shipping.
    /// <list type="bullet">
    /// <item>Active: becomes Released. Returns <see cref="ReleaseOutcome.Released"/>.</item>
    /// <item>Already released: changes nothing. Returns <see cref="ReleaseOutcome.AlreadyReleased"/>.
    /// Idempotent, so a repeated cancel is harmless.</item>
    /// <item>Consumed: fails. The goods have left the warehouse.</item>
    /// </list>
    /// </summary>
    public Result<ReleaseOutcome> Release(ReleaseReason reason, DateTimeOffset now)
    {
        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown release reason.");
        }

        if (Status == ReservationStatus.Released)
        {
            return ReleaseOutcome.AlreadyReleased;
        }

        if (Status == ReservationStatus.Consumed)
        {
            return InventoryErrors.ReservationAlreadyConsumed;
        }

        Status = ReservationStatus.Released;
        ReleaseReason = reason;
        EndedAt = now;
        return ReleaseOutcome.Released;
    }

    /// <summary>
    /// Ends the reservation by shipping it. Only an active reservation can be consumed. Not
    /// idempotent on purpose: consuming twice would mean shipping twice.
    /// </summary>
    public Result Consume(DateTimeOffset now)
    {
        if (Status != ReservationStatus.Active)
        {
            return InventoryErrors.ReservationNotActive;
        }

        Status = ReservationStatus.Consumed;
        EndedAt = now;
        return Result.Success();
    }
}
