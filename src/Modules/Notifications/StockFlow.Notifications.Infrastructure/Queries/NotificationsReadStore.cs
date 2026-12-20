using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Application.Queries;
using StockFlow.Notifications.Application.Abstractions;
using StockFlow.Notifications.Domain.Notifications;
using StockFlow.Notifications.Infrastructure.Persistence;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Notifications.Infrastructure.Queries;

/// <summary>No tracking, flat records. Never used to change data.</summary>
internal sealed class NotificationsReadStore(NotificationsDbContext db) : INotificationsReadStore
{
    public async Task<PagedResult<NotificationSummary>> ListForCustomerAsync(
        Guid customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var id = new CustomerId(customerId);
        var query = db.Notifications.AsNoTracking().Where(notification => notification.CustomerId == id);

        var totalCount = await query.CountAsync(cancellationToken);
        var notifications = await query
            .OrderByDescending(notification => notification.SentAt)
            .ThenByDescending(notification => notification.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = new List<NotificationSummary>();
        foreach (var notification in notifications)
        {
            items.Add(ToSummary(notification));
        }

        return new PagedResult<NotificationSummary>(items, page, pageSize, totalCount);
    }

    private static NotificationSummary ToSummary(Notification notification) =>
        new(
            notification.Id.Value,
            notification.Kind.ToString(),
            notification.OrderId.Value,
            notification.Recipient,
            notification.Subject,
            notification.Body,
            notification.SentAt);
}
