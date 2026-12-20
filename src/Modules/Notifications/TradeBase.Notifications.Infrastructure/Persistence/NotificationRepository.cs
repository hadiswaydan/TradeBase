using Microsoft.EntityFrameworkCore;
using TradeBase.Notifications.Application.Abstractions;
using TradeBase.Notifications.Domain.Notifications;

namespace TradeBase.Notifications.Infrastructure.Persistence;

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
