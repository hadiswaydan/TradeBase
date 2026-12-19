using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.Domain.Quotes;

/// <summary>
/// Chooses the one warehouse that fulfills an order (spec section 2). Pure calculation: no
/// database, no clock, so every rule here is unit-tested with plain numbers.
/// </summary>
/// <remarks>
/// <para>The algorithm, exactly as the spec defines it:</para>
/// <list type="number">
/// <item>Consider all active warehouses (Inventory only reports active ones, I2).</item>
/// <item>For each, how much of each requested product it can supply: <c>min(requested, available)</c>,
/// or 0 if the product can't be ordered.</item>
/// <item>The money value of those quantities at the current price.</item>
/// <item>Highest value wins.</item>
/// <item>Tie: more distinct products wins.</item>
/// <item>Still tied: lower priority number wins. Priorities are unique (Inventory), so the
/// result is always deterministic.</item>
/// </list>
/// <para>
/// It lives in Orders, not Inventory, because it needs prices, and Inventory knows nothing about
/// prices (Inventory design, section 1).
/// </para>
/// </remarks>
public static class WarehouseSelection
{
    /// <summary>
    /// The best warehouse and what it can offer, or null when no warehouse can supply anything
    /// (spec 1.3.8: checkout cannot proceed).
    /// </summary>
    public static WarehouseOffer? Choose(IReadOnlyList<RequestedProduct> requested, IReadOnlyList<WarehouseStock> warehouses)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(warehouses);

        // Reads like the spec: drop warehouses that offer nothing, then rank by value,
        // then by distinct products, then by priority, and take the first.
        return warehouses
            .Select(warehouse => Evaluate(requested, warehouse))
            .Where(offer => offer.DistinctProducts > 0)
            .OrderByDescending(offer => offer.Value)
            .ThenByDescending(offer => offer.DistinctProducts)
            .ThenBy(offer => offer.Priority)
            .FirstOrDefault();
    }

    /// <summary>What one warehouse could supply. Public so tests and the docs can show the numbers.</summary>
    public static WarehouseOffer Evaluate(IReadOnlyList<RequestedProduct> requested, WarehouseStock warehouse)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(warehouse);

        var offered = new Dictionary<ProductId, int>();
        var value = 0m;
        var distinctProducts = 0;

        foreach (var product in requested)
        {
            // As much as the warehouse has, up to what was asked. Archived products: nothing.
            var quantity = product.IsOrderable
                ? Math.Min(product.Quantity, warehouse.AvailableOf(product.ProductId))
                : 0;

            offered[product.ProductId] = quantity;
            value += quantity * product.UnitPrice.Amount;
            if (quantity > 0)
            {
                distinctProducts++;
            }
        }

        return new WarehouseOffer(warehouse.WarehouseId, warehouse.Priority, offered, value, distinctProducts);
    }
}

/// <summary>What one warehouse can supply of a request, and how the selection ranked it.</summary>
/// <param name="Offered">Offered quantity per requested product; 0 where it can't supply any.</param>
/// <param name="Value">Money value of the offered quantities, in the store currency.</param>
/// <param name="DistinctProducts">How many requested products it can supply at least one of.</param>
public sealed record WarehouseOffer(
    WarehouseId WarehouseId,
    int Priority,
    IReadOnlyDictionary<ProductId, int> Offered,
    decimal Value,
    int DistinctProducts);
