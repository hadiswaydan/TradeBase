using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Inventory.Application;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Application.Queries;
using StockFlow.Inventory.Application.Stock;
using StockFlow.Inventory.Application.Warehouses;
using StockFlow.Inventory.Contracts;
using StockFlow.Inventory.Domain.Reservations;
using StockFlow.Inventory.Domain.Transfers;
using StockFlow.Inventory.Infrastructure.Persistence;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.IntegrationTests.Inventory;

/// <summary>
/// Inventory end to end through real SQL Server. Tests share one database, so each creates its
/// own warehouses (unique codes and priorities) and products, and only looks at those.
/// </summary>
public class InventoryPersistenceTests(InventoryDatabaseFixture database) : IClassFixture<InventoryDatabaseFixture>
{
    /// <summary>The employee who moves stock in these tests.</summary>
    private static readonly Guid Clerk = Guid.CreateVersion7();

    private static int _nextWarehouse;

    [Fact]
    public async Task ReceivedStock_IsStored_WithItsMovement()
    {
        var warehouse = await RegisterWarehouseAsync();
        var product = await database.CreateProductAsync("RCV-001");

        await ReceiveAsync(warehouse, product, 10);
        await ReceiveAsync(warehouse, product, 5);

        var stock = await StockOfAsync(warehouse, product);
        Assert.Equal(15, stock.OnHand);
        Assert.Equal(15, stock.Available);

        var movements = await database.InScopeAsync(services => services.GetRequiredService<GetMovementsHandler>()
            .HandleAsync(warehouse.Value, product.Value, CancellationToken.None));
        Assert.Equal([10, 5], movements.Value.Select(movement => movement.QuantityChange));
        Assert.All(movements.Value, movement => Assert.Equal("Receipt", movement.Type));
    }

    [Fact]
    public async Task Receiving_AProductCatalogDoesNotKnow_IsRejected()
    {
        var warehouse = await RegisterWarehouseAsync();

        var result = await database.InScopeAsync(services => services.GetRequiredService<ReceiveStockHandler>()
            .HandleAsync(new ReceiveStockCommand(warehouse.Value, [new(Guid.CreateVersion7(), 1)], Clerk), CancellationToken.None));

        Assert.Equal("Inventory.ProductNotFound", result.Error.Code);
    }

    [Fact]
    public async Task Availability_ShowsActiveWarehousesOnly_InPriorityOrder_WithZeroForUnstocked()
    {
        var first = await RegisterWarehouseAsync();
        var second = await RegisterWarehouseAsync();
        var closed = await RegisterWarehouseAsync();
        var stocked = await database.CreateProductAsync("AV-001");
        var unstocked = await database.CreateProductAsync("AV-002");
        await ReceiveAsync(second, stocked, 7);
        await ReceiveAsync(closed, stocked, 100);
        await database.InScopeAsync(services => services.GetRequiredService<DeactivateWarehouseHandler>()
            .HandleAsync(closed.Value, CancellationToken.None));

        var availability = await database.InScopeAsync(services => services.GetRequiredService<IInventoryService>()
            .GetAvailabilityAsync([stocked, unstocked], CancellationToken.None));

        var ours = availability.Where(row => row.WarehouseId == first || row.WarehouseId == second || row.WarehouseId == closed).ToList();
        Assert.Equal([first, second], ours.Select(row => row.WarehouseId));
        Assert.Equal(0, ours[0].Available[stocked]);
        Assert.Equal(7, ours[1].Available[stocked]);
        Assert.Equal(0, ours[1].Available[unstocked]);
    }

    [Fact]
    public async Task Reservation_Release_AndConsume_RoundTripThroughTheDatabase()
    {
        var warehouse = await RegisterWarehouseAsync();
        var keyboard = await database.CreateProductAsync("RES-001");
        var mouse = await database.CreateProductAsync("RES-002");
        await ReceiveAsync(warehouse, keyboard, 10);
        await ReceiveAsync(warehouse, mouse, 10);
        var cancelled = OrderId.New();
        var shipped = OrderId.New();

        Assert.True((await ReserveAsync(cancelled, warehouse, new StockLine(keyboard, 3), new StockLine(mouse, 1))).IsSuccess);
        Assert.True((await ReserveAsync(shipped, warehouse, new StockLine(keyboard, 4))).IsSuccess);
        Assert.Equal(7, (await StockOfAsync(warehouse, keyboard)).Reserved);

        // Release twice: the second call must not give the stock back again.
        await InventoryCallAsync(inventory => inventory.ReleaseReservationAsync(cancelled, StockReleaseReason.Cancelled, CancellationToken.None));
        await InventoryCallAsync(inventory => inventory.ReleaseReservationAsync(cancelled, StockReleaseReason.Cancelled, CancellationToken.None));
        await InventoryCallAsync(inventory => inventory.ConsumeReservationAsync(shipped, new UserId(Clerk), CancellationToken.None));

        var keyboards = await StockOfAsync(warehouse, keyboard);
        Assert.Equal(6, keyboards.OnHand);
        Assert.Equal(0, keyboards.Reserved);
        Assert.Equal(0, (await StockOfAsync(warehouse, mouse)).Reserved);

        // The reservation's items and status survive the trip through the database.
        var reservation = await database.InScopeAsync(services => services.GetRequiredService<InventoryDbContext>()
            .Reservations.AsNoTracking().SingleAsync(row => row.OrderId == cancelled));
        Assert.Equal(ReservationStatus.Released, reservation.Status);
        Assert.Equal(ReleaseReason.Cancelled, reservation.ReleaseReason);
        Assert.Equal(2, reservation.Items.Count);
        Assert.Contains(reservation.Items, item => item.ProductId == mouse && item.Quantity.Value == 1);
    }

