using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Inventory.Domain.Common;

/// <summary>
/// Every expected failure the Inventory domain can report (F1). Codes are stable; clients may
/// depend on them.
/// </summary>
public static class InventoryErrors
{
    public const string InsufficientStockCode = "Inventory.InsufficientStock";

    public static readonly Error ReservationAlreadyConsumed = Error.Conflict(
        "Inventory.ReservationAlreadyConsumed",
        "The reservation has already been shipped, so it can no longer be released.");

    public static readonly Error ReservationNotActive = Error.Conflict(
        "Inventory.ReservationNotActive",
        "Only an active reservation can be consumed.");

    public static Error InsufficientStock(WarehouseId warehouseId, ProductId productId, int requested, int available) =>
        Error.BusinessRule(
            InsufficientStockCode,
            $"Warehouse {warehouseId} has {available} available of product {productId}, but {requested} were requested.");
}
