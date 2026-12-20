using TradeBase.Inventory.Domain.Common;
using TradeBase.Inventory.Domain.Reservations;
using TradeBase.SharedKernel.Ids;
using static TradeBase.Inventory.UnitTests.TestData;

namespace TradeBase.Inventory.UnitTests;

public class InventoryReservationTests
{
    private static readonly DateTimeOffset Deadline = Now.AddMinutes(15);

    [Fact]
    public void Create_IsActive_WithTheGivenItems()
    {
        var orderId = OrderId.New();
        var items = new[] { new ReservationItem(ProductId.New(), Qty(6)) };

        var reservation = InventoryReservation.Create(orderId, WarehouseId.New(), items, Deadline, Now);

        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.Equal(orderId, reservation.OrderId);
        Assert.Equal(items, reservation.Items);
        Assert.Equal(Deadline, reservation.ExpiresAt);
        Assert.Equal(Now, reservation.CreatedAt);
        Assert.Null(reservation.ReleaseReason);
        Assert.Null(reservation.EndedAt);
    }

    [Fact]
    public void Create_WithoutItems_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            InventoryReservation.Create(OrderId.New(), WarehouseId.New(), [], Deadline, Now));
    }

    [Fact]
    public void Create_WithTheSameProductTwice_Throws()
    {
        var productId = ProductId.New();
        var items = new[]
        {
            new ReservationItem(productId, Qty(1)),
            new ReservationItem(productId, Qty(2)),
        };

        Assert.Throws<ArgumentException>(() =>
            InventoryReservation.Create(OrderId.New(), WarehouseId.New(), items, Deadline, Now));
    }

    [Fact]
    public void Create_ExpiringBeforeItIsCreated_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            InventoryReservation.Create(OrderId.New(), WarehouseId.New(), OneItem(), Now, Now));
    }

    [Fact]
    public void Release_Active_ReleasesIt()
    {
        var reservation = ActiveReservation();
        var later = Now.AddMinutes(3);

        var result = reservation.Release(ReleaseReason.Cancelled, later);

        Assert.True(result.IsSuccess);
        Assert.Equal(ReleaseOutcome.Released, result.Value);
        Assert.Equal(ReservationStatus.Released, reservation.Status);
        Assert.Equal(ReleaseReason.Cancelled, reservation.ReleaseReason);
        Assert.Equal(later, reservation.EndedAt);
    }

    [Fact]
    public void Release_Twice_IsIdempotent_AndKeepsTheFirstReason()
    {
        var reservation = ActiveReservation();
        reservation.Release(ReleaseReason.Cancelled, Now.AddMinutes(1));

        var result = reservation.Release(ReleaseReason.Expired, Now.AddMinutes(2));

        Assert.True(result.IsSuccess);
        Assert.Equal(ReleaseOutcome.AlreadyReleased, result.Value);
        Assert.Equal(ReleaseReason.Cancelled, reservation.ReleaseReason);
        Assert.Equal(Now.AddMinutes(1), reservation.EndedAt);
    }

    [Fact]
    public void Release_AfterConsume_Fails()
    {
        var reservation = ActiveReservation();
        reservation.Consume(Now);

        var result = reservation.Release(ReleaseReason.Cancelled, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(InventoryErrors.ReservationAlreadyConsumed, result.Error);
        Assert.Equal(ReservationStatus.Consumed, reservation.Status);
    }

    [Fact]
    public void Consume_Active_ConsumesIt()
    {
        var reservation = ActiveReservation();

        var result = reservation.Consume(Now.AddDays(1));

        Assert.True(result.IsSuccess);
        Assert.Equal(ReservationStatus.Consumed, reservation.Status);
        Assert.Equal(Now.AddDays(1), reservation.EndedAt);
    }

    [Fact]
    public void Consume_AfterRelease_Fails()
    {
        var reservation = ActiveReservation();
        reservation.Release(ReleaseReason.Expired, Now);

        var result = reservation.Consume(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(InventoryErrors.ReservationNotActive, result.Error);
    }

    [Fact]
    public void Consume_Twice_Fails_BecauseThatWouldShipTwice()
    {
        var reservation = ActiveReservation();
        reservation.Consume(Now);

        var result = reservation.Consume(Now);

        Assert.True(result.IsFailure);
        Assert.Equal(InventoryErrors.ReservationNotActive, result.Error);
    }

    private static ReservationItem[] OneItem() => [new ReservationItem(ProductId.New(), Qty(1))];

    private static InventoryReservation ActiveReservation() =>
        InventoryReservation.Create(OrderId.New(), WarehouseId.New(), OneItem(), Deadline, Now);
}
