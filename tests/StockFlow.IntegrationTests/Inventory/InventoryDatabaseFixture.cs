using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Catalog.Application.Categories;
using StockFlow.Catalog.Application.Products;
using StockFlow.Catalog.Infrastructure;
using StockFlow.Catalog.Infrastructure.Persistence;
using StockFlow.Inventory.Infrastructure;
using StockFlow.Inventory.Infrastructure.Persistence;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.IntegrationTests.Inventory;

/// <summary>
/// A throwaway database with both Catalog and Inventory, because receiving stock asks Catalog
/// whether the product exists (I3). Two modules, two schemas, one connection (F5).
/// </summary>
public sealed class InventoryDatabaseFixture : IAsyncLifetime
{
    private ServiceProvider? _services;

    public ServiceProvider Services => _services ?? throw new InvalidOperationException("Fixture not initialized.");

    public UseCaseRunner Runner => Services.GetRequiredService<UseCaseRunner>();

    public async Task InitializeAsync()
    {
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database=StockFlow_Tests_{Guid.NewGuid():N};" +
            "Trusted_Connection=True;TrustServerCertificate=True";

        var services = new ServiceCollection();
        services.AddStockFlowBuildingBlocks(connectionString, "EUR");
        services.AddCatalogModule();
        services.AddInventoryModule();
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.MigrateAsync();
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
            await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.EnsureDeletedAsync();
        }

        await _services.DisposeAsync();
    }

    /// <summary>Runs <paramref name="action"/> in a fresh scope, like one HTTP request.</summary>
    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    /// <summary>A real Catalog product, created through Catalog's own use cases.</summary>
    public async Task<ProductId> CreateProductAsync(string sku)
    {
        var categoryId = await InScopeAsync(services => services.GetRequiredService<CreateCategoryHandler>()
            .HandleAsync(new CreateCategoryCommand("Category " + sku, "For " + sku), CancellationToken.None));
        var productId = await InScopeAsync(services => services.GetRequiredService<CreateProductHandler>()
            .HandleAsync(new CreateProductCommand(sku, "Product " + sku, "Test product", 10m, categoryId.Value), CancellationToken.None));
        return new ProductId(productId.Value);
    }
}
