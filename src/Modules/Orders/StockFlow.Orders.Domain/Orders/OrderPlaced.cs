using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.Domain.Orders;

/// <summary>A customer accepted a quote and the order exists, waiting for payment.</summary>
public sealed record OrderPlaced(OrderId OrderId, CustomerId CustomerId, Money Total, DateTimeOffset OccurredAt)
    : IDomainEvent;
