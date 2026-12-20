using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.Catalog.Application;
using TradeBase.Catalog.Application.Abstractions;
using TradeBase.Catalog.Application.Categories;
using TradeBase.Catalog.Application.Products;
using TradeBase.Catalog.Application.Queries;
using TradeBase.Catalog.Contracts;
using TradeBase.Catalog.Domain.Categories;
using TradeBase.Catalog.Domain.Products;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.IntegrationTests.Catalog;

/// <summary>
/// End-to-end through real SQL Server: handlers → repositories → EF Core mappings →
/// migration-created tables → unit of work. Each test uses its own SKUs and names, so tests
/// sharing the database don't interfere.
/// </summary>
public class CatalogPersistenceTests(CatalogDatabaseFixture database) : IClassFixture<CatalogDatabaseFixture>
{
    private static readonly Currency Eur = new("EUR");

    [Fact]
    public async Task CreatedProduct_RoundTripsThroughTheDatabase()
    {
        var categoryId = await CreateCategoryAsync("Round trip");
        var productId = await CreateProductAsync("rt-001", categoryId, 49.99m);

        var product = await database.InScopeAsync(services =>
            services.GetRequiredService<GetProductHandler>().HandleAsync(productId, CancellationToken.None));

        Assert.True(product.IsSuccess);
        Assert.Equal("RT-001", product.Value.Sku);
        Assert.Equal(49.99m, product.Value.Price);
        Assert.Equal("EUR", product.Value.Currency);
        Assert.Equal(categoryId, product.Value.CategoryId);
        Assert.Equal("Active", product.Value.Status);
    }

    [Fact]
    public async Task ChangedPrice_IsSaved()
    {
        var categoryId = await CreateCategoryAsync("Price change");
        var productId = await CreateProductAsync("PC-001", categoryId, 50m);

        await database.InScopeAsync(services => services.GetRequiredService<ChangeProductPriceHandler>()
            .HandleAsync(new ChangeProductPriceCommand(productId, 45.50m), CancellationToken.None));

        var product = await database.InScopeAsync(services =>
            services.GetRequiredService<GetProductHandler>().HandleAsync(productId, CancellationToken.None));
        Assert.Equal(45.50m, product.Value.Price);
    }

    [Fact]
    public async Task DuplicateSku_ThatSkipsTheCheck_IsStoppedByTheUniqueIndex()
    {
        // Simulates the race from D6: both requests passed the "SKU exists?" check before
        // either committed. Here we skip the check entirely and go straight to the repository.
        var categoryId = new CategoryId(await CreateCategoryAsync("Race"));

        await AddProductDirectlyAsync("RACE-001", categoryId);
        var exception = await Assert.ThrowsAsync<UniqueConstraintViolationException>(() =>
            AddProductDirectlyAsync("race-001", categoryId));

        Assert.Equal(CatalogConstraints.ProductSkuIndex, exception.ConstraintName);
    }

    [Fact]
    public async Task CategoryNames_AreUniqueRegardlessOfCase_InTheDatabaseToo()
    {
        await AddCategoryDirectlyAsync("Case test");

        var exception = await Assert.ThrowsAsync<UniqueConstraintViolationException>(() =>
            AddCategoryDirectlyAsync("CASE TEST"));

        Assert.Equal(CatalogConstraints.CategoryNameIndex, exception.ConstraintName);
    }

    [Fact]
    public async Task FailedCommit_SavesNothing()
    {
        // One commit, two changes: a new category and a product with a duplicate SKU.
        // The product fails, so the category must not be saved either.
        var categoryId = new CategoryId(await CreateCategoryAsync("Atomic"));
        await AddProductDirectlyAsync("ATOM-001", categoryId);

        var newCategory = Category.Create("Atomic second", "Must not be saved");
        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() => database.InScopeAsync(async services =>
        {
            services.GetRequiredService<ICategoryRepository>().Add(newCategory);
            services.GetRequiredService<IProductRepository>().Add(
                Product.Create(new Sku("ATOM-001"), "Duplicate", "Duplicate", new Money(1m, Eur), categoryId));
            await services.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
            return true;
        }));

