using StockFlow.SharedKernel.Domain;

namespace StockFlow.Catalog.Domain.Categories;

/// <summary>
/// A flat grouping of products (no sub-categories). Names are unique: the application layer
/// checks it and a unique index guarantees it, because a category can't see the others.
/// </summary>
/// <remarks>
/// Deactivating a category stops products from being added to it or moved into it. Products
/// already in it stay orderable; that rule lives in the use cases, which can see both.
/// </remarks>
public sealed class Category : AggregateRoot<CategoryId>
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;

    private Category(CategoryId id, string name, string description)
        : base(id)
    {
        Name = name;
        Description = description;
        IsActive = true;
    }

    // For EF Core only; see Product for the explanation.
#pragma warning disable CS8618
    private Category()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    public string Name { get; private set; }

    public string Description { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>A new category is always active. Use <see cref="Deactivate"/> to change that.</summary>
    public static Category Create(string name, string description) =>
        new(CategoryId.New(), ValidName(name), ValidDescription(description));

    public void Rename(string name) => Name = ValidName(name);

    public void ChangeDescription(string description) => Description = ValidDescription(description);

    /// <summary>Idempotent.</summary>
    public void Activate() => IsActive = true;

    /// <summary>Idempotent.</summary>
    public void Deactivate() => IsActive = false;

    private static string ValidName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var trimmed = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, NameMaxLength, nameof(name));
        return trimmed;
    }

    private static string ValidDescription(string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        var trimmed = description.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, DescriptionMaxLength, nameof(description));
        return trimmed;
    }
}
