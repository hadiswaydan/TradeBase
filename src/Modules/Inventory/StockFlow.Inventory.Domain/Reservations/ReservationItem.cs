using StockFlow.Inventory.Domain.Common;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Inventory.Domain.Reservations;

/// <summary>How much of one product a reservation holds. A value object: no identity of its own.</summary>
public sealed record ReservationItem(ProductId ProductId, Quantity Quantity);
