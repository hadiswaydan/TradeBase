using TradeBase.Inventory.Domain.Common;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Inventory.Domain.Reservations;

/// <summary>How much of one product a reservation holds. A value object: no identity of its own.</summary>
public sealed record ReservationItem(ProductId ProductId, Quantity Quantity);
