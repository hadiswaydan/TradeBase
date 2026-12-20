using Microsoft.EntityFrameworkCore;
using TradeBase.Catalog.Application.Abstractions;
using TradeBase.Catalog.Domain.Categories;
using TradeBase.Catalog.Domain.Products;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Catalog.Infrastructure.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IProductRepository"/>. <c>Add</c> only stages the
/// product: the unit of work writes it. Loaded products are tracked, so changes made through
/// their methods are saved without an explicit update call.
/// </summary>
internal sealed class ProductRepository(CatalogDbContext db) : IProductRepository
{
    public Task<Product?> GetByIdAsync(ProductId productId, CancellationToken cancellationToken) =>
        db.Products.FirstOrDefaultAsync(product => product.Id == productId, cancellationToken);

    public Task<bool> SkuExistsAsync(Sku sku, CancellationToken cancellationToken) =>
        db.Products.AnyAsync(product => product.Sku == sku, cancellationToken);

    public void Add(Product product) => db.Products.Add(product);
}

internal sealed class CategoryRepository(CatalogDbContext db) : ICategoryRepository
{
    public Task<Category?> GetByIdAsync(CategoryId categoryId, CancellationToken cancellationToken) =>
        db.Categories.FirstOrDefaultAsync(category => category.Id == categoryId, cancellationToken);

    // The comparison runs in SQL Server, so it uses the same case-insensitive collation as the index.
    public Task<bool> NameExistsAsync(string name, CategoryId? excluding, CancellationToken cancellationToken) =>
        db.Categories.AnyAsync(
            category => category.Name == name && (excluding == null || category.Id != excluding),
            cancellationToken);

    public void Add(Category category) => db.Categories.Add(category);
}
