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
/// <c>migrations add</c> doesn't connect at all. <c>database update</c> does: it uses the
/// <c>TRADEBASE_CONNECTION</c> environment variable if set, otherwise the local developer
/// database.
/// </remarks>
internal sealed class CatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    private const string LocalDatabase =
        "Server=(localdb)\\MSSQLLocalDB;Database=TradeBase;Trusted_Connection=True;TrustServerCertificate=True";

    public CatalogDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("TRADEBASE_CONNECTION") ?? LocalDatabase;
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseModuleConnection(session.Connection, CatalogDbContext.Schema)
            .Options;

        return new CatalogDbContext(options, session);
    }
}
