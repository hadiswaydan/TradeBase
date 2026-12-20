using TradeBase.Inventory.Domain.Balances;
using TradeBase.Inventory.Domain.Common;
using TradeBase.Inventory.Domain.Movements;
using TradeBase.SharedKernel.Ids;
using static TradeBase.Inventory.UnitTests.TestData;

namespace TradeBase.Inventory.UnitTests;

public class InventoryBalanceTests
{
    [Fact]
    public void Open_StartsEmpty()
    {
        var warehouseId = WarehouseId.New();
        var productId = ProductId.New();

        var balance = InventoryBalance.Open(warehouseId, productId);

        Assert.Equal(warehouseId, balance.WarehouseId);
        Assert.Equal(productId, balance.ProductId);
        Assert.Equal(0, balance.OnHand);
        Assert.Equal(0, balance.Reserved);
        Assert.Equal(0, balance.Available);
    }

    [Fact]
    public void Receive_IncreasesOnHand_AndReturnsAPositiveReceiptMovement()
    {
        var balance = Balance(onHand: 4);
        var reference = AnyReceipt();

        var movement = balance.Receive(Qty(6), reference, Clerk, Now);

        Assert.Equal(10, balance.OnHand);
        Assert.Equal(MovementType.Receipt, movement.Type);
        Assert.Equal(6, movement.QuantityChange);
        Assert.Equal(reference, movement.Reference);
        Assert.Equal(Now, movement.OccurredAt);
        Assert.Equal(balance.WarehouseId, movement.WarehouseId);
        Assert.Equal(balance.ProductId, movement.ProductId);
    }

    [Fact]
    public void Reserve_WithinAvailable_IncreasesReservedOnly()
    {
        var balance = Balance(onHand: 10);

        var result = balance.Reserve(Qty(6));

        Assert.True(result.IsSuccess);
        Assert.Equal(10, balance.OnHand);
        Assert.Equal(6, balance.Reserved);
        Assert.Equal(4, balance.Available);
    }

    [Fact]
    public void Reserve_ExactlyAllAvailable_Succeeds()
    {
        var balance = Balance(onHand: 6);

        var result = balance.Reserve(Qty(6));

        Assert.True(result.IsSuccess);
        Assert.Equal(0, balance.Available);
    }

    [Fact]
    public void Reserve_MoreThanAvailable_FailsAndChangesNothing()
    {
        var balance = Balance(onHand: 6);

        var result = balance.Reserve(Qty(10));

        Assert.True(result.IsFailure);
        Assert.Equal(InventoryErrors.InsufficientStockCode, result.Error.Code);
        Assert.Equal(6, balance.OnHand);
        Assert.Equal(0, balance.Reserved);
    }

    [Fact]
    public void Reserve_CountsStockAlreadyReservedByOthers()
    {
        // The exercise from the spec: 6 on hand, another customer reserves 4,
        // so the original 6 can no longer be reserved.
        var balance = Balance(onHand: 6);
        balance.Reserve(Qty(4));

        var result = balance.Reserve(Qty(6));

        Assert.True(result.IsFailure);
        Assert.Equal(4, balance.Reserved);
        Assert.Equal(2, balance.Available);
    }

    [Fact]
    public void Release_DecreasesReserved()
    {
        var balance = Balance(onHand: 10, reserved: 6);

        balance.Release(Qty(6));

        Assert.Equal(0, balance.Reserved);
        Assert.Equal(10, balance.Available);
    }

    [Fact]
    public void Release_MoreThanReserved_Throws_BecauseItMeansABug()
    {
        var balance = Balance(onHand: 10, reserved: 2);

        Assert.Throws<InvalidOperationException>(() => balance.Release(Qty(3)));
        Assert.Equal(2, balance.Reserved);
    }

    [Fact]
    public void Ship_DecreasesOnHandAndReserved_AndReturnsANegativeMovement()
    {
        var balance = Balance(onHand: 10, reserved: 6);

        var movement = balance.Ship(Qty(6), AnyOrder(), Clerk, Now);

        Assert.Equal(4, balance.OnHand);
        Assert.Equal(0, balance.Reserved);
        Assert.Equal(4, balance.Available);
        Assert.Equal(MovementType.Shipment, movement.Type);
        Assert.Equal(-6, movement.QuantityChange);
    }

    [Fact]
    public void Ship_MoreThanReserved_Throws_EvenWhenOnHandIsEnough()
    {
        var balance = Balance(onHand: 10, reserved: 2);

        Assert.Throws<InvalidOperationException>(() => balance.Ship(Qty(5), AnyOrder(), Clerk, Now));
        Assert.Equal(10, balance.OnHand);
        Assert.Equal(2, balance.Reserved);
    }

    [Fact]
    public void TransferOut_WithinAvailable_DecreasesOnHand()
    {
        var balance = Balance(onHand: 10, reserved: 6);

        var result = balance.TransferOut(Qty(4), AnyTransfer(), Clerk, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(6, balance.OnHand);
        Assert.Equal(6, balance.Reserved);
        Assert.Equal(MovementType.TransferOut, result.Value.Type);
        Assert.Equal(-4, result.Value.QuantityChange);
    }

    [Fact]
    public void TransferOut_CannotTakeReservedStock()
    {
        // 10 on hand, but 6 are promised to an order: only 4 may leave (D4).
        var balance = Balance(onHand: 10, reserved: 6);

        var result = balance.TransferOut(Qty(5), AnyTransfer(), Clerk, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(InventoryErrors.InsufficientStockCode, result.Error.Code);
        Assert.Equal(10, balance.OnHand);
    }

    [Fact]
    public void TransferIn_IncreasesOnHand_AndReturnsAPositiveMovement()
    {
        var balance = Balance(onHand: 0);

        var movement = balance.TransferIn(Qty(3), AnyTransfer(), Clerk, Now);

        Assert.Equal(3, balance.OnHand);
        Assert.Equal(MovementType.TransferIn, movement.Type);
        Assert.Equal(3, movement.QuantityChange);
    }

    [Fact]
    public void SumOfMovements_AlwaysEqualsOnHand()
    {
        // The audit check from the design: every change to OnHand has a movement.
        var balance = InventoryBalance.Open(WarehouseId.New(), ProductId.New());
        var movements = new List<InventoryMovement>
        {
            balance.Receive(Qty(20), AnyReceipt(), Clerk, Now),
        };

        balance.Reserve(Qty(8));
        movements.Add(balance.Ship(Qty(5), AnyOrder(), Clerk, Now));
        balance.Release(Qty(3));
        movements.Add(balance.TransferOut(Qty(7), AnyTransfer(), Clerk, Now).Value);
        movements.Add(balance.TransferIn(Qty(2), AnyTransfer(), Clerk, Now));

        Assert.Equal(balance.OnHand, movements.Sum(movement => movement.QuantityChange));
        Assert.Equal(10, balance.OnHand);
        Assert.Equal(0, balance.Reserved);
    }
}
