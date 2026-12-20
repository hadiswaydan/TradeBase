using TradeBase.Inventory.Application.Reservations;
using TradeBase.Inventory.Contracts;
using TradeBase.Inventory.Domain.Common;
using TradeBase.Inventory.Domain.Movements;
using TradeBase.Inventory.Domain.Reservations;
using TradeBase.Inventory.Domain.Warehouses;
using TradeBase.SharedKernel.Ids;
using static TradeBase.Inventory.UnitTests.TestData;

namespace TradeBase.Inventory.UnitTests.Application;

public class ReservationHandlerTests
{
    private static readonly DateTimeOffset Deadline = Now.AddMinutes(15);

    private readonly InventoryWorld _world = new();
    private readonly ProductId _keyboard = ProductId.New();
    private readonly ProductId _mouse = ProductId.New();
    private readonly OrderId _order = OrderId.New();
    private readonly Warehouse _warehouse;

    public ReservationHandlerTests()
    {
        _warehouse = _world.AddWarehouse();
        _world.AddStock(_warehouse.Id, _keyboard, onHand: 10);
        _world.AddStock(_warehouse.Id, _mouse, onHand: 2);
    }

    [Fact]
    public async Task Reserve_RaisesReserved_CreatesTheReservation_AndDoesNotCommit()
    {
        var result = await Reserve(new StockLine(_keyboard, 6), new StockLine(_mouse, 2));

        Assert.True(result.IsSuccess);
        Assert.Equal(6, _world.Balances.Of(_warehouse.Id, _keyboard).Reserved);
        Assert.Equal(2, _world.Balances.Of(_warehouse.Id, _mouse).Reserved);
        var reservation = Assert.Single(_world.Reservations.Reservations);
        Assert.Equal(_order, reservation.OrderId);
        Assert.Equal(Deadline, reservation.ExpiresAt);

        // The calling module (Orders) commits, together with its own changes.
        Assert.Equal(0, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Reserve_IsAllOrNothing_WhenOneLineIsShort()
    {
        var result = await Reserve(new StockLine(_keyboard, 6), new StockLine(_mouse, 3));

        Assert.Equal(InventoryErrors.InsufficientStockCode, result.Error.Code);
        Assert.Contains("2 available", result.Error.Message, StringComparison.Ordinal);
        Assert.Equal(0, _world.Balances.Of(_warehouse.Id, _keyboard).Reserved);
        Assert.Empty(_world.Reservations.Reservations);
    }

    [Fact]
    public async Task Reserve_InAnInactiveWarehouse_IsRejected()
    {
        _warehouse.Deactivate();

        var result = await Reserve(new StockLine(_keyboard, 1));

        Assert.Equal("Inventory.WarehouseInactive", result.Error.Code);
    }

    [Fact]
    public async Task Reserve_TwiceForTheSameOrder_IsRejected()
    {
        await Reserve(new StockLine(_keyboard, 1));

        var second = await Reserve(new StockLine(_keyboard, 1));

        Assert.Equal("Inventory.ReservationAlreadyExists", second.Error.Code);
        Assert.Equal(1, _world.Balances.Of(_warehouse.Id, _keyboard).Reserved);
    }

    [Fact]
    public async Task Reserve_WithADeadlineInThePast_IsRejected()
    {
        var result = await _world.ReserveStock().HandleAsync(
            new ReserveStockCommand(_order, _warehouse.Id, [new StockLine(_keyboard, 1)], Now),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Empty(_world.Reservations.Reservations);
    }

    [Fact]
    public async Task Release_GivesTheStockBack_AndASecondReleaseChangesNothing()
    {
        await Reserve(new StockLine(_keyboard, 6));

        var first = await _world.ReleaseReservation().HandleAsync(_order, StockReleaseReason.Cancelled, CancellationToken.None);
        var second = await _world.ReleaseReservation().HandleAsync(_order, StockReleaseReason.Cancelled, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);

        // Without the AlreadyReleased signal the second call would release 6 more and break the
        // invariant (Reserved would go negative, and the balance would throw).
        Assert.Equal(0, _world.Balances.Of(_warehouse.Id, _keyboard).Reserved);
        var reservation = Assert.Single(_world.Reservations.Reservations);
        Assert.Equal(ReservationStatus.Released, reservation.Status);
        Assert.Equal(ReleaseReason.Cancelled, reservation.ReleaseReason);
    }

    [Fact]
    public async Task Consume_ShipsTheReservedUnits_WithShipmentMovementsPointingToTheOrder()
    {
        await Reserve(new StockLine(_keyboard, 6));

        var result = await _world.ConsumeReservation().HandleAsync(_order, Clerk, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var balance = _world.Balances.Of(_warehouse.Id, _keyboard);
        Assert.Equal(4, balance.OnHand);
        Assert.Equal(0, balance.Reserved);
        var movement = Assert.Single(_world.Movements.Movements);
        Assert.Equal(MovementType.Shipment, movement.Type);
        Assert.Equal(-6, movement.QuantityChange);
        Assert.Equal(MovementReference.ForOrder(_order), movement.Reference);
    }

    [Fact]
    public async Task Release_AfterConsume_AndConsume_AfterRelease_AreRejected()
    {
        var shipped = OrderId.New();
        var cancelled = OrderId.New();
        await ReserveFor(shipped, new StockLine(_keyboard, 1));
        await ReserveFor(cancelled, new StockLine(_keyboard, 1));
        await _world.ConsumeReservation().HandleAsync(shipped, Clerk, CancellationToken.None);
        await _world.ReleaseReservation().HandleAsync(cancelled, StockReleaseReason.Expired, CancellationToken.None);

        var releaseShipped = await _world.ReleaseReservation().HandleAsync(shipped, StockReleaseReason.Cancelled, CancellationToken.None);
        var consumeCancelled = await _world.ConsumeReservation().HandleAsync(cancelled, Clerk, CancellationToken.None);

        Assert.Equal(InventoryErrors.ReservationAlreadyConsumed, releaseShipped.Error);
        Assert.Equal(InventoryErrors.ReservationNotActive, consumeCancelled.Error);
    }

    [Fact]
    public async Task UnknownOrder_IsNotFound()
    {
        var result = await _world.ReleaseReservation().HandleAsync(OrderId.New(), StockReleaseReason.Cancelled, CancellationToken.None);

        Assert.Equal("Inventory.ReservationNotFound", result.Error.Code);
    }

    private Task<SharedKernel.Results.Result> Reserve(params StockLine[] lines) => ReserveFor(_order, lines);

    private Task<SharedKernel.Results.Result> ReserveFor(OrderId orderId, params StockLine[] lines) =>
        _world.ReserveStock().HandleAsync(
            new ReserveStockCommand(orderId, _warehouse.Id, lines, Deadline),
            CancellationToken.None);
}
