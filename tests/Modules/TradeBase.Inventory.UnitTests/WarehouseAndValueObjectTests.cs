using TradeBase.Inventory.Domain.Common;
using TradeBase.Inventory.Domain.Transfers;
using TradeBase.Inventory.Domain.Warehouses;
using TradeBase.SharedKernel.Ids;
using static TradeBase.Inventory.UnitTests.TestData;

namespace TradeBase.Inventory.UnitTests;

public class QuantityTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Quantity_MustBePositive(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Quantity(value));
    }

    [Fact]
    public void Quantities_WithTheSameValue_AreEqual()
    {
        Assert.Equal(new Quantity(5), new Quantity(5));
    }
}

public class WarehouseCodeTests
{
    [Fact]
    public void Code_IsTrimmedAndUpperCased()
    {
        var code = new WarehouseCode("  ams-01 ");

        Assert.Equal("AMS-01", code.Value);
        Assert.Equal(new WarehouseCode("AMS-01"), code);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("-AMS")]
    [InlineData("AMS-")]
    [InlineData("AMS--01")]
    [InlineData("AMS_01")]
    [InlineData("AMS 01")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU")]
    public void InvalidCodes_AreRejected(string value)
    {
        Assert.False(WarehouseCode.IsValid(value));
        Assert.Throws<ArgumentException>(() => new WarehouseCode(value));
    }

    [Theory]
    [InlineData("AB")]
    [InlineData("AMS-01")]
    [InlineData("ROT-NORTH-2")]
    public void ValidCodes_AreAccepted(string value)
    {
        Assert.True(WarehouseCode.IsValid(value));
    }
}

public class WarehouseTests
{
    [Fact]
    public void Register_IsActive_WithATrimmedName()
    {
        var warehouse = Warehouse.Register(new WarehouseCode("AMS-01"), "  Amsterdam  ", priority: 1);

        Assert.True(warehouse.IsActive);
        Assert.Equal("Amsterdam", warehouse.Name);
        Assert.Equal(1, warehouse.Priority);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Priority_MustBeAtLeastOne(int priority)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Warehouse.Register(new WarehouseCode("AMS-01"), "Amsterdam", priority));
    }

    [Fact]
    public void Name_CannotBeBlank()
    {
        Assert.Throws<ArgumentException>(() =>
            Warehouse.Register(new WarehouseCode("AMS-01"), "   ", priority: 1));
    }

    [Fact]
    public void Deactivate_IsIdempotent()
    {
        var warehouse = Warehouse.Register(new WarehouseCode("AMS-01"), "Amsterdam", priority: 1);

        warehouse.Deactivate();
        warehouse.Deactivate();

        Assert.False(warehouse.IsActive);
    }
}

public class StockTransferTests
{
    [Fact]
    public void Create_RecordsTheTransfer()
    {
        var source = WarehouseId.New();
        var destination = WarehouseId.New();
        var items = new[] { new TransferItem(ProductId.New(), Qty(4)) };

        var transfer = StockTransfer.Create(source, destination, items, Clerk, Now);

        Assert.Equal(source, transfer.SourceWarehouseId);
        Assert.Equal(destination, transfer.DestinationWarehouseId);
        Assert.Equal(items, transfer.Items);
        Assert.Equal(Now, transfer.CreatedAt);
    }

    [Fact]
    public void Create_ToTheSameWarehouse_Throws()
    {
        var warehouse = WarehouseId.New();

        Assert.Throws<ArgumentException>(() =>
            StockTransfer.Create(warehouse, warehouse, [new TransferItem(ProductId.New(), Qty(1))], Clerk, Now));
    }

    [Fact]
    public void Create_WithoutItems_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            StockTransfer.Create(WarehouseId.New(), WarehouseId.New(), [], Clerk, Now));
    }

    [Fact]
    public void Create_WithTheSameProductTwice_Throws()
    {
        var productId = ProductId.New();
        var items = new[]
        {
            new TransferItem(productId, Qty(1)),
            new TransferItem(productId, Qty(2)),
        };

        Assert.Throws<ArgumentException>(() =>
            StockTransfer.Create(WarehouseId.New(), WarehouseId.New(), items, Clerk, Now));
    }
}
