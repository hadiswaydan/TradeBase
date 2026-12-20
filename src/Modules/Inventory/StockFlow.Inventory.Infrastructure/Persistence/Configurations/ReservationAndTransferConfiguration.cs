using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Inventory.Application;
using StockFlow.Inventory.Domain.Reservations;
using StockFlow.Inventory.Domain.Transfers;
using StockFlow.Inventory.Domain.Warehouses;

namespace StockFlow.Inventory.Infrastructure.Persistence.Configurations;

internal sealed class InventoryReservationConfiguration : IEntityTypeConfiguration<InventoryReservation>
{
    public void Configure(EntityTypeBuilder<InventoryReservation> builder)
    {
        builder.ToTable("Reservations");

        builder.HasKey(reservation => reservation.Id);
        builder.Property(reservation => reservation.Id).ValueGeneratedNever();

        // One reservation per order: a double-clicked "accept" can't reserve twice.
        builder.HasIndex(reservation => reservation.OrderId)
            .IsUnique()
            .HasDatabaseName(InventoryConstraints.ReservationPerOrderIndex);

        // For a later report: "active reservations past their expiry" (the D3 backstop).
        builder.HasIndex(reservation => new { reservation.Status, reservation.ExpiresAt });

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(reservation => reservation.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // Get-only, so it must be named to be mapped (see InventoryMovementConfiguration).
        builder.Property(reservation => reservation.CreatedAt);

        builder.Property(reservation => reservation.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(reservation => reservation.ReleaseReason).HasConversion<string>().HasMaxLength(20);

        // Release and consume racing on the same reservation: only one can win (section 7).
        builder.Property<byte[]>(InventoryDbContext.RowVersion).IsRowVersion();

        // Items are part of the reservation, not an aggregate of their own, so they are "owned":
        // saved and loaded with their parent, in their own table, keyed by (ReservationId, ProductId).
        // EF reads and writes the private _items list behind the read-only Items property.
        builder.OwnsMany(reservation => reservation.Items, items =>
        {
            items.ToTable("ReservationItems", table =>
                table.HasCheckConstraint("CK_ReservationItems_Quantity_Positive", "[Quantity] > 0"));
            items.WithOwner().HasForeignKey("ReservationId");
            items.HasKey("ReservationId", nameof(ReservationItem.ProductId));
        });
        builder.Navigation(reservation => reservation.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(reservation => reservation.DomainEvents);
    }
}

/// <summary>Write-once: transfers never change, so no row version.</summary>
internal sealed class StockTransferConfiguration : IEntityTypeConfiguration<StockTransfer>
{
    public void Configure(EntityTypeBuilder<StockTransfer> builder)
    {
        builder.ToTable("StockTransfers", table =>
            table.HasCheckConstraint(
                "CK_StockTransfers_DifferentWarehouses",
                "[SourceWarehouseId] <> [DestinationWarehouseId]"));

        builder.HasKey(transfer => transfer.Id);
        builder.Property(transfer => transfer.Id).ValueGeneratedNever();

        // Two foreign keys to the same table. SQL Server rejects two cascading paths, and nothing
        // is ever deleted anyway, so both are Restrict.
        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(transfer => transfer.SourceWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(transfer => transfer.DestinationWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // Get-only, so they must be named to be mapped (see InventoryMovementConfiguration).
        // CreatedBy is Identity's user ID, with no foreign key (D8).
        builder.Property(transfer => transfer.CreatedBy);
        builder.Property(transfer => transfer.CreatedAt);

        builder.OwnsMany(transfer => transfer.Items, items =>
        {
            items.ToTable("StockTransferItems", table =>
                table.HasCheckConstraint("CK_StockTransferItems_Quantity_Positive", "[Quantity] > 0"));
            items.WithOwner().HasForeignKey("TransferId");
            items.HasKey("TransferId", nameof(TransferItem.ProductId));
        });
        builder.Navigation(transfer => transfer.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(transfer => transfer.DomainEvents);
    }
}