    [Fact]
    public async Task Transfer_IsStored_WithItsItems_AndMovesTheStock()
    {
        var source = await RegisterWarehouseAsync();
        var destination = await RegisterWarehouseAsync();
        var product = await database.CreateProductAsync("TRF-001");
        await ReceiveAsync(source, product, 10);

        var transferId = await database.InScopeAsync(services => services.GetRequiredService<TransferStockHandler>()
            .HandleAsync(
                new TransferStockCommand(source.Value, destination.Value, [new(product.Value, 4)], Clerk),
                CancellationToken.None));

        Assert.Equal(6, (await StockOfAsync(source, product)).OnHand);
        Assert.Equal(4, (await StockOfAsync(destination, product)).OnHand);
        var transfer = await database.InScopeAsync(services => services.GetRequiredService<InventoryDbContext>()
            .Transfers.AsNoTracking().SingleAsync(row => row.Id == new TransferId(transferId.Value)));
        Assert.Equal(source, transfer.SourceWarehouseId);
        Assert.Equal(new UserId(Clerk), transfer.CreatedBy);
        Assert.Equal(4, Assert.Single(transfer.Items).Quantity.Value);
    }

    [Fact]
    public async Task EveryBalance_EqualsTheSumOfItsMovements()
    {
        // The audit check from the design (section 4.5): no stock changed without a movement.
        var source = await RegisterWarehouseAsync();
        var destination = await RegisterWarehouseAsync();
        var product = await database.CreateProductAsync("AUD-001");
        var order = OrderId.New();
        await ReceiveAsync(source, product, 20);
        await database.InScopeAsync(services => services.GetRequiredService<TransferStockHandler>().HandleAsync(
            new TransferStockCommand(source.Value, destination.Value, [new(product.Value, 5)], Clerk), CancellationToken.None));
        await ReserveAsync(order, source, new StockLine(product, 6));
        await InventoryCallAsync(inventory => inventory.ConsumeReservationAsync(order, new UserId(Clerk), CancellationToken.None));

        var mismatches = await database.InScopeAsync(async services =>
        {
            var db = services.GetRequiredService<InventoryDbContext>();
            var balances = await db.Balances.AsNoTracking().ToListAsync();
            var sums = await db.Movements.AsNoTracking()
                .GroupBy(movement => new { movement.WarehouseId, movement.ProductId })
                .Select(group => new { group.Key.WarehouseId, group.Key.ProductId, Total = group.Sum(movement => movement.QuantityChange) })
                .ToListAsync();
            return balances
                .Where(balance => sums.SingleOrDefault(sum => sum.WarehouseId == balance.WarehouseId && sum.ProductId == balance.ProductId)?.Total != balance.OnHand)
                .ToList();
        });

        Assert.Empty(mismatches);
        Assert.Equal(9, (await StockOfAsync(source, product)).OnHand);
    }

