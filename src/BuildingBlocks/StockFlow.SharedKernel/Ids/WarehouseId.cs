namespace StockFlow.SharedKernel.Ids;

/// <summary>
/// Identifies a warehouse. Owned by Inventory; Orders and Fulfillment refer to it (D7).
/// </summary>
/// <remarks>See <see cref="ProductId"/> for why IDs are written this way.</remarks>
public sealed record WarehouseId
{
    public WarehouseId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A warehouse ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static WarehouseId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
