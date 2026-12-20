using Microsoft.EntityFrameworkCore;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;
using TradeBase.Orders.Domain.Orders;
using TradeBase.Orders.Domain.Quotes;

namespace TradeBase.Orders.Infrastructure.Persistence;

/// <summary>Orders' view of the database: its own tables, in the <c>orders</c> schema (F5).</summary>
public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options, DatabaseSession session)
    : ModuleDbContext(options, session)
{
    public const string Schema = "orders";

    /// <summary>
    /// Concurrency column on quotes and orders, as a shadow property (see InventoryDbContext).
    /// On orders it decides the payment-versus-expiration race (D3); on quotes, two "accept"
    /// clicks racing.
    /// </summary>
    public const string RowVersion = "RowVersion";

    public DbSet<CheckoutQuote> Quotes => Set<CheckoutQuote>();

    public DbSet<Order> Orders => Set<Order>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.AddSharedIdConversions();
        configurationBuilder.Properties<QuoteId>().HaveConversion<QuoteIdConverter>();
        configurationBuilder.Properties<OrderItemId>().HaveConversion<OrderItemIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrdersDbContext).Assembly);
    }
}
