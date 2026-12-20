namespace TradeBase.Orders.Domain.Quotes;

/// <summary>Identifies a checkout quote. Only Orders uses it, so it lives here, not in SharedKernel (D7).</summary>
public sealed record QuoteId
{
    public QuoteId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A quote ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static QuoteId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
