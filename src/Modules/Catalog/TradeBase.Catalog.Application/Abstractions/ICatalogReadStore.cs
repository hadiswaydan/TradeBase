using TradeBase.BuildingBlocks.Application.Queries;

namespace TradeBase.Catalog.Application.Abstractions;

/// <summary>
/// Read-only queries for screens and lists. Writes go through aggregates and repositories;
/// reads skip the aggregates and return flat records shaped for the caller.
/// </summary>
/// <remarks>
/// Reads don't need the domain's rules, because they change nothing. Keeping them separate
/// means a new screen never forces a change to <c>Product</c>.
/// </remarks>
public interface ICatalogReadStore
{
    Task<ProductDetails?> GetProductAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Active products only, ordered by name.</summary>
    Task<PagedResult<ProductSummary>> BrowseActiveProductsAsync(
        Guid? categoryId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CategorySummary>> ListCategoriesAsync(bool includeInactive, CancellationToken cancellationToken);
}

/// <summary>Everything about one product, for an admin or product page.</summary>
public sealed record ProductDetails(
    Guid Id,
    string Sku,
    string Name,
    string Description,
    decimal Price,
    string Currency,
    Guid CategoryId,
    string Status);

/// <summary>One line in a product list.</summary>
public sealed record ProductSummary(Guid Id, string Sku, string Name, decimal Price, string Currency, Guid CategoryId);

public sealed record CategorySummary(Guid Id, string Name, string Description, bool IsActive);
