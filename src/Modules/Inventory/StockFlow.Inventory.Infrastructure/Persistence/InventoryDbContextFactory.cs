using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;

namespace StockFlow.Inventory.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools, which need to build the context without the app's
/// dependency injection. Never used at runtime.
/// </summary>
/// <remarks>
/// <c>migrations add</c> doesn't connect at all. <c>database update</c> does: it uses the
/// <c>STOCKFLOW_CONNECTION</c> environment variable if set, otherwise the local developer
/// database.
/// </remarks>
internal sealed class InventoryDbContextFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    private const string LocalDatabase =
        "Server=(localdb)\\MSSQLLocalDB;Database=StockFlow;Trusted_Connection=True;TrustServerCertificate=True";

    public InventoryDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("STOCKFLOW_CONNECTION") ?? LocalDatabase;
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseModuleConnection(session.Connection, InventoryDbContext.Schema)
            .Options;

        return new InventoryDbContext(options, session);
    }
}
