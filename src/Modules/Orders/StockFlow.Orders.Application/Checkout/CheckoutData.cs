using StockFlow.Catalog.Contracts;
using StockFlow.Inventory.Contracts;
using StockFlow.Orders.Domain.Quotes;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Orders.Application.Checkout;

/// <summary>
/// Asks the two other modules what checkout needs, and translates their answers into the
/// domain's own records. This is the only place Orders turns Catalog and Inventory contract
/// types into Orders domain types, so the domain never sees another module.
/// </summary>
internal static class CheckoutData
{
    /// <summary>
    /// Catalog's current name, SKU, price and orderability for each requested product, in the
    /// order requested. Fails if Catalog doesn't know a product. Archived products are not an
    /// error here: they are offered 0 (O4).
    /// </summary>
    public static async Task<Result<IReadOnlyList<RequestedProduct>>> DescribeAsync(
        IProductCatalog catalog,
        IReadOnlyList<(ProductId ProductId, int Quantity)> lines,
        CancellationToken cancellationToken)
    {
        var found = await catalog.GetProductsAsync(lines.Select(line => line.ProductId).ToList(), cancellationToken);
        var byId = found.ToDictionary(product => product.ProductId);

        var unknown = lines.Where(line => !byId.ContainsKey(line.ProductId)).Select(line => line.ProductId).ToList();
        if (unknown.Count > 0)
        {
            return OrdersApplicationErrors.ProductsNotFound(unknown);
        }

        IReadOnlyList<RequestedProduct> requested = lines
            .Select(line =>
            {
                var product = byId[line.ProductId];
                return new RequestedProduct(product.ProductId, product.Sku, product.Name, product.Price, product.IsOrderable, line.Quantity);
            })
            .ToList();
        return Result<IReadOnlyList<RequestedProduct>>.Success(requested);
    }

    /// <summary>Availability of the products in every active warehouse, from Inventory.</summary>
    public static async Task<IReadOnlyList<WarehouseStock>> AvailabilityAsync(
        IInventoryService inventory,
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken)
    {
        var availability = await inventory.GetAvailabilityAsync(productIds, cancellationToken);
        return availability
            .Select(warehouse => new WarehouseStock(warehouse.WarehouseId, warehouse.Priority, warehouse.Available))
            .ToList();
    }
}
