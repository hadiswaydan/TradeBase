using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;

namespace TradeBase.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools, like each module's factory. Never used at runtime.
/// </summary>
internal sealed class OutboxDbContextFactory : IDesignTimeDbContextFactory<OutboxDbContext>
{
    public OutboxDbContext CreateDbContext(string[] args)
    {
        var connectionString = SharedSettings.ConnectionString();
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<OutboxDbContext>()
            .UseModuleConnection(session.Connection, OutboxDbContext.Schema)
            .Options;

        return new OutboxDbContext(options, session);
    }
}
