namespace TradeBase.SharedKernel.Ids;

/// <summary>
/// Identifies a product. Owned by Catalog; other modules hold it only as a reference (D7).
/// </summary>
/// <remarks>
/// <para>
/// Every ID in TradeBase follows this pattern (F2):
/// </para>
/// <list type="bullet">
/// <item>Its own type, so passing an <c>OrderId</c> where a <c>ProductId</c> is expected is a compile error.</item>
/// <item>A <c>sealed record</c> (class), not a <c>record struct</c>. A struct always has a default value,
/// which here would be an empty GUID that skipped validation. A class can only be null instead, and
/// nullable reference types (warnings as errors) catch that at compile time.</item>
/// <item>Created in code with <see cref="New"/>, before the aggregate is saved, so a use case knows
/// the ID immediately.</item>
/// </list>
/// </remarks>
public sealed record ProductId
{
    public ProductId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A product ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static ProductId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
