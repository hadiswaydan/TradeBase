using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;

namespace TradeBase.Notifications.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools; see <c>OrdersDbContextFactory</c>. Never used at runtime.
/// </summary>
internal sealed class NotificationsDbContextFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args)
    {
        var connectionString = SharedSettings.ConnectionString();
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseModuleConnection(session.Connection, NotificationsDbContext.Schema)
            .Options;

        return new NotificationsDbContext(options, session);
    }
}
