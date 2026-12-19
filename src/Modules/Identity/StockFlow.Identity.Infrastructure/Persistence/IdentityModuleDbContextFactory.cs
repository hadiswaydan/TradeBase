using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;

namespace StockFlow.Identity.Infrastructure.Persistence;

/// <summary>For the <c>dotnet ef</c> tools only; same as Catalog's factory.</summary>
internal sealed class IdentityModuleDbContextFactory : IDesignTimeDbContextFactory<IdentityModuleDbContext>
{
    private const string LocalDatabase =
        "Server=(localdb)\\MSSQLLocalDB;Database=StockFlow;Trusted_Connection=True;TrustServerCertificate=True";

    public IdentityModuleDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("STOCKFLOW_CONNECTION") ?? LocalDatabase;
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<IdentityModuleDbContext>()
            .UseModuleConnection(session.Connection, IdentityModuleDbContext.Schema)
            .Options;

        return new IdentityModuleDbContext(options, session);
    }
}
