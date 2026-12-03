using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.Domain.Warehouses;

/// <summary>
/// A physical location that holds stock. A small aggregate: identity, priority and the active
/// flag. Its stock is not part of it; each product's stock is its own
/// <see cref="Balances.InventoryBalance"/>.
/// </summary>
public sealed class Warehouse : AggregateRoot<WarehouseId>
{
    public const int NameMaxLength = 100;

    private Warehouse(WarehouseId id, WarehouseCode code, string name, int priority)
        : base(id)
    {
        Code = code;
        Name = name;
        Priority = priority;
        IsActive = true;
    }

    /// <summary>Unique and permanent: it never changes after registration.</summary>
    public WarehouseCode Code { get; }

    public string Name { get; private set; }

    /// <summary>
    /// Lower is preferred. The last tie-breaker in warehouse selection, so it must be unique for
    /// the selection to be deterministic. Uniqueness is checked by the application layer and
    /// guaranteed by a unique index, because a warehouse can't see the others.
    /// </summary>
    public int Priority { get; private set; }

    /// <summary>
    /// An inactive warehouse takes no new reservations; everything else still works (I2).
    /// The rule is enforced where reservations are made, not here.
    /// </summary>
    public bool IsActive { get; private set; }

    public static Warehouse Register(WarehouseCode code, string name, int priority)
    {
        ArgumentNullException.ThrowIfNull(code);
        return new Warehouse(WarehouseId.New(), code, ValidName(name), ValidPriority(priority));
    }

    public void Rename(string name) => Name = ValidName(name);

    public void ChangePriority(int priority) => Priority = ValidPriority(priority);

    /// <summary>Idempotent: activating an active warehouse changes nothing.</summary>
    public void Activate() => IsActive = true;

    /// <summary>Idempotent: deactivating an inactive warehouse changes nothing.</summary>
    public void Deactivate() => IsActive = false;

    private static string ValidName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var trimmed = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, NameMaxLength, nameof(name));
        return trimmed;
    }

    private static int ValidPriority(int priority)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(priority, 1);
        return priority;
    }
}
