using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Domain.Categories;
using StockFlow.Catalog.Domain.Products;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Catalog.UnitTests.Application;

/// <summary>
/// In-memory stand-ins for the repositories and unit of work. Handlers depend only on the
/// interfaces, so they can be tested without a database. That is the payoff of defining the
/// interfaces in Application and implementing them in Infrastructure.
/// </summary>
internal sealed class FakeProductRepository : IProductRepository
{
    public List<Product> Products { get; } = [];

    public Task<Product?> GetByIdAsync(ProductId productId, CancellationToken cancellationToken) =>
        Task.FromResult(Products.FirstOrDefault(product => product.Id == productId));

    public Task<bool> SkuExistsAsync(Sku sku, CancellationToken cancellationToken) =>
        Task.FromResult(Products.Any(product => product.Sku == sku));

    public void Add(Product product) => Products.Add(product);
}

internal sealed class FakeCategoryRepository : ICategoryRepository
{
    public List<Category> Categories { get; } = [];

    public Task<Category?> GetByIdAsync(CategoryId categoryId, CancellationToken cancellationToken) =>
        Task.FromResult(Categories.FirstOrDefault(category => category.Id == categoryId));

    public Task<bool> NameExistsAsync(string name, CategoryId? excluding, CancellationToken cancellationToken) =>
        Task.FromResult(Categories.Any(category =>
            string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase) && category.Id != excluding));

    public void Add(Category category) => Categories.Add(category);
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Commits { get; private set; }

    /// <summary>Set to simulate the database rejecting a duplicate that slipped past the handler's check.</summary>
    public Exception? FailWith { get; set; }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        Commits++;
        return Task.CompletedTask;
    }
}
