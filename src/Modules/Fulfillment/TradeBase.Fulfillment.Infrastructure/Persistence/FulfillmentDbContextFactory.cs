using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;

namespace TradeBase.Fulfillment.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools; see <c>OrdersDbContextFactory</c>. Never used at runtime.
/// </summary>
internal sealed class FulfillmentDbContextFactory : IDesignTimeDbContextFactory<FulfillmentDbContext>
{
    public FulfillmentDbContext CreateDbContext(string[] args)
    {
        var connectionString = SharedSettings.ConnectionString();
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<FulfillmentDbContext>()
            .UseModuleConnection(session.Connection, FulfillmentDbContext.Schema)
            .Options;

        return new FulfillmentDbContext(options, session);
    }
}
