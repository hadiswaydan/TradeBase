using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;

namespace TradeBase.Inventory.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools, which need to build the context without the app's
/// dependency injection. Never used at runtime.
/// </summary>
/// <remarks>
/// <c>migrations add</c> doesn't connect at all. <c>database update</c> does: it uses the connection
/// string in <c>appsettings.Shared.json</c>, through <c>SharedSettings</c>.
/// </remarks>
internal sealed class InventoryDbContextFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args)
    {
        var connectionString = SharedSettings.ConnectionString();
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseModuleConnection(session.Connection, InventoryDbContext.Schema)
            .Options;

        return new InventoryDbContext(options, session);
    }
}
