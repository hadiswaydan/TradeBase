using StockFlow.Inventory.Domain.Common;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Inventory.Domain.Balances;

/// <summary>
/// The stock of one product in one warehouse. The heart of the Inventory module.
/// </summary>
/// <remarks>
/// <para>
/// <b>Invariant:</b> <c>0 ≤ Reserved ≤ OnHand</c>, after every method, always.
/// </para>
/// <para>
/// <b>Two kinds of failure</b> (F1). When the caller asks for more than the current state
/// allows, which a normal user can cause, the method returns a failed <see cref="Result"/>
/// (<see cref="Reserve"/>, <see cref="TransferOut"/>). When the request can only come from a
/// bug, such as releasing more than was ever reserved, the method throws.
/// </para>
/// <para>
/// <b>Movements.</b> The four methods that change <see cref="OnHand"/> return the
/// <see cref="InventoryMovement"/> describing the change, for the use case to save. There is no
/// way to change <c>OnHand</c> without getting one. Reserve and Release change only
/// <see cref="Reserved"/> and return no movement: nothing moved physically.
/// </para>
/// <para>
/// <b>Concurrency</b> is not handled here. Two use cases loading the same balance both see the
/// same numbers; the <c>RowVersion</c> configured in Infrastructure makes the second save fail
/// (D1, F4).
/// </para>
/// </remarks>
public sealed class InventoryBalance : AggregateRoot<InventoryBalanceId>
{
    private InventoryBalance(InventoryBalanceId id, WarehouseId warehouseId, ProductId productId)
        : base(id)
    {
        WarehouseId = warehouseId;
        ProductId = productId;
    }

    // For EF Core only; see Warehouse.
#pragma warning disable CS8618
    private InventoryBalance()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    public WarehouseId WarehouseId { get; }

    public ProductId ProductId { get; }

    /// <summary>Units physically in the warehouse.</summary>
    public int OnHand { get; private set; }

    /// <summary>Units promised to orders but not yet shipped.</summary>
    public int Reserved { get; private set; }

    /// <summary>Units that can still be sold. Calculated, never stored.</summary>
    public int Available => OnHand - Reserved;

    /// <summary>
    /// Opens an empty balance, the first time a warehouse receives a product. The application
    /// layer makes sure only one exists per warehouse and product; a unique index guarantees it.
    /// </summary>
    public static InventoryBalance Open(WarehouseId warehouseId, ProductId productId)
    {
        ArgumentNullException.ThrowIfNull(warehouseId);
        ArgumentNullException.ThrowIfNull(productId);
        return new InventoryBalance(InventoryBalanceId.New(), warehouseId, productId);
    }

    /// <summary>Goods arrived from a supplier. Always allowed.</summary>
    public InventoryMovement Receive(Quantity quantity, MovementReference reference, UserId performedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(quantity);

        OnHand = checked(OnHand + quantity.Value);
        return RecordMovement(MovementType.Receipt, quantity, reference, performedBy, now);
    }

    /// <summary>
    /// Promises stock to an order. Fails, changing nothing, when less than
    /// <paramref name="quantity"/> is available.
    /// </summary>
    public Result Reserve(Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);

        if (quantity.Value > Available)
        {
            return InventoryErrors.InsufficientStock(WarehouseId, ProductId, quantity.Value, Available);
        }

        Reserved += quantity.Value;
        EnsureInvariant();
        return Result.Success();
    }

    /// <summary>
    /// Gives reserved stock back for sale (order cancelled or expired). Throws if more is released
    /// than is reserved: that means the reservation and the balance disagree, which is a bug.
    /// </summary>
    public void Release(Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        EnsureReservedAtLeast(quantity, "release");

        Reserved -= quantity.Value;
        EnsureInvariant();
    }

    /// <summary>
    /// Reserved goods leave for the customer: both <see cref="OnHand"/> and
    /// <see cref="Reserved"/> drop. Only reserved stock can ship, so shipping more than is
    /// reserved is a bug and throws.
    /// </summary>
    public InventoryMovement Ship(Quantity quantity, MovementReference reference, UserId performedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        EnsureReservedAtLeast(quantity, "ship");

        Reserved -= quantity.Value;
        OnHand -= quantity.Value;
        return RecordMovement(MovementType.Shipment, quantity, reference, performedBy, now);
    }

    /// <summary>
    /// Stock leaves for another warehouse. Only <em>available</em> stock can go: stock reserved
    /// for an order must stay where the order expects it (D4). Fails, changing nothing, otherwise.
    /// </summary>
    public Result<InventoryMovement> TransferOut(Quantity quantity, MovementReference reference, UserId performedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(quantity);

        if (quantity.Value > Available)
        {
            return InventoryErrors.InsufficientStock(WarehouseId, ProductId, quantity.Value, Available);
        }

        OnHand -= quantity.Value;
        return RecordMovement(MovementType.TransferOut, quantity, reference, performedBy, now);
    }

    /// <summary>Stock arrives from another warehouse. Always allowed.</summary>
    public InventoryMovement TransferIn(Quantity quantity, MovementReference reference, UserId performedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(quantity);

        OnHand = checked(OnHand + quantity.Value);
        return RecordMovement(MovementType.TransferIn, quantity, reference, performedBy, now);
    }

    private InventoryMovement RecordMovement(
        MovementType type,
        Quantity quantity,
        MovementReference reference,
        UserId performedBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(reference);
        EnsureInvariant();
        return InventoryMovement.Record(this, type, quantity, reference, performedBy, now);
    }

    private void EnsureReservedAtLeast(Quantity quantity, string operation)
    {
        if (quantity.Value > Reserved)
        {
            throw new InvalidOperationException(
                $"Cannot {operation} {quantity} of product {ProductId} in warehouse {WarehouseId}: only {Reserved} reserved. " +
                "The reservation and the balance disagree.");
        }
    }

    /// <summary>
    /// A last line of defense. With the checks above it should never fire; if it does, a method
    /// in this class has a bug. The database CHECK constraints are the line after this one (D1).
    /// </summary>
    private void EnsureInvariant()
    {
        if (Reserved < 0 || Reserved > OnHand)
        {
            throw new InvalidOperationException(
                $"Invariant 0 <= Reserved <= OnHand broken for product {ProductId} in warehouse {WarehouseId}: " +
                $"OnHand {OnHand}, Reserved {Reserved}.");
        }
    }
}
