using StockFlow.Inventory.Application;
using StockFlow.Inventory.Contracts;
using StockFlow.Inventory.Domain.Common;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.UnitTests;

/// <summary>
/// Other modules react to the codes published in <see cref="InventoryErrorCodes"/>. These tests
/// make sure the errors Inventory actually returns still carry those codes.
/// </summary>
public class ContractTests
{
    [Fact]
    public void InsufficientStock_UsesThePublishedCode()
    {
        Assert.Equal(InventoryErrorCodes.InsufficientStock, InventoryErrors.InsufficientStockCode);
        Assert.Equal(
            InventoryErrorCodes.InsufficientStock,
            InventoryApplicationErrors.InsufficientStock(WarehouseId.New(), [new Shortage(ProductId.New(), 5, 1)]).Code);
    }

    [Fact]
    public void WarehouseInactive_UsesThePublishedCode() =>
        Assert.Equal(InventoryErrorCodes.WarehouseInactive, InventoryApplicationErrors.WarehouseInactive(Guid.CreateVersion7()).Code);
}
