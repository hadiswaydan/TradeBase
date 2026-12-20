using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Inventory.Application;
using StockFlow.Inventory.Application.Stock;
using StockFlow.Inventory.Application.Warehouses;
using StockFlow.Inventory.Domain.Common;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.UnitTests.Application;

public class WarehouseHandlerTests
{
    private readonly InventoryWorld _world = new();

    [Fact]
    public async Task Register_AddsTheWarehouse_AndCommits()
    {
        var result = await _world.RegisterWarehouse()
            .HandleAsync(new RegisterWarehouseCommand("ams-01", "Amsterdam", 1), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var warehouse = Assert.Single(_world.Warehouses.Warehouses);
        Assert.Equal("AMS-01", warehouse.Code.Value);
        Assert.Equal(1, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Register_WithATakenCode_OrPriority_IsRejected()
    {
        _world.AddWarehouse("AMS-01", priority: 1);

        var sameCode = await _world.RegisterWarehouse()
            .HandleAsync(new RegisterWarehouseCommand("AMS-01", "Other", 2), CancellationToken.None);
        var samePriority = await _world.RegisterWarehouse()
            .HandleAsync(new RegisterWarehouseCommand("RTM-01", "Rotterdam", 1), CancellationToken.None);

        Assert.Equal("Inventory.WarehouseCodeTaken", sameCode.Error.Code);
        Assert.Equal("Inventory.WarehousePriorityTaken", samePriority.Error.Code);
        Assert.Equal(0, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Register_LosingTheRaceOnTheCodeIndex_GivesTheSameErrorAsTheCheck()
    {
        _world.UnitOfWork.FailWith = new UniqueConstraintViolationException(InventoryConstraints.WarehouseCodeIndex, new InvalidOperationException());

        var result = await _world.RegisterWarehouse()
            .HandleAsync(new RegisterWarehouseCommand("AMS-01", "Amsterdam", 1), CancellationToken.None);

        Assert.Equal("Inventory.WarehouseCodeTaken", result.Error.Code);
    }

    [Fact]
    public async Task Update_KeepingItsOwnPriority_IsNotAConflict()
    {
        var warehouse = _world.AddWarehouse("AMS-01", priority: 3);

        var result = await _world.UpdateWarehouse()
            .HandleAsync(new UpdateWarehouseCommand(warehouse.Id.Value, "Amsterdam North", 3), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Amsterdam North", warehouse.Name);
    }
}

public class ReceiveStockHandlerTests
{
    private readonly InventoryWorld _world = new();
    private readonly ProductId _keyboard = ProductId.New();
    private readonly ProductId _mouse = ProductId.New();

    public ReceiveStockHandlerTests()
    {
        _world.Catalog.Known.Add(_keyboard);
        _world.Catalog.Known.Add(_mouse);
    }

    [Fact]
    public async Task NewProduct_OpensABalance_AndRecordsOneMovementPerLine_AllPointingToTheReceipt()
    {
        var warehouse = _world.AddWarehouse();
        _world.AddStock(warehouse.Id, _keyboard, onHand: 5);

        var result = await _world.ReceiveStock().HandleAsync(
            new ReceiveStockCommand(warehouse.Id.Value, [new(_keyboard.Value, 10), new(_mouse.Value, 3)], TestData.Clerk.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(15, _world.Balances.Of(warehouse.Id, _keyboard).OnHand);
        Assert.Equal(3, _world.Balances.Of(warehouse.Id, _mouse).OnHand);
        Assert.Equal(2, _world.Movements.Movements.Count);
        Assert.All(_world.Movements.Movements, movement =>
        {
            Assert.Equal(MovementType.Receipt, movement.Type);
            Assert.Equal(result.Value, movement.Reference.Id);
        });
        Assert.Equal(1, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task ProductUnknownToCatalog_IsRejected_AndNothingChanges()
    {
        var warehouse = _world.AddWarehouse();
        var unknown = ProductId.New();

        var result = await _world.ReceiveStock().HandleAsync(
            new ReceiveStockCommand(warehouse.Id.Value, [new(_keyboard.Value, 1), new(unknown.Value, 1)], TestData.Clerk.Value),
            CancellationToken.None);

        Assert.Equal("Inventory.ProductNotFound", result.Error.Code);
        Assert.Contains(unknown.ToString(), result.Error.Message, StringComparison.Ordinal);
        Assert.Empty(_world.Balances.Balances);
        Assert.Equal(0, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task InactiveWarehouse_CanStillReceive()
    {
        var warehouse = _world.AddWarehouse(active: false);

        var result = await _world.ReceiveStock().HandleAsync(
            new ReceiveStockCommand(warehouse.Id.Value, [new(_keyboard.Value, 1)], TestData.Clerk.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task SameProductTwice_OrZeroQuantity_FailsValidation()
    {
        var warehouse = _world.AddWarehouse();

        var duplicate = await _world.ReceiveStock().HandleAsync(
            new ReceiveStockCommand(warehouse.Id.Value, [new(_keyboard.Value, 1), new(_keyboard.Value, 2)], TestData.Clerk.Value),
            CancellationToken.None);
        var zero = await _world.ReceiveStock().HandleAsync(
            new ReceiveStockCommand(warehouse.Id.Value, [new(_keyboard.Value, 0)], TestData.Clerk.Value),
            CancellationToken.None);

        Assert.Equal(ValidationExtensions.ValidationFailedCode, duplicate.Error.Code);
        Assert.Equal(ValidationExtensions.ValidationFailedCode, zero.Error.Code);
    }

    [Fact]
    public async Task TwoRequestsOpeningTheSameBalance_TheLoserIsAskedToRetry()
    {
        var warehouse = _world.AddWarehouse();
        _world.UnitOfWork.FailWith = new UniqueConstraintViolationException(
            InventoryConstraints.BalancePerWarehouseAndProductIndex,
            new InvalidOperationException());

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _world.ReceiveStock().HandleAsync(
            new ReceiveStockCommand(warehouse.Id.Value, [new(_keyboard.Value, 1)], TestData.Clerk.Value),
            CancellationToken.None));
    }
}

public class TransferStockHandlerTests
{
    private readonly InventoryWorld _world = new();
    private readonly ProductId _keyboard = ProductId.New();
    private readonly ProductId _mouse = ProductId.New();

    [Fact]
    public async Task Transfer_MovesStock_AndRecordsAPairOfMovementsPerLine()
    {
        var source = _world.AddWarehouse("AMS-01", 1);
        var destination = _world.AddWarehouse("RTM-01", 2);
        _world.AddStock(source.Id, _keyboard, onHand: 10);

        var result = await _world.TransferStock().HandleAsync(
            new TransferStockCommand(source.Id.Value, destination.Id.Value, [new(_keyboard.Value, 4)], TestData.Clerk.Value),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6, _world.Balances.Of(source.Id, _keyboard).OnHand);
        Assert.Equal(4, _world.Balances.Of(destination.Id, _keyboard).OnHand);
        Assert.Equal(result.Value, Assert.Single(_world.Transfers.Transfers).Id.Value);
        Assert.Equal([-4, 4], _world.Movements.Movements.Select(movement => movement.QuantityChange));
    }

    [Fact]
    public async Task ReservedStock_CantLeave_AndEveryShortLineIsReported_AndNothingMoves()
    {
        var source = _world.AddWarehouse("AMS-01", 1);
        var destination = _world.AddWarehouse("RTM-01", 2);
        _world.AddStock(source.Id, _keyboard, onHand: 10, reserved: 8);

        var result = await _world.TransferStock().HandleAsync(
            new TransferStockCommand(
                source.Id.Value,
                destination.Id.Value,
                [new(_keyboard.Value, 3), new(_mouse.Value, 1)],
                TestData.Clerk.Value),
            CancellationToken.None);

        Assert.Equal(InventoryErrors.InsufficientStockCode, result.Error.Code);
        Assert.Contains(_keyboard.ToString(), result.Error.Message, StringComparison.Ordinal);
        Assert.Contains(_mouse.ToString(), result.Error.Message, StringComparison.Ordinal);
        Assert.Equal(10, _world.Balances.Of(source.Id, _keyboard).OnHand);
        Assert.Single(_world.Balances.Balances);
        Assert.Empty(_world.Movements.Movements);
        Assert.Equal(0, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task SameSourceAndDestination_FailsValidation()
    {
        var warehouse = _world.AddWarehouse();

        var result = await _world.TransferStock().HandleAsync(
            new TransferStockCommand(warehouse.Id.Value, warehouse.Id.Value, [new(_keyboard.Value, 1)], TestData.Clerk.Value),
            CancellationToken.None);

        Assert.Equal(ValidationExtensions.ValidationFailedCode, result.Error.Code);
    }
}
