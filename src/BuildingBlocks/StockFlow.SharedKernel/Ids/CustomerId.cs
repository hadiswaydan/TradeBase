namespace StockFlow.SharedKernel.Ids;

/// <summary>
/// Identifies a customer account. Owned by Identity; Orders and Payments refer to it (D7).
/// </summary>
/// <remarks>See <see cref="ProductId"/> for why IDs are written this way.</remarks>
public sealed record CustomerId
{
    public CustomerId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A customer ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static CustomerId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
