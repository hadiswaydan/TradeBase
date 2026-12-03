using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Application.Categories;
using StockFlow.Catalog.Application.Products;
using StockFlow.Catalog.Application.Queries;
using StockFlow.Catalog.Contracts;
using StockFlow.Catalog.Infrastructure.Contracts;
using StockFlow.Catalog.Infrastructure.Persistence;
using StockFlow.Catalog.Infrastructure.Queries;

namespace StockFlow.Catalog.Infrastructure;

/// <summary>
/// The one place that wires Catalog together. A host calls <see cref="AddCatalogModule"/> and
/// knows nothing else about Catalog's insides. Implementations stay <c>internal</c>: only
/// interfaces and handlers are visible outside this project.
/// </summary>
public static class CatalogModule
{
    public static IServiceCollection AddCatalogModule(this IServiceCollection services)
    {
        services.AddModuleDbContext<CatalogDbContext>(CatalogDbContext.Schema);

        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ICatalogReadStore, CatalogReadStore>();

        // The public contract other modules call.
        services.AddScoped<IProductCatalog, ProductCatalog>();

        services.AddValidatorsFromAssemblyContaining<CreateProductValidator>(ServiceLifetime.Singleton);

        // Use cases, listed explicitly so the module's surface is visible in one place.
        services.AddScoped<CreateProductHandler>();
        services.AddScoped<UpdateProductDetailsHandler>();
        services.AddScoped<ChangeProductPriceHandler>();
        services.AddScoped<MoveProductToCategoryHandler>();
        services.AddScoped<ArchiveProductHandler>();
        services.AddScoped<ActivateProductHandler>();
        services.AddScoped<CreateCategoryHandler>();
        services.AddScoped<UpdateCategoryHandler>();
        services.AddScoped<DeactivateCategoryHandler>();
        services.AddScoped<ActivateCategoryHandler>();
        services.AddScoped<GetProductHandler>();
        services.AddScoped<BrowseProductsHandler>();
        services.AddScoped<ListCategoriesHandler>();

        return services;
    }
}
