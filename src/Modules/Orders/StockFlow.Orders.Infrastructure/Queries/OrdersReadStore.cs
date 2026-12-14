using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Application.Queries;
using StockFlow.Orders.Application.Abstractions;
using StockFlow.Orders.Application.Checkout;
using StockFlow.Orders.Domain.Orders;
using StockFlow.Orders.Domain.Quotes;
using StockFlow.Orders.Infrastructure.Persistence;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.Infrastructure.Queries;

/// <summary>No tracking, flat records. Never used to change data.</summary>
internal sealed class OrdersReadStore(OrdersDbContext db) : IOrdersReadStore
{
    public async Task<QuoteDetails?> GetQuoteAsync(Guid quoteId, CancellationToken cancellationToken)
    {
        if (quoteId == Guid.Empty)
        {
            return null;
        }

        var quote = await db.Quotes
            .AsNoTracking()
            .Include(quote => quote.Lines)
            .FirstOrDefaultAsync(quote => quote.Id == new QuoteId(quoteId), cancellationToken);
        return quote?.ToDetails();
    }

    public async Task<OrderDetails?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty)
        {
            return null;
        }

        var order = await db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .FirstOrDefaultAsync(order => order.Id == new OrderId(orderId), cancellationToken);
        if (order is null)
        {
            return null;
        }

        return new OrderDetails(
            order.Id.Value,
            order.CustomerId.Value,
            order.WarehouseId.Value,
            order.QuoteId.Value,
            order.Status.ToString(),
            order.Total.Amount,
            order.Total.Currency.Code,
            order.CreatedAt,
            order.PaymentDeadline,
            order.Items
                .Select(item => new OrderItemDetails(
                    item.Id.Value,
                    item.ProductId.Value,
                    item.Sku,
                    item.ProductName,
                    item.UnitPrice.Amount,
                    item.Quantity,
                    item.LineTotal.Amount))
                .ToList(),
            order.History
                .OrderBy(change => change.ChangedAt)
                .Select(change => new OrderHistoryEntry(change.From?.ToString(), change.To.ToString(), change.ChangedAt, change.ChangedBy))
                .ToList());
    }

    public async Task<PagedResult<OrderSummary>> ListCustomerOrdersAsync(
        Guid customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var customer = new CustomerId(customerId);
        var mine = db.Orders.AsNoTracking().Where(order => order.CustomerId == customer);

        var totalCount = await mine.CountAsync(cancellationToken);
        var rows = await mine
            .OrderByDescending(order => order.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(order => new
            {
                order.Id,
                order.Status,
                order.Total,
                ItemCount = order.Items.Count,
                order.CreatedAt,
                order.PaymentDeadline,
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row => new OrderSummary(
                row.Id.Value,
                row.Status.ToString(),
                row.Total.Amount,
                row.Total.Currency.Code,
                row.ItemCount,
                row.CreatedAt,
                row.PaymentDeadline))
            .ToList();
        return new PagedResult<OrderSummary>(items, page, pageSize, totalCount);
    }

    public async Task<IReadOnlyList<Guid>> ListOverdueOrderIdsAsync(DateTimeOffset now, int max, CancellationToken cancellationToken)
    {
        var ids = await db.Orders
            .AsNoTracking()
            .Where(order => order.Status == OrderStatus.PendingPayment && order.PaymentDeadline < now)
            .OrderBy(order => order.PaymentDeadline)
            .Take(max)
            .Select(order => order.Id)
            .ToListAsync(cancellationToken);
        return ids.Select(id => id.Value).ToList();
    }
}
