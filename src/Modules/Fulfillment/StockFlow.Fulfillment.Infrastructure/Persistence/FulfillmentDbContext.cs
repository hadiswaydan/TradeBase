using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;
using StockFlow.Fulfillment.Domain.Shipments;

namespace StockFlow.Fulfillment.Infrastructure.Persistence;

/// <summary>Fulfillment's view of the database: its own tables, in the <c>fulfillment</c> schema (F5).</summary>
public sealed class FulfillmentDbContext(DbContextOptions<FulfillmentDbContext> options, DatabaseSession session)
    : ModuleDbContext(options, session)
{
    public const string Schema = "fulfillment";

    /// <summary>
    /// Concurrency column on shipments, as a shadow property (see InventoryDbContext). Two clerks
    /// shipping the same parcel at once: only one save wins, so stock is consumed once.
    /// </summary>
    public const string RowVersion = "RowVersion";

    public DbSet<Shipment> Shipments => Set<Shipment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.AddSharedIdConversions();
        configurationBuilder.Properties<ShipmentId>().HaveConversion<ShipmentIdConverter>();
        configurationBuilder.Properties<TrackingNumber>().HaveConversion<TrackingNumberConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FulfillmentDbContext).Assembly);
    }
}

// Fulfillment's own types, stored as plain columns.

internal sealed class ShipmentIdConverter()
    : ValueConverter<ShipmentId, Guid>(id => id.Value, value => new ShipmentId(value));

internal sealed class TrackingNumberConverter()
    : ValueConverter<TrackingNumber, string>(number => number.Value, value => new TrackingNumber(value));
