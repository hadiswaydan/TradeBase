using TradeBase.BuildingBlocks.Application.Queries;

namespace TradeBase.Orders.Application.Abstractions;

/// <summary>
/// Read side, as in the other modules: flat records, no tracking, never used to change data.
/// </summary>
public interface IOrdersReadStore
{
    Task<QuoteDetails?> GetQuoteAsync(Guid quoteId, CancellationToken cancellationToken);

    Task<OrderDetails?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>The customer's orders, newest first.</summary>
    Task<PagedResult<OrderSummary>> ListCustomerOrdersAsync(
        Guid customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>
    /// Orders still waiting for payment whose deadline is before <paramref name="now"/>, oldest
    /// deadline first, at most <paramref name="max"/>. Used by the Worker's expiration job (D3).
    /// </summary>
    Task<IReadOnlyList<Guid>> ListOverdueOrderIdsAsync(DateTimeOffset now, int max, CancellationToken cancellationToken);
}

/// <summary>A quote as the customer sees it.</summary>
/// <param name="Status">Open, Accepted, Rejected or Superseded. An open quote past <see cref="ExpiresAt"/> can't be accepted.</param>
/// <param name="OrderId">Set once accepted.</param>
/// <param name="SupersededBy">Set when a newer quote replaced it.</param>
/// <param name="OfferedTotal">What the order would cost: offered quantities at the quoted prices.</param>
public sealed record QuoteDetails(
    Guid QuoteId,
    Guid CustomerId,
    Guid WarehouseId,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    Guid? OrderId,
    Guid? SupersededBy,
    decimal OfferedTotal,
    string Currency,
    IReadOnlyList<QuoteLineDetails> Lines);

/// <summary>One row of the "requested vs offered" table (spec 1.3).</summary>
public sealed record QuoteLineDetails(
    Guid ProductId,
    string Sku,
    string ProductName,
    decimal UnitPrice,
    int Requested,
    int Offered);

public sealed record OrderDetails(
    Guid OrderId,
    Guid CustomerId,
    Guid WarehouseId,
    Guid QuoteId,
    string Status,
    decimal Total,
    string Currency,
    DateTimeOffset CreatedAt,
    DateTimeOffset PaymentDeadline,
    IReadOnlyList<OrderItemDetails> Items,
    IReadOnlyList<OrderHistoryEntry> History);

public sealed record OrderItemDetails(
    Guid OrderItemId,
    Guid ProductId,
    string Sku,
    string ProductName,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal);

/// <param name="From">Null for the first entry (placement).</param>
public sealed record OrderHistoryEntry(string? From, string To, DateTimeOffset ChangedAt, string ChangedBy);

public sealed record OrderSummary(
    Guid OrderId,
    string Status,
    decimal Total,
    string Currency,
    int ItemCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset PaymentDeadline);
