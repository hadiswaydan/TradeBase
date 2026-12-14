using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;
using StockFlow.Inventory.Domain.Balances;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.Inventory.Domain.Reservations;
using StockFlow.Inventory.Domain.Transfers;
using StockFlow.Inventory.Domain.Warehouses;

namespace StockFlow.Inventory.Infrastructure.Persistence;

/// <summary>Inventory's view of the database: its own tables, in the <c>inventory</c> schema (F5).</summary>
public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options, DatabaseSession session)
    : ModuleDbContext(options, session)
{
    public const string Schema = "inventory";

    /// <summary>
    /// Name of the concurrency column on balances and reservations. It is a <em>shadow</em>
    /// property: it exists in the EF model and the table, but not in the domain classes, which
    /// stay free of database concerns (D1).
    /// </summary>
    public const string RowVersion = "RowVersion";

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<InventoryBalance> Balances => Set<InventoryBalance>();

    public DbSet<InventoryReservation> Reservations => Set<InventoryReservation>();

    public DbSet<StockTransfer> Transfers => Set<StockTransfer>();

    public DbSet<InventoryMovement> Movements => Set<InventoryMovement>();

    /// <summary>
    /// Conventions: "every property of this type is stored like this", wherever it appears. Saves
    /// writing the same <c>HasConversion</c> on a dozen properties.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.AddSharedIdConversions();
        configurationBuilder.Properties<InventoryBalanceId>().HaveConversion<InventoryBalanceIdConverter>();
        configurationBuilder.Properties<ReservationId>().HaveConversion<ReservationIdConverter>();
        configurationBuilder.Properties<TransferId>().HaveConversion<TransferIdConverter>();
        configurationBuilder.Properties<MovementId>().HaveConversion<MovementIdConverter>();
        configurationBuilder.Properties<Domain.Common.Quantity>().HaveConversion<QuantityConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
    }
}
