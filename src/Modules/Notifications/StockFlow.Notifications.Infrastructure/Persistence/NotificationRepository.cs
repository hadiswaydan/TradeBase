using Microsoft.EntityFrameworkCore;
using StockFlow.Notifications.Application.Abstractions;
using StockFlow.Notifications.Domain.Notifications;

namespace StockFlow.Notifications.Infrastructure.Persistence;

internal sealed class NotificationRepository(NotificationsDbContext db) : INotificationRepository
{
    public Task<bool> ExistsAsync(NotificationKind kind, Guid aboutId, string recipient, CancellationToken cancellationToken) =>
        db.Notifications.AnyAsync(
            notification => notification.Kind == kind
                && notification.AboutId == aboutId
                && notification.Recipient == recipient,
            cancellationToken);

    public void Add(Notification notification) => db.Notifications.Add(notification);
}
