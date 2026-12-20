using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;

namespace TradeBase.Catalog.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools, which need to build the context without the app's
/// dependency injection. Never used at runtime.
/// </summary>
/// <remarks>
/// <c>migrations add</c> doesn't connect at all. <c>database update</c> does: it uses the connection
/// string in <c>appsettings.Shared.json</c>, through <c>SharedSettings</c>.
/// </remarks>
internal sealed class CatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var connectionString = SharedSettings.ConnectionString();
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseModuleConnection(session.Connection, CatalogDbContext.Schema)
            .Options;

        return new CatalogDbContext(options, session);
    }
}
