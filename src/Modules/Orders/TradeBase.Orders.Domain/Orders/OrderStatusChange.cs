namespace TradeBase.Orders.Domain.Orders;

/// <summary>
/// One entry in an order's history (spec 3.3 <c>OrderStatusHistory</c>, spec 1.5 "all
/// transitions are recorded"). Append-only: the order adds entries and never changes them.
/// </summary>
/// <param name="From">Null for the first entry, when the order was placed.</param>
/// <param name="ChangedBy"><c>user:{id}</c>, or <c>system</c> for the Worker. See <c>OrderActors</c>.</param>
public sealed record OrderStatusChange(OrderStatus? From, OrderStatus To, DateTimeOffset ChangedAt, string ChangedBy);
