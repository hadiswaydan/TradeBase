using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeBase.Notifications.Domain.Notifications;

namespace TradeBase.Notifications.Infrastructure.Persistence;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");

        builder.HasKey(notification => notification.Id);
        builder.Property(notification => notification.Id).ValueGeneratedNever();

        builder.Property(notification => notification.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(notification => notification.AboutId);
        builder.Property(notification => notification.CustomerId);
        builder.Property(notification => notification.OrderId);
        builder.Property(notification => notification.Recipient).HasMaxLength(Notification.RecipientMaxLength);
        builder.Property(notification => notification.Subject).HasMaxLength(Notification.SubjectMaxLength);
        builder.Property(notification => notification.Body).HasMaxLength(Notification.BodyMaxLength);
        builder.Property(notification => notification.SentAt);

        // N2: one email per kind, thing and person. A repeated event finds it and sends nothing;
        // two Workers racing are stopped here. No foreign keys to other modules' tables (D8).
        builder.HasIndex(notification => new { notification.Kind, notification.AboutId, notification.Recipient })
            .IsUnique()
            .HasDatabaseName("IX_Notifications_Kind_AboutId_Recipient");

        // "My notifications, newest first."
        builder.HasIndex(notification => new { notification.CustomerId, notification.SentAt });

        builder.Ignore(notification => notification.DomainEvents);
    }
}
