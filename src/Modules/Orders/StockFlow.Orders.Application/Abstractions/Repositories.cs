using StockFlow.Orders.Domain.Orders;
using StockFlow.Orders.Domain.Quotes;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.Application.Abstractions;

/// <summary>
/// Loads and stages Orders aggregates for changes. Same rules as the other modules'
/// repositories: <c>Add</c> only stages, loaded aggregates are tracked, nothing is saved until
/// <c>IUnitOfWork.CommitAsync</c>, and nothing is ever deleted.
/// </summary>
public interface IQuoteRepository
{
    /// <summary>The quote with its lines.</summary>
    Task<CheckoutQuote?> GetByIdAsync(QuoteId quoteId, CancellationToken cancellationToken);

    void Add(CheckoutQuote quote);
}

public interface IOrderRepository
{
    /// <summary>The order with its items and history.</summary>
    Task<Order?> GetByIdAsync(OrderId orderId, CancellationToken cancellationToken);

    /// <summary>Confirmed orders with their items, oldest first, optionally in one warehouse.</summary>
    Task<IReadOnlyList<Order>> ListConfirmedAsync(WarehouseId? warehouseId, int max, CancellationToken cancellationToken);

    void Add(Order order);
}