        var saved = await database.InScopeAsync(services =>
            services.GetRequiredService<ICategoryRepository>().GetByIdAsync(newCategory.Id, CancellationToken.None));
        Assert.Null(saved);
    }

    [Fact]
    public async Task Browse_ShowsOnlyActiveProducts()
    {
        var categoryId = await CreateCategoryAsync("Browse");
        await CreateProductAsync("BR-ACTIVE", categoryId, 10m);
        var archivedId = await CreateProductAsync("BR-ARCHIVED", categoryId, 10m);
        await database.InScopeAsync(services => services.GetRequiredService<ArchiveProductHandler>()
            .HandleAsync(new ArchiveProductCommand(archivedId), CancellationToken.None));

        var page = await database.InScopeAsync(services => services.GetRequiredService<BrowseProductsHandler>()
            .HandleAsync(new BrowseProductsQuery(categoryId), CancellationToken.None));

        var item = Assert.Single(page.Value.Items);
        Assert.Equal("BR-ACTIVE", item.Sku);
        Assert.Equal(1, page.Value.TotalCount);
    }

    [Fact]
    public async Task Contract_ReportsArchivedProducts_AsExistingButNotOrderable()
    {
        var categoryId = await CreateCategoryAsync("Contract");
        var activeId = await CreateProductAsync("CT-ACTIVE", categoryId, 20m);
        var archivedId = await CreateProductAsync("CT-ARCHIVED", categoryId, 30m);
        await database.InScopeAsync(services => services.GetRequiredService<ArchiveProductHandler>()
            .HandleAsync(new ArchiveProductCommand(archivedId), CancellationToken.None));
        var unknownId = ProductId.New();

        var (exists, products) = await database.InScopeAsync(async services =>
        {
            var catalog = services.GetRequiredService<IProductCatalog>();
            var archivedExists = await catalog.ProductExistsAsync(new ProductId(archivedId), CancellationToken.None);
            var found = await catalog.GetProductsAsync(
                [new ProductId(activeId), new ProductId(archivedId), unknownId],
                CancellationToken.None);
            return (archivedExists, found);
        });

        Assert.True(exists);
        Assert.Equal(2, products.Count);
        Assert.True(products.Single(p => p.ProductId.Value == activeId).IsOrderable);
        Assert.False(products.Single(p => p.ProductId.Value == archivedId).IsOrderable);
        Assert.Equal(new Money(20m, Eur), products.Single(p => p.ProductId.Value == activeId).Price);
    }

    private Task<Guid> CreateCategoryAsync(string name) =>
        database.InScopeAsync(async services =>
        {
            var result = await services.GetRequiredService<CreateCategoryHandler>()
                .HandleAsync(new CreateCategoryCommand(name, "Test category"), CancellationToken.None);
            return result.Value;
        });

    private Task<Guid> CreateProductAsync(string sku, Guid categoryId, decimal price) =>
        database.InScopeAsync(async services =>
        {
            var result = await services.GetRequiredService<CreateProductHandler>()
                .HandleAsync(new CreateProductCommand(sku, "Test product", "Test description", price, categoryId), CancellationToken.None);
            return result.Value;
        });

    private Task<bool> AddProductDirectlyAsync(string sku, CategoryId categoryId) =>
        database.InScopeAsync(async services =>
        {
            services.GetRequiredService<IProductRepository>().Add(
                Product.Create(new Sku(sku), "Direct", "Added without the handler", new Money(1m, Eur), categoryId));
            await services.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
            return true;
        });

    private Task<bool> AddCategoryDirectlyAsync(string name) =>
        database.InScopeAsync(async services =>
        {
            services.GetRequiredService<ICategoryRepository>().Add(Category.Create(name, "Added without the handler"));
            await services.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
            return true;
        });
}
