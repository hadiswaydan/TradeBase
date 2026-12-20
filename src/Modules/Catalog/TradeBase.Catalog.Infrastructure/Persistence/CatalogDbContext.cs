using Microsoft.EntityFrameworkCore;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;
using TradeBase.Catalog.Domain.Categories;
using TradeBase.Catalog.Domain.Products;

namespace TradeBase.Catalog.Infrastructure.Persistence;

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