    [Fact]
    public async Task StaleBalance_IsRejectedByTheRowVersion()
    {
        var warehouse = await RegisterWarehouseAsync();
        var product = await database.CreateProductAsync("RV-001");
        await ReceiveAsync(warehouse, product, 5);

        // Two checkouts read the same balance (Available 5). The first commits; the second's
        // UPDATE finds a different row version and is refused, instead of overwriting.
        await using var slow = database.Services.CreateAsyncScope();
        var slowResult = await slow.ServiceProvider.GetRequiredService<IInventoryService>().ReserveStockAsync(
            OrderId.New(), warehouse, [new StockLine(product, 4)], Deadline(), CancellationToken.None);
        Assert.True(slowResult.IsSuccess);

        Assert.True((await ReserveAsync(OrderId.New(), warehouse, new StockLine(product, 4))).IsSuccess);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            slow.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None));
        Assert.Equal(4, (await StockOfAsync(warehouse, product)).Reserved);
    }

    [Fact]
    public async Task Runner_RetriesAConflict_InAFreshScope_WithFreshData()
    {
        var warehouse = await RegisterWarehouseAsync();
        var product = await database.CreateProductAsync("RT-001");
        await ReceiveAsync(warehouse, product, 5);
        var attempts = 0;

        var result = await database.Runner.RunAsync(async services =>
        {
            attempts++;
            var reserved = await services.GetRequiredService<IInventoryService>().ReserveStockAsync(
                OrderId.New(), warehouse, [new StockLine(product, 2)], Deadline(), CancellationToken.None);

            if (attempts == 1)
            {
                // Someone else reserves the same product between our read and our commit.
                await ReserveAsync(OrderId.New(), warehouse, new StockLine(product, 1));
            }

            await services.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
            return reserved;
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(2, attempts);
        Assert.Equal(3, (await StockOfAsync(warehouse, product)).Reserved);
    }

    [Fact]
    public async Task Runner_GivesUp_AfterMaxAttempts()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => database.Runner.RunAsync<int>(_ =>
        {
            attempts++;
            throw new ConcurrencyConflictException("Always stale.");
        }));

        Assert.Equal(UseCaseRunner.MaxAttempts, attempts);
    }

    [Fact]
    public async Task SecondReservation_ForTheSameOrder_IsStoppedByTheUniqueIndex()
    {
        // A double-clicked "accept": both requests pass the "already reserved?" check before
        // either commits. Different products, so only the OrderId index can catch it.
        var warehouse = await RegisterWarehouseAsync();
        var keyboard = await database.CreateProductAsync("DUP-001");
        var mouse = await database.CreateProductAsync("DUP-002");
        await ReceiveAsync(warehouse, keyboard, 5);
        await ReceiveAsync(warehouse, mouse, 5);
        var order = OrderId.New();

        await using var slow = database.Services.CreateAsyncScope();
        await slow.ServiceProvider.GetRequiredService<IInventoryService>().ReserveStockAsync(
            order, warehouse, [new StockLine(mouse, 1)], Deadline(), CancellationToken.None);
        await ReserveAsync(order, warehouse, new StockLine(keyboard, 1));

        var exception = await Assert.ThrowsAsync<UniqueConstraintViolationException>(() =>
            slow.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None));
        Assert.Equal(InventoryConstraints.ReservationPerOrderIndex, exception.ConstraintName);
        Assert.Equal(0, (await StockOfAsync(warehouse, mouse)).Reserved);
    }

    [Fact]
    public async Task DuplicateWarehouseCode_IsRejected()
    {
        var code = "DUP-" + Interlocked.Increment(ref _nextWarehouse);
        await RegisterWarehouseAsync(code);

        var result = await database.InScopeAsync(services => services.GetRequiredService<RegisterWarehouseHandler>()
            .HandleAsync(new RegisterWarehouseCommand(code.ToLowerInvariant(), "Copy", NextPriority()), CancellationToken.None));

        Assert.Equal("Inventory.WarehouseCodeTaken", result.Error.Code);
    }

    private static int NextPriority() => 1000 + Interlocked.Increment(ref _nextWarehouse);

    private static DateTimeOffset Deadline() => TimeProvider.System.GetUtcNow().AddMinutes(15);

    private async Task<WarehouseId> RegisterWarehouseAsync(string? code = null)
    {
        var number = Interlocked.Increment(ref _nextWarehouse);
        var result = await database.InScopeAsync(services => services.GetRequiredService<RegisterWarehouseHandler>()
            .HandleAsync(new RegisterWarehouseCommand(code ?? "WH-" + number, "Warehouse " + number, number), CancellationToken.None));
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return new WarehouseId(result.Value);
    }

    private async Task ReceiveAsync(WarehouseId warehouse, ProductId product, int quantity)
    {
        var result = await database.InScopeAsync(services => services.GetRequiredService<ReceiveStockHandler>()
            .HandleAsync(new ReceiveStockCommand(warehouse.Value, [new(product.Value, quantity)], Clerk), CancellationToken.None));
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
    }

    /// <summary>What Orders will do: call the contract, then commit its own unit of work.</summary>
    private Task<Result> ReserveAsync(OrderId order, WarehouseId warehouse, params StockLine[] lines) =>
        InventoryCallAsync(inventory => inventory.ReserveStockAsync(order, warehouse, lines, Deadline(), CancellationToken.None));

    private Task<Result> InventoryCallAsync(Func<IInventoryService, Task<Result>> call) =>
        database.Runner.RunAsync(async services =>
        {
            var result = await call(services.GetRequiredService<IInventoryService>());
            if (result.IsSuccess)
            {
                await services.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
            }

            return result;
        });

    private async Task<StockLevel> StockOfAsync(WarehouseId warehouse, ProductId product)
    {
        var stock = await database.InScopeAsync(services => services.GetRequiredService<GetWarehouseStockHandler>()
            .HandleAsync(warehouse.Value, CancellationToken.None));
        return stock.Value.Single(level => level.ProductId == product.Value);
    }
}
