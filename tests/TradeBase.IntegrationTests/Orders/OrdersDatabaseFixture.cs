using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Catalog.Application.Categories;
using TradeBase.Catalog.Application.Products;
using TradeBase.Catalog.Infrastructure;
using TradeBase.Catalog.Infrastructure.Persistence;
using TradeBase.Inventory.Application.Stock;
using TradeBase.Inventory.Application.Warehouses;
using TradeBase.Inventory.Infrastructure;
using TradeBase.Inventory.Infrastructure.Persistence;
using TradeBase.Orders.Infrastructure;
using TradeBase.Orders.Infrastructure.Persistence;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.IntegrationTests.Orders;

/// <summary>
/// A throwaway database with Catalog, Inventory and Orders: checkout needs all three. Three
/// modules, three schemas, one connection and one transaction per scope (F5). Plus the outbox,
/// which placing an order writes to (OB2).
/// </summary>
public sealed class OrdersDatabaseFixture : IAsyncLifetime
{
    private static int _nextPriority;
    private ServiceProvider? _services;

    public ServiceProvider Services => _services ?? throw new InvalidOperationException("Fixture not initialized.");

    public UseCaseRunner Runner => Services.GetRequiredService<UseCaseRunner>();

    /// <summary>The real clock, plus an offset tests can set to jump past a deadline.</summary>
    public ShiftableClock Clock { get; } = new();

    public async Task InitializeAsync()
    {
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database=TradeBase_Tests_{Guid.NewGuid():N};" +
            "Trusted_Connection=True;TrustServerCertificate=True";

        var services = new ServiceCollection();
        services.AddTradeBaseBuildingBlocks(connectionString, "EUR");
        services.AddSingleton<TimeProvider>(Clock);
        services.AddCatalogModule();
        services.AddInventoryModule();
        services.AddOrdersModule();
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.MigrateAsync();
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
            await scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.EnsureDeletedAsync();
        }

        await _services.DisposeAsync();
    }

    /// <summary>Runs <paramref name="action"/> in a fresh scope, like one HTTP request.</summary>
    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public async Task<ProductId> CreateProductAsync(decimal price)
    {
        var sku = "P" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var categoryId = await InScopeAsync(services => services.GetRequiredService<CreateCategoryHandler>()
            .HandleAsync(new CreateCategoryCommand("Category " + sku, "For " + sku), CancellationToken.None));
        var productId = await InScopeAsync(services => services.GetRequiredService<CreateProductHandler>()
            .HandleAsync(new CreateProductCommand(sku, "Product " + sku, "Test product", price, categoryId.Value), CancellationToken.None));
        return new ProductId(productId.Value);
    }

    public async Task<WarehouseId> RegisterWarehouseAsync()
    {
        var priority = Interlocked.Increment(ref _nextPriority);
        var result = await InScopeAsync(services => services.GetRequiredService<RegisterWarehouseHandler>()
            .HandleAsync(new RegisterWarehouseCommand($"ORD-{priority:D3}", "Warehouse " + priority, priority), CancellationToken.None));
        return new WarehouseId(result.Value);
    }

    public Task ReceiveAsync(WarehouseId warehouse, ProductId product, int quantity) =>
        InScopeAsync(services => services.GetRequiredService<ReceiveStockHandler>()
            .HandleAsync(new ReceiveStockCommand(warehouse.Value, [new(product.Value, quantity)], Guid.CreateVersion7()), CancellationToken.None));
}

/// <summary>The system clock, shifted by <see cref="Offset"/>. Tests reset it when done.</summary>
public sealed class ShiftableClock : TimeProvider
{
    public TimeSpan Offset { get; set; }

    public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + Offset;
}
