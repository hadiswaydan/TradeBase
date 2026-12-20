using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Catalog.Application.Abstractions;
using TradeBase.Catalog.Application.Categories;
using TradeBase.Catalog.Application.Products;
using TradeBase.Catalog.Application.Queries;
using TradeBase.Catalog.Contracts;
using TradeBase.Catalog.Infrastructure.Contracts;
using TradeBase.Catalog.Infrastructure.Persistence;
using TradeBase.Catalog.Infrastructure.Queries;

namespace TradeBase.Catalog.Infrastructure;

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
