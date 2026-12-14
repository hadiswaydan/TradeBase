using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Orders.Domain.Quotes;

namespace StockFlow.Orders.Infrastructure.Persistence.Configurations;

internal sealed class CheckoutQuoteConfiguration : IEntityTypeConfiguration<CheckoutQuote>
{
    public void Configure(EntityTypeBuilder<CheckoutQuote> builder)
    {
        builder.ToTable("Quotes");

        builder.HasKey(quote => quote.Id);
        builder.Property(quote => quote.Id).ValueGeneratedNever();

        // Get-only properties must be named to be mapped (lesson from Inventory). WarehouseId and
        // OrderId are plain columns: the warehouse lives in Inventory's schema (D8), and an
        // order row is created in the same commit that sets OrderId.
        builder.Property(quote => quote.CustomerId);
        builder.Property(quote => quote.WarehouseId);
        builder.Property(quote => quote.CreatedAt);
        builder.Property(quote => quote.ExpiresAt);
        builder.Property(quote => quote.Status).HasConversion<string>().HasMaxLength(20);

        // Two accepts of one quote racing: the second save fails and retries (AcceptQuoteHandler).
        builder.Property<byte[]>(OrdersDbContext.RowVersion).IsRowVersion();

        // Lines are a plain one-to-many, not "owned" like Inventory's reservation items: a line
        // holds a Money, and EF Core can't put a complex type inside an owned type. The
        // repository loads them with Include. Cascade, because a line can't exist without its
        // quote (nothing is ever deleted anyway).
        builder.HasMany(quote => quote.Lines)
            .WithOne()
            .HasForeignKey(QuoteLineConfiguration.QuoteIdColumn)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(quote => quote.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Calculated in C#.
        builder.Ignore(quote => quote.OfferedLines);
        builder.Ignore(quote => quote.OfferedTotal);
        builder.Ignore(quote => quote.DomainEvents);
    }
}

internal sealed class QuoteLineConfiguration : IEntityTypeConfiguration<QuoteLine>
{
    /// <summary>A shadow property: the table needs it, the domain class doesn't.</summary>
    public const string QuoteIdColumn = "QuoteId";

    public void Configure(EntityTypeBuilder<QuoteLine> builder)
    {
        builder.ToTable("QuoteLines", table =>
        {
            table.HasCheckConstraint("CK_QuoteLines_Requested_Positive", "[Requested] > 0");
            table.HasCheckConstraint("CK_QuoteLines_Offered_InRange", "[Offered] >= 0 AND [Offered] <= [Requested]");
        });

        builder.Property<QuoteId>(QuoteIdColumn);
        builder.HasKey(QuoteIdColumn, nameof(QuoteLine.ProductId));

        builder.Property(line => line.ProductId);

        // Snapshots. Generous lengths: Catalog's own limits may grow, and a snapshot must fit.
        builder.Property(line => line.Sku).HasMaxLength(50).IsRequired();
        builder.Property(line => line.ProductName).HasMaxLength(200).IsRequired();
        builder.ComplexProperty(line => line.UnitPrice, price => price.MapMoney("UnitPrice"));
        builder.Property(line => line.Requested);
        builder.Property(line => line.Offered);
        builder.Ignore(line => line.OfferedTotal);
    }
}
