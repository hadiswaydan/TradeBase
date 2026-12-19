using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;

namespace StockFlow.Payments.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tools; see <c>OrdersDbContextFactory</c>. Never used at runtime.
/// </summary>
internal sealed class PaymentsDbContextFactory : IDesignTimeDbContextFactory<PaymentsDbContext>
{
    private const string LocalDatabase =
        "Server=(localdb)\\MSSQLLocalDB;Database=StockFlow;Trusted_Connection=True;TrustServerCertificate=True";

    public PaymentsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("STOCKFLOW_CONNECTION") ?? LocalDatabase;
        var session = new DatabaseSession(connectionString);

        var options = new DbContextOptionsBuilder<PaymentsDbContext>()
            .UseModuleConnection(session.Connection, PaymentsDbContext.Schema)
            .Options;

        return new PaymentsDbContext(options, session);
    }
}
