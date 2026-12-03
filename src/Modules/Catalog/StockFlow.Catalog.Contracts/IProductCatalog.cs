using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Catalog.Contracts;

/// <summary>
/// What other modules may ask Catalog. They never see <c>Product</c> or <c>Category</c>, only
/// these answers.
/// </summary>
/// <remarks>
/// Read-only: nothing here stages changes, so these calls never need the caller's unit of work.
/// </remarks>
public interface IProductCatalog
{
    /// <summary>
    /// True if the product exists, <em>including archived products</em>: Inventory may receive
    /// stock for them (I3).
    /// </summary>
    Task<bool> ProductExistsAsync(ProductId productId, CancellationToken cancellationToken);

    /// <summary>
    /// The current details of each requested product, for checkout quotes and price snapshots.
    /// Unknown IDs are left out of the result, so callers must compare what they asked for with
    /// what they got.
    /// </summary>
    Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken);
}

/// <summary>
/// A product as other modules see it. Orders copies <see cref="Sku"/>, <see cref="Name"/> and
/// <see cref="Price"/> into each order line, so later changes in Catalog don't affect it.
/// </summary>
/// <param name="IsOrderable">False for archived products (spec 1.1.6).</param>
public sealed record CatalogProduct(ProductId ProductId, string Sku, string Name, Money Price, bool IsOrderable);
