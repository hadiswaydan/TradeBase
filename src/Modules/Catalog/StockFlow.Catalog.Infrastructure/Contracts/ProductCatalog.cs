using Microsoft.EntityFrameworkCore;
using StockFlow.Catalog.Contracts;
using StockFlow.Catalog.Infrastructure.Persistence;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Catalog.Infrastructure.Contracts;

/// <summary>
/// Catalog's answer to other modules. It lives inside Catalog, so it may read Catalog's tables;
/// other modules only see the <see cref="IProductCatalog"/> interface and its records.
/// </summary>
internal sealed class ProductCatalog(CatalogDbContext db) : IProductCatalog
{
    public Task<bool> ProductExistsAsync(ProductId productId, CancellationToken cancellationToken) =>
        db.Products.AnyAsync(product => product.Id == productId, cancellationToken);

    public async Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(productIds);
        if (productIds.Count == 0)
        {
            return [];
        }

        var ids = productIds.Distinct().ToList();
        var products = await db.Products
            .AsNoTracking()
            .Where(product => ids.Contains(product.Id))
            .ToListAsync(cancellationToken);

        return products
            .Select(product => new CatalogProduct(
                product.Id,
                product.Sku.Value,
                product.Name,
                product.Price,
                product.IsOrderable))
            .ToList();
    }
}
