namespace StockFlow.Inventory.Domain.Balances;

/// <summary>
/// Identifies one inventory balance. Used only inside Inventory.
/// </summary>
/// <remarks>See <see cref="StockFlow.SharedKernel.Ids.ProductId"/> for why IDs are written this way.</remarks>
public sealed record InventoryBalanceId
{
    public InventoryBalanceId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An inventory balance ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static InventoryBalanceId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
