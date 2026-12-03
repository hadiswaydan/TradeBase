namespace StockFlow.Inventory.Domain.Transfers;

/// <summary>
/// Identifies a stock transfer. Used only inside Inventory.
/// </summary>
/// <remarks>See <see cref="StockFlow.SharedKernel.Ids.ProductId"/> for why IDs are written this way.</remarks>
public sealed record TransferId
{
    public TransferId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A transfer ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static TransferId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
