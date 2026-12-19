using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Contracts;
using StockFlow.Inventory.Domain.Balances;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.Application.Stock;

/// <summary>Loading balances and committing stock changes: steps several use cases share.</summary>
internal static class Balances
{
    /// <summary>The existing balances of one warehouse, by product. Missing products have none.</summary>
    public static async Task<Dictionary<ProductId, InventoryBalance>> LoadAsync(
        IInventoryBalanceRepository balances,
        WarehouseId warehouseId,
        IEnumerable<ProductId> productIds,
        CancellationToken cancellationToken)
    {
        var found = await balances.GetForProductsAsync(warehouseId, productIds.ToList(), cancellationToken);
        return found.ToDictionary(balance => balance.ProductId);
    }

    /// <summary>
    /// Like <see cref="LoadAsync"/>, but opens an empty balance for each product the warehouse
    /// has never stocked. Used where stock <em>arrives</em>: receipts and incoming transfers.
    /// </summary>
    public static async Task<Dictionary<ProductId, InventoryBalance>> LoadOrOpenAsync(
        IInventoryBalanceRepository balances,
        WarehouseId warehouseId,
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken)
    {
        var stock = await LoadAsync(balances, warehouseId, productIds, cancellationToken);
        foreach (var productId in productIds.Where(productId => !stock.ContainsKey(productId)))
        {
            var balance = InventoryBalance.Open(warehouseId, productId);
            balances.Add(balance);
            stock[productId] = balance;
        }

        return stock;
    }

    /// <summary>
    /// For reservations being released or shipped: their balances must exist, because the
    /// reservation was made against them. If one is missing, data is corrupt: throw.
    /// </summary>
    public static InventoryBalance Require(this Dictionary<ProductId, InventoryBalance> stock, ProductId productId)
    {
        if (!stock.TryGetValue(productId, out var balance))
        {
            throw new InvalidOperationException(
                $"No balance for product {productId}, but a reservation refers to it. The reservation and the balances disagree.");
        }

        return balance;
    }

    /// <summary>The lines that ask for more than is available. Empty means every line can be met.</summary>
    public static List<Shortage> FindShortages(Dictionary<ProductId, InventoryBalance> stock, IEnumerable<StockLine> lines)
    {
        var shortages = new List<Shortage>();
        foreach (var line in lines)
        {
            // A product the warehouse has never stocked has no balance: 0 available.
            var available = stock.TryGetValue(line.ProductId, out var balance) ? balance.Available : 0;
            if (line.Quantity > available)
            {
                shortages.Add(new Shortage(line.ProductId, line.Quantity, available));
            }
        }

        return shortages;
    }

    /// <summary>
    /// Commits, turning one specific duplicate into a retry: two requests that both open the
    /// same new balance. The loser's retry finds the balance the winner created and adds to it.
    /// </summary>
    public static async Task CommitAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == InventoryConstraints.BalancePerWarehouseAndProductIndex)
        {
            throw new ConcurrencyConflictException("Another request opened the same balance first.", exception);
        }
    }
}
