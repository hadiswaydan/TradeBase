using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Catalog.Contracts;
using StockFlow.Inventory.Contracts;
using StockFlow.Orders.Application.Abstractions;
using StockFlow.Orders.Domain.Orders;
using StockFlow.Orders.Domain.Quotes;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;
using static StockFlow.Orders.UnitTests.TestData;

namespace StockFlow.Orders.UnitTests.Application;

// In-memory stand-ins, as in the other modules' tests. Handlers only see the interfaces, so
// Catalog and Inventory are faked through their contracts, exactly as Orders sees them.

internal sealed class FakeQuoteRepository : IQuoteRepository
{
    public List<CheckoutQuote> Quotes { get; } = [];

    public Task<CheckoutQuote?> GetByIdAsync(QuoteId quoteId, CancellationToken cancellationToken) =>
        Task.FromResult(Quotes.FirstOrDefault(quote => quote.Id == quoteId));

    public void Add(CheckoutQuote quote) => Quotes.Add(quote);
}

internal sealed class FakeOrderRepository : IOrderRepository
{
    public List<Order> Orders { get; } = [];

    public Task<Order?> GetByIdAsync(OrderId orderId, CancellationToken cancellationToken) =>
        Task.FromResult(Orders.FirstOrDefault(order => order.Id == orderId));

    public Task<IReadOnlyList<Order>> ListConfirmedAsync(WarehouseId? warehouseId, int max, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Order>>(Orders
            .Where(order => order.Status == OrderStatus.Confirmed && (warehouseId is null || order.WarehouseId == warehouseId))
            .OrderBy(order => order.CreatedAt)
            .Take(max)
            .ToList());

    public void Add(Order order) => Orders.Add(order);
}

/// <summary>Catalog through its contract. <see cref="Set"/> a product to make it exist.</summary>
internal sealed class FakeProductCatalog : IProductCatalog
{
    private readonly Dictionary<ProductId, CatalogProduct> _products = [];

    public void Set(ProductId productId, decimal price, bool orderable = true) =>
        _products[productId] = new CatalogProduct(productId, "SKU-1", "Product", Eur(price), orderable);

    public Task<bool> ProductExistsAsync(ProductId productId, CancellationToken cancellationToken) =>
        Task.FromResult(_products.ContainsKey(productId));

    public Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CatalogProduct>>(productIds.Where(_products.ContainsKey).Select(id => _products[id]).ToList());
}

/// <summary>
/// Inventory through its contract: available stock per warehouse, and the reservations made.
/// Reserving really lowers the availability, so two checkouts compete like they would for real.
/// </summary>
internal sealed class FakeInventoryService : IInventoryService
{
    private readonly Dictionary<WarehouseId, (int Priority, Dictionary<ProductId, int> Available)> _warehouses = [];

    public Dictionary<OrderId, IReadOnlyCollection<StockLine>> Reservations { get; } = [];

    public List<(OrderId OrderId, StockReleaseReason Reason)> Releases { get; } = [];

    /// <summary>
    /// Makes the next ReserveStock fail with this error, as if another customer reserved the
    /// stock between Orders' availability read and Inventory's own check.
    /// </summary>
    public Error? NextReserveFails { get; set; }

    public void SetStock(WarehouseId warehouseId, int priority, ProductId productId, int available)
    {
        if (!_warehouses.TryGetValue(warehouseId, out var warehouse))
        {
            warehouse = (priority, []);
            _warehouses[warehouseId] = warehouse;
        }

        warehouse.Available[productId] = available;
    }

    public void Deactivate(WarehouseId warehouseId) => _warehouses.Remove(warehouseId);

    public Task<IReadOnlyList<WarehouseAvailability>> GetAvailabilityAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<WarehouseAvailability>>(_warehouses
            .OrderBy(pair => pair.Value.Priority)
            .Select(pair => new WarehouseAvailability(
                pair.Key,
                pair.Value.Priority,
                productIds.ToDictionary(id => id, id => pair.Value.Available.GetValueOrDefault(id))))
            .ToList());

    public Task<Result> ReserveStockAsync(
        OrderId orderId,
        WarehouseId warehouseId,
        IReadOnlyCollection<StockLine> lines,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken)
    {
        if (NextReserveFails is { } error)
        {
            NextReserveFails = null;
            return Task.FromResult(Result.Failure(error));
        }

        var available = _warehouses[warehouseId].Available;
        if (lines.Any(line => available.GetValueOrDefault(line.ProductId) < line.Quantity))
        {
            return Task.FromResult(Result.Failure(Error.BusinessRule(InventoryErrorCodes.InsufficientStock, "Not enough.")));
        }

        foreach (var line in lines)
        {
            available[line.ProductId] -= line.Quantity;
        }

        Reservations[orderId] = lines;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> ReleaseReservationAsync(OrderId orderId, StockReleaseReason reason, CancellationToken cancellationToken)
    {
        Releases.Add((orderId, reason));
        return Task.FromResult(Result.Success());
    }

    public Task<Result> ConsumeReservationAsync(OrderId orderId, UserId shippedBy, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success());
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Commits { get; private set; }

    public Exception? FailWith { get; set; }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        Commits++;
        return Task.CompletedTask;
    }
}

/// <summary>A clock tests can move forward, for the 5-minute quote and 15-minute payment rules (F3).</summary>
internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = TestData.Now;

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(TimeSpan by) => Now += by;
}
