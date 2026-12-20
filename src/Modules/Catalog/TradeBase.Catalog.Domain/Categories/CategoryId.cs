namespace TradeBase.Catalog.Domain.Categories;

/// <summary>Identifies a category. Used only inside Catalog, so it doesn't live in SharedKernel.</summary>
/// <remarks>See <see cref="SharedKernel.Ids.ProductId"/> for why IDs are written this way.</remarks>
public sealed record CategoryId
{
    public CategoryId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("A category ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    /// <summary>Creates a new time-ordered ID (F2).</summary>
    public static CategoryId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
