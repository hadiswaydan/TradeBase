using StockFlow.Catalog.Domain.Categories;
using StockFlow.Catalog.Domain.Products;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Catalog.Application.Abstractions;

/// <summary>
/// Loads and stages products for <em>changes</em>. Defined here, implemented in Infrastructure:
/// the application layer says what it needs, not how it's stored (dependency inversion).
/// </summary>
/// <remarks>
/// There is no <c>Update</c> or <c>Save</c>. A loaded product is tracked; changing it through
/// its methods is enough, and <c>IUnitOfWork.CommitAsync</c> writes it. There is no
/// <c>Delete</c> either: products are archived, never deleted.
/// </remarks>
public interface IProductRepository
{
    Task<Product?> GetByIdAsync(ProductId productId, CancellationToken cancellationToken);

    Task<bool> SkuExistsAsync(Sku sku, CancellationToken cancellationToken);

    void Add(Product product);
}

/// <summary>Loads and stages categories for changes. Same rules as <see cref="IProductRepository"/>.</summary>
public interface ICategoryRepository
{
    Task<Category?> GetByIdAsync(CategoryId categoryId, CancellationToken cancellationToken);

    /// <summary>Case-insensitive, like the database index. Pass <paramref name="excluding"/> when renaming.</summary>
    Task<bool> NameExistsAsync(string name, CategoryId? excluding, CancellationToken cancellationToken);

    void Add(Category category);
}
