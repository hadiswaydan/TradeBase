using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Application.Queries;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Domain.Categories;
using StockFlow.Catalog.Domain.Products;
using StockFlow.Catalog.Infrastructure.Persistence;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Catalog.Infrastructure.Queries;

/// <summary>
/// Read-only queries. <c>AsNoTracking</c>: EF doesn't track what it returns, which is faster and
/// guarantees a query can never accidentally save anything.
/// </summary>
/// <remarks>
/// Rows are mapped to records in C#, after loading. At this size that is simple and fast
/// enough; projecting columns directly in SQL is a later optimization if a list gets big.
/// </remarks>
internal sealed class CatalogReadStore(CatalogDbContext db) : ICatalogReadStore
{
    public async Task<ProductDetails?> GetProductAsync(Guid productId, CancellationToken cancellationToken)
    {
        if (productId == Guid.Empty)
        {
            return null;
        }

        var id = new ProductId(productId);
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        return product is null
            ? null
            : new ProductDetails(
                product.Id.Value,
                product.Sku.Value,
                product.Name,
                product.Description,
                product.Price.Amount,
                product.Price.Currency.Code,
                product.CategoryId.Value,
                product.Status.ToString());
    }

    public async Task<PagedResult<ProductSummary>> BrowseActiveProductsAsync(
        Guid? categoryId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.Products.AsNoTracking().Where(product => product.Status == ProductStatus.Active);

        if (categoryId is { } value && value != Guid.Empty)
        {
            var id = new CategoryId(value);
            query = query.Where(product => product.CategoryId == id);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Order by name, then ID, so paging is stable when two products share a name.
        var products = await query
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = products
            .Select(product => new ProductSummary(
                product.Id.Value,
                product.Sku.Value,
                product.Name,
                product.Price.Amount,
                product.Price.Currency.Code,
                product.CategoryId.Value))
            .ToList();

        return new PagedResult<ProductSummary>(items, page, pageSize, totalCount);
    }

    public async Task<IReadOnlyList<CategorySummary>> ListCategoriesAsync(
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        var query = db.Categories.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(category => category.IsActive);
        }

        var categories = await query.OrderBy(category => category.Name).ToListAsync(cancellationToken);

        return categories
            .Select(category => new CategorySummary(category.Id.Value, category.Name, category.Description, category.IsActive))
            .ToList();
    }
}
