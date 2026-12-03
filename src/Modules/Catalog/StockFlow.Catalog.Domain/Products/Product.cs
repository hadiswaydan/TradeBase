using StockFlow.Catalog.Domain.Categories;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Catalog.Domain.Products;

/// <summary>
/// Something StockFlow sells. Owns its <em>current</em> price; orders keep their own copy of the
/// price at checkout, so changing it here never affects a past order.
/// </summary>
/// <remarks>
/// <para>
/// No method here can fail for a business reason, so none returns a <c>Result</c>. Every rule
/// is either checkable by a validator (thrown here if missed, F1) or needs data this aggregate
/// can't see: a unique SKU, or an active category. Those two are checked by the use cases.
/// </para>
/// <para>
/// No method raises a domain event yet: nothing would consume one (F4, YAGNI).
/// </para>
/// </remarks>
public sealed class Product : AggregateRoot<ProductId>
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 2000;

    private Product(ProductId id, Sku sku, string name, string description, Money price, CategoryId categoryId)
        : base(id)
    {
        Sku = sku;
        Name = name;
        Description = description;
        Price = price;
        CategoryId = categoryId;
        Status = ProductStatus.Active;
    }

    // For EF Core only: it creates the object empty, then fills the properties from the row.
    // Private, so no application code can build a product that skipped Create's checks.
#pragma warning disable CS8618 // Non-nullable properties are set by EF Core right after construction.
    private Product()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    /// <summary>Permanent: staff, stock movements and past orders refer to it.</summary>
    public Sku Sku { get; }

    public string Name { get; private set; }

    public string Description { get; private set; }

    /// <summary>The current selling price, the same for every customer (spec 1.1.4). Always greater than zero.</summary>
    public Money Price { get; private set; }

    /// <summary>A reference by ID: a product never holds a <see cref="Category"/> object.</summary>
    public CategoryId CategoryId { get; private set; }

    public ProductStatus Status { get; private set; }

    public bool IsOrderable => Status == ProductStatus.Active;

    public static Product Create(Sku sku, string name, string description, Money price, CategoryId categoryId)
    {
        ArgumentNullException.ThrowIfNull(sku);
        ArgumentNullException.ThrowIfNull(categoryId);

        return new Product(ProductId.New(), sku, ValidName(name), ValidDescription(description), ValidPrice(price), categoryId);
    }

    public void Rename(string name) => Name = ValidName(name);

    public void ChangeDescription(string description) => Description = ValidDescription(description);

    /// <summary>
    /// Sets a new current price. Allowed in any status, so an archived product can be repriced
    /// before it is reactivated. Setting the same price again changes nothing.
    /// </summary>
    public void ChangePrice(Money newPrice) => Price = ValidPrice(newPrice);

    /// <summary>The category must exist and be active; the use case checks that.</summary>
    public void MoveToCategory(CategoryId categoryId)
    {
        ArgumentNullException.ThrowIfNull(categoryId);
        CategoryId = categoryId;
    }

    /// <summary>Stops the product from being ordered. Idempotent.</summary>
    public void Archive() => Status = ProductStatus.Archived;

    /// <summary>Makes the product orderable again. Idempotent. It always has a price, so nothing else to check.</summary>
    public void Activate() => Status = ProductStatus.Active;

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

    private static Money ValidPrice(Money price)
    {
        ArgumentNullException.ThrowIfNull(price);

        // Money allows zero; a price doesn't.
        ArgumentOutOfRangeException.ThrowIfZero(price.Amount, nameof(price));
        return price;
    }
}
