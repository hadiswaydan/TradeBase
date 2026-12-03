namespace StockFlow.SharedKernel.Ids;

/// <summary>
/// Identifies an order. Owned by Orders; other modules hold it only as a reference (D7).
/// </summary>
/// <remarks>See <see cref="ProductId"/> for why IDs are written this way.</remarks>
public sealed record OrderId
{
    public OrderId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("An order ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static OrderId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
