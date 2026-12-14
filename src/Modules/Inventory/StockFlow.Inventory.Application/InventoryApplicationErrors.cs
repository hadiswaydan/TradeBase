using StockFlow.Inventory.Contracts;
using StockFlow.Inventory.Domain.Common;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Inventory.Application;

/// <summary>
/// Failures that need data no single aggregate can see. Failures a single aggregate can detect
/// live in the domain's <see cref="InventoryErrors"/>.
/// </summary>
public static class InventoryApplicationErrors
{
    public static Error WarehouseNotFound(Guid warehouseId) =>
        Error.NotFound("Inventory.WarehouseNotFound", $"Warehouse {warehouseId} does not exist.");

    public static Error WarehouseInactive(Guid warehouseId) =>
        Error.BusinessRule(InventoryErrorCodes.WarehouseInactive, $"Warehouse {warehouseId} is inactive and takes no new reservations.");

    public static Error WarehouseCodeTaken(string code) =>
        Error.Conflict("Inventory.WarehouseCodeTaken", $"A warehouse with code '{code}' already exists.");

    public static Error WarehousePriorityTaken(int priority) =>
        Error.Conflict("Inventory.WarehousePriorityTaken", $"Another warehouse already has priority {priority}.");

    public static Error ProductsNotFound(IEnumerable<ProductId> productIds) =>
        Error.NotFound("Inventory.ProductNotFound", $"Unknown products: {string.Join(", ", productIds)}.");

    public static Error ReservationNotFound(OrderId orderId) =>
        Error.NotFound("Inventory.ReservationNotFound", $"Order {orderId} has no reservation.");

    public static Error ReservationAlreadyExists(OrderId orderId) =>
        Error.Conflict("Inventory.ReservationAlreadyExists", $"Order {orderId} already has a reservation.");

    /// <summary>One error listing every short line, with the same code as the domain's single-line error.</summary>
    public static Error InsufficientStock(WarehouseId warehouseId, IEnumerable<Shortage> shortages) =>
        Error.BusinessRule(
            InventoryErrors.InsufficientStockCode,
            string.Join(
                " ",
                shortages.Select(shortage => InventoryErrors
                    .InsufficientStock(warehouseId, shortage.ProductId, shortage.Requested, shortage.Available)
                    .Message)));
}

/// <summary>A line that can't be met: how much was asked for and how much is available now.</summary>
public sealed record Shortage(ProductId ProductId, int Requested, int Available);
