using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeBase.Fulfillment.Application;
using TradeBase.Fulfillment.Domain.Shipments;

namespace TradeBase.Fulfillment.Infrastructure.Persistence;

internal sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("Shipments");

        builder.HasKey(shipment => shipment.Id);
        builder.Property(shipment => shipment.Id).ValueGeneratedNever();

        builder.Property(shipment => shipment.OrderId);
        builder.Property(shipment => shipment.CustomerId);
        builder.Property(shipment => shipment.WarehouseId);
        builder.Property(shipment => shipment.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(shipment => shipment.TrackingNumber).HasMaxLength(TrackingNumber.MaxLength);
        builder.Property(shipment => shipment.CreatedAt);
        builder.Property(shipment => shipment.ShippedAt);
        builder.Property(shipment => shipment.DeliveredAt);

        // One shipment per order (spec 1.6). No foreign key to Orders' table: modules don't
        // share keys (D8).
        builder.HasIndex(shipment => shipment.OrderId)
            .IsUnique()
            .HasDatabaseName(FulfillmentConstraints.ShipmentPerOrderIndex);

        // The staff list filters by status, oldest first.
        builder.HasIndex(shipment => new { shipment.Status, shipment.CreatedAt });

        builder.Property<byte[]>(FulfillmentDbContext.RowVersion).IsRowVersion();

        // Items have no identity of their own: they belong to the shipment, like reservation items.
        builder.OwnsMany(shipment => shipment.Items, items =>
        {
            items.ToTable("ShipmentItems", table =>
                table.HasCheckConstraint("CK_ShipmentItems_Quantity_Positive", "[Quantity] > 0"));
            items.WithOwner().HasForeignKey("ShipmentId");
            items.HasKey("ShipmentId", nameof(ShipmentItem.OrderItemId));
        });
        builder.Navigation(shipment => shipment.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(shipment => shipment.DomainEvents);
    }
}
