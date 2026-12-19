using Microsoft.EntityFrameworkCore;
using StockFlow.Orders.Application.Abstractions;
using StockFlow.Orders.Domain.Orders;
using StockFlow.Orders.Domain.Quotes;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.Infrastructure.Persistence;

// Lines and items are plain one-to-many relationships, so they must be included explicitly.
// The order history is owned, so it loads with the order automatically.

internal sealed class QuoteRepository(OrdersDbContext db) : IQuoteRepository
{
    public Task<CheckoutQuote?> GetByIdAsync(QuoteId quoteId, CancellationToken cancellationToken) =>
        db.Quotes.Include(quote => quote.Lines).FirstOrDefaultAsync(quote => quote.Id == quoteId, cancellationToken);

    public void Add(CheckoutQuote quote) => db.Quotes.Add(quote);
}

internal sealed class OrderRepository(OrdersDbContext db) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(OrderId orderId, CancellationToken cancellationToken) =>
        db.Orders.Include(order => order.Items).FirstOrDefaultAsync(order => order.Id == orderId, cancellationToken);

    public async Task<IReadOnlyList<Order>> ListConfirmedAsync(WarehouseId? warehouseId, int max, CancellationToken cancellationToken)
    {
        var confirmed = db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Where(order => order.Status == OrderStatus.Confirmed);
        if (warehouseId is not null)
        {
            confirmed = confirmed.Where(order => order.WarehouseId == warehouseId);
        }

        return await confirmed
            .OrderBy(order => order.CreatedAt)
            .Take(max)
            .ToListAsync(cancellationToken);
    }

    public void Add(Order order) => db.Orders.Add(order);
}
