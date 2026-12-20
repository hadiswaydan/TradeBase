using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;
using StockFlow.Notifications.Domain.Notifications;

namespace StockFlow.Notifications.Infrastructure.Persistence;

/// <summary>Notifications' view of the database: its own table, in the <c>notifications</c> schema (F5).</summary>
public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options, DatabaseSession session)
    : ModuleDbContext(options, session)
{
    public const string Schema = "notifications";

    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.AddSharedIdConversions();
        configurationBuilder.Properties<NotificationId>().HaveConversion<NotificationIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationsDbContext).Assembly);
    }
}

internal sealed class NotificationIdConverter()
    : ValueConverter<NotificationId, Guid>(id => id.Value, value => new NotificationId(value));
