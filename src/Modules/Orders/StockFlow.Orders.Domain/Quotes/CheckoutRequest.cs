using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.Domain.Quotes;

/// <summary>
/// One product the customer asked for, together with what Catalog says about it <em>right
/// now</em>. The application layer builds these from Catalog's contract, so the domain never
/// depends on another module.
/// </summary>
/// <param name="IsOrderable">False for archived products: they are offered 0 (spec 1.1.6).</param>
public sealed record RequestedProduct
{
    public RequestedProduct(ProductId productId, string sku, string name, Money unitPrice, bool isOrderable, int quantity)
    {
        ArgumentNullException.ThrowIfNull(productId);
        ArgumentNullException.ThrowIfNull(unitPrice);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        ProductId = productId;
        Sku = sku;
        Name = name;
        UnitPrice = unitPrice;
        IsOrderable = isOrderable;
        Quantity = quantity;
    }

    public ProductId ProductId { get; }

    public string Sku { get; }

    public string Name { get; }

    public Money UnitPrice { get; }

    public bool IsOrderable { get; }

    public int Quantity { get; }
}

/// <summary>
/// What one active warehouse has available of the requested products, as Inventory reports it.
/// A product missing from <see cref="Available"/> counts as 0.
/// </summary>
public sealed record WarehouseStock(WarehouseId WarehouseId, int Priority, IReadOnlyDictionary<ProductId, int> Available)
{
    public int AvailableOf(ProductId productId) => Math.Max(0, Available.GetValueOrDefault(productId));
}
