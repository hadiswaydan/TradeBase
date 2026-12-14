using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Catalog.Contracts;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Domain.Balances;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.Inventory.Domain.Reservations;
using StockFlow.Inventory.Domain.Transfers;
using StockFlow.Inventory.Domain.Warehouses;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.UnitTests.Application;

// In-memory stand-ins, as in Catalog's tests. Handlers only see the interfaces.

internal sealed class FakeWarehouseRepository : IWarehouseRepository
{
    public List<Warehouse> Warehouses { get; } = [];

    public Task<Warehouse?> GetByIdAsync(WarehouseId warehouseId, CancellationToken cancellationToken) =>
        Task.FromResult(Warehouses.FirstOrDefault(warehouse => warehouse.Id == warehouseId));

    public Task<bool> CodeExistsAsync(WarehouseCode code, CancellationToken cancellationToken) =>
        Task.FromResult(Warehouses.Any(warehouse => warehouse.Code == code));

    public Task<bool> PriorityTakenAsync(int priority, WarehouseId? excluding, CancellationToken cancellationToken) =>
        Task.FromResult(Warehouses.Any(warehouse => warehouse.Priority == priority && warehouse.Id != excluding));

    public void Add(Warehouse warehouse) => Warehouses.Add(warehouse);
}

internal sealed class FakeBalanceRepository : IInventoryBalanceRepository
{
    public List<InventoryBalance> Balances { get; } = [];

    public Task<IReadOnlyList<InventoryBalance>> GetForProductsAsync(
        WarehouseId warehouseId,
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<InventoryBalance>>(Balances
            .Where(balance => balance.WarehouseId == warehouseId && productIds.Contains(balance.ProductId))
            .ToList());

    public void Add(InventoryBalance balance) => Balances.Add(balance);

    public InventoryBalance Of(WarehouseId warehouseId, ProductId productId) =>
        Balances.Single(balance => balance.WarehouseId == warehouseId && balance.ProductId == productId);
}

internal sealed class FakeReservationRepository : IReservationRepository
{
    public List<InventoryReservation> Reservations { get; } = [];

    public Task<InventoryReservation?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken) =>
        Task.FromResult(Reservations.FirstOrDefault(reservation => reservation.OrderId == orderId));

    public void Add(InventoryReservation reservation) => Reservations.Add(reservation);
}

internal sealed class FakeTransferRepository : IStockTransferRepository
{
    public List<StockTransfer> Transfers { get; } = [];

    public void Add(StockTransfer transfer) => Transfers.Add(transfer);
}

internal sealed class FakeMovementRepository : IMovementRepository
{
    public List<InventoryMovement> Movements { get; } = [];

    public void Add(InventoryMovement movement) => Movements.Add(movement);
}

/// <summary>Catalog, as Inventory sees it: only the contract. Add product IDs to make them "exist".</summary>
internal sealed class FakeProductCatalog : IProductCatalog
{
    public HashSet<ProductId> Known { get; } = [];

    public Task<bool> ProductExistsAsync(ProductId productId, CancellationToken cancellationToken) =>
        Task.FromResult(Known.Contains(productId));

    public Task<IReadOnlyList<CatalogProduct>> GetProductsAsync(
        IReadOnlyCollection<ProductId> productIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CatalogProduct>>(productIds
            .Where(Known.Contains)
            .Select(id => new CatalogProduct(id, "SKU", "Name", new Money(1m, new Currency("EUR")), IsOrderable: true))
            .ToList());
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

/// <summary>A clock stopped at <see cref="TestData.Now"/>. Handlers ask TimeProvider for the time (F3).</summary>
internal sealed class FixedClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => TestData.Now;
}
