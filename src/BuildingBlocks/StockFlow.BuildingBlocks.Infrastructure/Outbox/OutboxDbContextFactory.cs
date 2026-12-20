using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;

namespace StockFlow.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools, like each module's factory. Never used at runtime.
/// </summary>
internal sealed class OutboxDbContextFactory : IDesignTimeDbContextFactory<OutboxDbContext>
{
    private const string LocalDatabase =
        "Server=(localdb)\\MSSQLLocalDB;Database=StockFlow;Trusted_Connection=True;TrustServerCertificate=True";

    public OutboxDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("STOCKFLOW_CONNECTION") ?? LocalDatabase;
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<OutboxDbContext>()
            .UseModuleConnection(session.Connection, OutboxDbContext.Schema)
            .Options;

        return new OutboxDbContext(options, session);
    }
}
