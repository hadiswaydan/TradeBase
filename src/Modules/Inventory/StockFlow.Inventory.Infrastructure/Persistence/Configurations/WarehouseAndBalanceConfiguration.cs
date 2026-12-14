using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Inventory.Application;
using StockFlow.Inventory.Domain.Balances;
using StockFlow.Inventory.Domain.Warehouses;

namespace StockFlow.Inventory.Infrastructure.Persistence.Configurations;

internal sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ToTable("Warehouses", table =>
            table.HasCheckConstraint("CK_Warehouses_Priority_Positive", "[Priority] >= 1"));

        // The ID conversion comes from the context's conventions. ValueGeneratedNever: the domain
        // creates IDs (F2), the database must not.
        builder.HasKey(warehouse => warehouse.Id);
        builder.Property(warehouse => warehouse.Id).ValueGeneratedNever();

        builder.Property(warehouse => warehouse.Code)
            .HasConversion(code => code.Value, value => new WarehouseCode(value))
            .HasMaxLength(WarehouseCode.MaxLength)
            .IsRequired();
        builder.HasIndex(warehouse => warehouse.Code)
            .IsUnique()
            .HasDatabaseName(InventoryConstraints.WarehouseCodeIndex);

        builder.Property(warehouse => warehouse.Name).HasMaxLength(Warehouse.NameMaxLength).IsRequired();

        // Unique so warehouse selection's last tie-breaker always gives one answer.
        builder.HasIndex(warehouse => warehouse.Priority)
            .IsUnique()
            .HasDatabaseName(InventoryConstraints.WarehousePriorityIndex);

        builder.Ignore(warehouse => warehouse.DomainEvents);
    }
}

/// <summary>
/// The table that takes the most concurrent writes in the system: every checkout, cancellation
/// and shipment changes balance rows. Two protections, as D1 decided:
/// a row version (lost updates become a retry) and CHECK constraints (a last safety net).
/// </summary>
internal sealed class InventoryBalanceConfiguration : IEntityTypeConfiguration<InventoryBalance>
{
    public void Configure(EntityTypeBuilder<InventoryBalance> builder)
    {
        // The domain already guarantees these, so they should never fire. If one does, something
        // wrote to the table without going through InventoryBalance.
        builder.ToTable("InventoryBalances", table =>
        {
            table.HasCheckConstraint("CK_InventoryBalances_OnHand_NotNegative", "[OnHand] >= 0");
            table.HasCheckConstraint("CK_InventoryBalances_Reserved_NotNegative", "[Reserved] >= 0");
            table.HasCheckConstraint("CK_InventoryBalances_Reserved_NotAboveOnHand", "[Reserved] <= [OnHand]");
        });

        builder.HasKey(balance => balance.Id);
        builder.Property(balance => balance.Id).ValueGeneratedNever();

        builder.HasIndex(balance => new { balance.WarehouseId, balance.ProductId })
            .IsUnique()
            .HasDatabaseName(InventoryConstraints.BalancePerWarehouseAndProductIndex);

        // Same schema, so a real foreign key (D8). ProductId has none: products live in Catalog.
        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(balance => balance.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // rowversion: SQL Server changes it on every update. EF adds "WHERE RowVersion = <what I
        // read>" to each UPDATE; zero rows updated means someone else got there first, and EF
        // throws DbUpdateConcurrencyException, which the unit of work turns into a retry.
        builder.Property<byte[]>(InventoryDbContext.RowVersion).IsRowVersion();

        builder.Ignore(balance => balance.Available);
        builder.Ignore(balance => balance.DomainEvents);
    }
}
