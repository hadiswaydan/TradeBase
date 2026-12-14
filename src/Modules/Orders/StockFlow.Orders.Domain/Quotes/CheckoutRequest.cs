using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.Domain.Quotes;

/// <summary>
/// One product the customer asked for, together with what Catalog says about it <em>right
/// now</em>. The application layer builds these from Catalog's contract, so the domain never
/// depends on another module.
/// </summary>
/// <param name="IsOrderable">False for archived products: they are offered 0 (spec 1.1.6).</param>
public sealed record RequestedProduct(
    ProductId ProductId,
    string Sku,
    string Name,
    Money UnitPrice,
    bool IsOrderable,
    int Quantity)
{
    public ProductId ProductId { get; } = ProductId ?? throw new ArgumentNullException(nameof(ProductId));

    public Money UnitPrice { get; } = UnitPrice ?? throw new ArgumentNullException(nameof(UnitPrice));

    public int Quantity { get; } = Quantity > 0
        ? Quantity
        : throw new ArgumentOutOfRangeException(nameof(Quantity), Quantity, "A requested quantity must be greater than zero.");
}

/// <summary>
/// What one active warehouse has available of the requested products, as Inventory reports it.
/// A product missing from <see cref="Available"/> counts as 0.
/// </summary>
public sealed record WarehouseStock(WarehouseId WarehouseId, int Priority, IReadOnlyDictionary<ProductId, int> Available)
{
    public int AvailableOf(ProductId productId) => Math.Max(0, Available.GetValueOrDefault(productId));
}
