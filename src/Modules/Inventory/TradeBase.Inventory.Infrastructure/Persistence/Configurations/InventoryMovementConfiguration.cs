using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeBase.Inventory.Domain.Movements;
using TradeBase.Inventory.Domain.Warehouses;

namespace TradeBase.Inventory.Infrastructure.Persistence.Configurations;

/// <summary>The audit trail: rows are only ever inserted. Sum of QuantityChange per balance = OnHand.</summary>
internal sealed class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> builder)
    {
        builder.ToTable("InventoryMovements", table =>
            table.HasCheckConstraint("CK_InventoryMovements_QuantityChange_NotZero", "[QuantityChange] <> 0"));

        builder.HasKey(movement => movement.Id);
        builder.Property(movement => movement.Id).ValueGeneratedNever();

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(movement => movement.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // "History of this product in this warehouse", in time order.
        builder.HasIndex(movement => new { movement.WarehouseId, movement.ProductId, movement.OccurredAt });

        // Get-only properties ({ get; } with no setter) are NOT mapped by EF unless named, as here.
        // EF then writes and reads them through the compiler-generated backing field.
        builder.Property(movement => movement.QuantityChange);

        // Identity's user ID. No foreign key: Identity's tables belong to another module (D8).
        builder.Property(movement => movement.PerformedBy);

        builder.Property(movement => movement.Type).HasConversion<string>().HasMaxLength(20);

        // The reference is a value object: two columns on the movement row, no table or ID of its
        // own. A complex type, like Catalog's Money, NOT an owned type: one transfer's two
        // movements share the same reference object, and EF lets an owned object belong to only
        // one parent (the second movement was saved with no reference). Complex types are values,
        // so sharing is fine. EF builds it through its private constructor (type, id).
        //
        // Known gap: EF Core 10 can't index complex-type columns, so the design's index on
        // (ReferenceType, ReferenceId) is left out until a query needs "all movements of order X".
        builder.ComplexProperty(movement => movement.Reference, reference =>
        {
            reference.Property(value => value.Type)
                .HasColumnName("ReferenceType")
                .HasConversion<string>()
                .HasMaxLength(20);
            reference.Property(value => value.Id).HasColumnName("ReferenceId");
        });
    }
}
