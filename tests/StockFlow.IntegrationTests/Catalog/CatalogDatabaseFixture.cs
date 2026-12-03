using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Catalog.Infrastructure;
using StockFlow.Catalog.Infrastructure.Persistence;

namespace StockFlow.IntegrationTests.Catalog;

/// <summary>
/// A real, throwaway SQL Server database for one test class. Built with the same registration
/// the API uses, so these tests also prove the module wires up correctly.
/// </summary>
public sealed class CatalogDatabaseFixture : IAsyncLifetime
{
    private ServiceProvider? _services;

    public ServiceProvider Services => _services ?? throw new InvalidOperationException("Fixture not initialized.");

    public async Task InitializeAsync()
    {
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database=StockFlow_Tests_{Guid.NewGuid():N};" +
            "Trusted_Connection=True;TrustServerCertificate=True";

        var services = new ServiceCollection();
        services.AddStockFlowBuildingBlocks(connectionString, "EUR");
        services.AddCatalogModule();

        // ValidateOnBuild: fail now if any registration is missing, not halfway through a test.
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_services is null)
        {
            return;
        }

        await using (var scope = _services.CreateAsyncScope())
        {
            SqlConnection.ClearAllPools();
            await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.EnsureDeletedAsync();
        }

        await _services.DisposeAsync();
    }

    /// <summary>
    /// Runs <paramref name="action"/> in a fresh scope, like one HTTP request. Separate scopes
    /// mean separate DbContexts, so a read in a later scope really comes from the database.
    /// </summary>
    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }
}
