using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;
using StockFlow.Catalog.Domain.Categories;
using StockFlow.Catalog.Domain.Products;

namespace StockFlow.Catalog.Infrastructure.Persistence;

/// <summary>
/// Catalog's view of the database: only its own two tables, in the <c>catalog</c> schema (F5).
/// </summary>
public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options, DatabaseSession session)
    : ModuleDbContext(options, session)
{
    public const string Schema = "catalog";

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Category> Categories => Set<Category>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        // Picks up every IEntityTypeConfiguration in this assembly: ProductConfiguration, CategoryConfiguration.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);
    }
}
