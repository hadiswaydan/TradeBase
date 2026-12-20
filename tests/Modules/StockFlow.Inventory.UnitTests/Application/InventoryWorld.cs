using StockFlow.Inventory.Application.Reservations;
using StockFlow.Inventory.Application.Stock;
using StockFlow.Inventory.Application.Warehouses;
using StockFlow.Inventory.Domain.Balances;
using StockFlow.Inventory.Domain.Warehouses;
using StockFlow.SharedKernel.Ids;
using static StockFlow.Inventory.UnitTests.TestData;

namespace StockFlow.Inventory.UnitTests.Application;

/// <summary>
/// One set of fakes plus a factory per handler, so every test builds the handler it needs in one
/// line and checks the same in-memory "database" afterwards.
/// </summary>
internal sealed class InventoryWorld
{
    public FakeWarehouseRepository Warehouses { get; } = new();

    public FakeBalanceRepository Balances { get; } = new();

    public FakeReservationRepository Reservations { get; } = new();

    public FakeTransferRepository Transfers { get; } = new();

    public FakeMovementRepository Movements { get; } = new();

    public FakeProductCatalog Catalog { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public TimeProvider Clock { get; } = new FixedClock();

    public Warehouse AddWarehouse(string code = "AMS-01", int priority = 1, bool active = true)
    {
        var warehouse = Warehouse.Register(new WarehouseCode(code), "Warehouse " + code, priority);
        if (!active)
        {
            warehouse.Deactivate();
        }

        Warehouses.Add(warehouse);
        return warehouse;
    }

    /// <summary>A balance with stock already in it, as earlier receipts and reservations would leave it.</summary>
    public InventoryBalance AddStock(WarehouseId warehouseId, ProductId productId, int onHand, int reserved = 0)
    {
        var balance = InventoryBalance.Open(warehouseId, productId);
        balance.Receive(Qty(onHand), AnyReceipt(), Clerk, Now);
        if (reserved > 0)
        {
            balance.Reserve(Qty(reserved));
        }

        Balances.Add(balance);
        return balance;
    }

    public RegisterWarehouseHandler RegisterWarehouse() => new(new RegisterWarehouseValidator(), Warehouses, UnitOfWork);

    public UpdateWarehouseHandler UpdateWarehouse() => new(new UpdateWarehouseValidator(), Warehouses, UnitOfWork);

    public ReceiveStockHandler ReceiveStock() =>
        new(new ReceiveStockValidator(), Warehouses, Balances, Movements, Catalog, UnitOfWork, Clock);

    public TransferStockHandler TransferStock() =>
        new(new TransferStockValidator(), Warehouses, Balances, Transfers, Movements, UnitOfWork, Clock);

    public ReserveStockHandler ReserveStock() => new(new ReserveStockValidator(), Warehouses, Balances, Reservations, Clock);

    public ReleaseReservationHandler ReleaseReservation() => new(Reservations, Balances, Clock);

    public ConsumeReservationHandler ConsumeReservation() => new(Reservations, Balances, Movements, Clock);
}
