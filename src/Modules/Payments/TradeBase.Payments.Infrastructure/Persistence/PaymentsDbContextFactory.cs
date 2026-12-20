using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;

namespace TradeBase.Payments.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools; see <c>OrdersDbContextFactory</c>. Never used at runtime.
/// </summary>
internal sealed class PaymentsDbContextFactory : IDesignTimeDbContextFactory<PaymentsDbContext>
{
    public PaymentsDbContext CreateDbContext(string[] args)
    {
        var connectionString = SharedSettings.ConnectionString();
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseModuleConnection(session.Connection, PaymentsDbContext.Schema)
            .Options;

        return new PaymentsDbContext(options, session);
    }
}
