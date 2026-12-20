using StockFlow.Inventory.Domain.Balances;
using StockFlow.Inventory.Domain.Common;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.Domain.Movements;

/// <summary>
/// An immutable record of one physical stock change. Append-only: never updated, never deleted.
/// </summary>
/// <remarks>
/// <para>
/// There is no public way to create one. Only <see cref="InventoryBalance"/> can, and only while
/// changing <c>OnHand</c>. So every movement matches a real change, and every change of
/// <c>OnHand</c> has a movement.
/// </para>
/// <para>
/// <see cref="QuantityChange"/> is signed, which gives an audit check for free: for any balance,
/// the sum of its movements' changes equals its <c>OnHand</c>.
/// </para>
/// </remarks>
public sealed class InventoryMovement : Entity<MovementId>
{
    private InventoryMovement(
        MovementId id,
        WarehouseId warehouseId,
        ProductId productId,
        MovementType type,
        int quantityChange,
        MovementReference reference,
        UserId performedBy,
        DateTimeOffset occurredAt)
        : base(id)
    {
        WarehouseId = warehouseId;
        ProductId = productId;
        Type = type;
        QuantityChange = quantityChange;
        Reference = reference;
        PerformedBy = performedBy;
        OccurredAt = occurredAt;
    }

    // For EF Core only; see Warehouse.
#pragma warning disable CS8618
    private InventoryMovement()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    public WarehouseId WarehouseId { get; }

    public ProductId ProductId { get; }

    public MovementType Type { get; }

    /// <summary>Positive for stock arriving, negative for stock leaving. Never zero.</summary>
    public int QuantityChange { get; }

    public MovementReference Reference { get; }

    /// <summary>
    /// The employee who received, transferred or shipped the stock. Every movement has one: stock
    /// only moves when a person does something (expiration releases reservations, which isn't a
    /// movement).
    /// </summary>
    public UserId PerformedBy { get; }

    public DateTimeOffset OccurredAt { get; }

    /// <summary>
    /// <c>internal</c>: callable only inside this assembly, and by design only from
    /// <see cref="InventoryBalance"/>.
    /// </summary>
    internal static InventoryMovement Record(
        InventoryBalance balance,
        MovementType type,
        Quantity quantity,
        MovementReference reference,
        UserId performedBy,
        DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(performedBy);

        var change = type switch
        {
            MovementType.Receipt or MovementType.TransferIn => quantity.Value,
            MovementType.Shipment or MovementType.TransferOut => -quantity.Value,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown movement type."),
        };

        return new InventoryMovement(
            MovementId.New(),
            balance.WarehouseId,
            balance.ProductId,
            type,
            change,
            reference,
            performedBy,
            occurredAt);
    }
}
