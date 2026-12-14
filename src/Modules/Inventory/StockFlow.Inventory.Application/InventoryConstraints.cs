namespace StockFlow.Inventory.Application;

/// <summary>
/// Names of the unique indexes use cases react to. Infrastructure creates the indexes with these
/// exact names. Same idea as Catalog's <c>CatalogConstraints</c>.
/// </summary>
public static class InventoryConstraints
{
    public const string WarehouseCodeIndex = "IX_Warehouses_Code";
    public const string WarehousePriorityIndex = "IX_Warehouses_Priority";
    public const string BalancePerWarehouseAndProductIndex = "IX_InventoryBalances_WarehouseId_ProductId";
    public const string ReservationPerOrderIndex = "IX_Reservations_OrderId";
}
