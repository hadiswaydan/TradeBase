using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;

namespace TradeBase.Identity.Infrastructure.Persistence;

/// <summary>For the <c>dotnet ef</c> tools only; same as Catalog's factory.</summary>
internal sealed class IdentityModuleDbContextFactory : IDesignTimeDbContextFactory<IdentityModuleDbContext>
{
    public IdentityModuleDbContext CreateDbContext(string[] args)
    {
        var connectionString = SharedSettings.ConnectionString();
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<IdentityModuleDbContext>()
            .UseModuleConnection(session.Connection, IdentityModuleDbContext.Schema)
            .Options;

        return new IdentityModuleDbContext(options, session);
    }
}
