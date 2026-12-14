using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Orders.Application;
using StockFlow.Orders.Domain.Common;
using StockFlow.Orders.Domain.Orders;
using StockFlow.Orders.Domain.Quotes;

namespace StockFlow.Orders.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        // Safety net, like Inventory's CHECKs: Order.Place never builds an empty or free order.
        builder.ToTable("Orders", table =>
            table.HasCheckConstraint("CK_Orders_TotalAmount_Positive", "[TotalAmount] > 0"));

        builder.HasKey(order => order.Id);
        builder.Property(order => order.Id).ValueGeneratedNever();

        builder.Property(order => order.CustomerId);
        builder.Property(order => order.WarehouseId);
        builder.Property(order => order.QuoteId);
        builder.Property(order => order.CreatedAt);
        builder.Property(order => order.PaymentDeadline);
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(20);
        builder.ComplexProperty(order => order.Total, total => total.MapMoney("Total"));

        // One order per quote. If two accepts race past the status check, this stops the second.
        builder.HasIndex(order => order.QuoteId)
            .IsUnique()
            .HasDatabaseName(OrdersConstraints.OrderPerQuoteIndex);

        // A real foreign key: both tables are in Orders' schema (D8 allows that).
        builder.HasOne<CheckoutQuote>()
            .WithMany()
            .HasForeignKey(order => order.QuoteId)
            .OnDelete(DeleteBehavior.Restrict);

        // The Worker's query: "pending orders past their deadline" (D3).
        builder.HasIndex(order => new { order.Status, order.PaymentDeadline });

        // "My orders", newest first.
        builder.HasIndex(order => new { order.CustomerId, order.CreatedAt });

        // Payment and expiration racing on one order: only one can win (D3).
        builder.Property<byte[]>(OrdersDbContext.RowVersion).IsRowVersion();

        // Items hold Money, so they are a plain one-to-many, like quote lines.
        builder.HasMany(order => order.Items)
            .WithOne()
            .HasForeignKey(OrderItemConfiguration.OrderIdColumn)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(order => order.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // History entries hold only simple values, so they can be "owned": saved and loaded with
        // the order automatically. They have no identity in the domain, so the table gets a
        // database-generated key only EF knows about.
        builder.OwnsMany(order => order.History, history =>
        {
            history.ToTable("OrderStatusHistory");
            history.WithOwner().HasForeignKey("OrderId");
            history.Property<int>("Id").UseIdentityColumn();
            history.HasKey("Id");

            history.Property(change => change.From).HasConversion<string>().HasMaxLength(20);
            history.Property(change => change.To).HasConversion<string>().HasMaxLength(20);
            history.Property(change => change.ChangedAt);
            history.Property(change => change.ChangedBy).HasMaxLength(OrderActors.MaxLength).IsRequired();
        });
        builder.Navigation(order => order.History)
            .HasField("_history")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(order => order.DomainEvents);
    }
}

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public const string OrderIdColumn = "OrderId";

    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems", table =>
        {
            table.HasCheckConstraint("CK_OrderItems_Quantity_Positive", "[Quantity] > 0");
            table.HasCheckConstraint("CK_OrderItems_UnitPriceAmount_Positive", "[UnitPriceAmount] > 0");
        });

        // Order items have their own ID (Fulfillment will point to it), so that is the key.
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).ValueGeneratedNever();

        builder.HasIndex(OrderIdColumn, nameof(OrderItem.ProductId)).IsUnique();

        builder.Property(item => item.ProductId);
        builder.Property(item => item.Sku).HasMaxLength(50).IsRequired();
        builder.Property(item => item.ProductName).HasMaxLength(200).IsRequired();
        builder.ComplexProperty(item => item.UnitPrice, price => price.MapMoney("UnitPrice"));
        builder.Property(item => item.Quantity);
        builder.Ignore(item => item.LineTotal);
    }
}
