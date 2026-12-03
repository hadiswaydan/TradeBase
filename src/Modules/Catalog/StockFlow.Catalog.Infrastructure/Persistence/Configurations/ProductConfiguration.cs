using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Catalog.Application;
using StockFlow.Catalog.Domain.Categories;
using StockFlow.Catalog.Domain.Products;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Catalog.Infrastructure.Persistence.Configurations;

/// <summary>
/// How a <see cref="Product"/> maps to the <c>catalog.Products</c> table. All database detail
/// lives here, so the domain class stays free of attributes and EF types.
/// </summary>
internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        // The CHECK is a safety net, like D1's: the domain already refuses a zero price, so it
        // should never fire. If it does, something wrote to the table without going through Product.
        builder.ToTable("Products", table =>
            table.HasCheckConstraint("CK_Products_PriceAmount_Positive", "[PriceAmount] > 0"));

        // Strongly typed IDs are stored as plain GUIDs; the converter translates both ways.
        // ValueGeneratedNever: the domain creates IDs (F2), the database must not.
        builder.HasKey(product => product.Id);
        builder.Property(product => product.Id)
            .HasConversion(id => id.Value, value => new ProductId(value))
            .ValueGeneratedNever();

        builder.Property(product => product.Sku)
            .HasConversion(sku => sku.Value, value => new Sku(value))
            .HasMaxLength(Sku.MaxLength)
            .IsRequired();
        builder.HasIndex(product => product.Sku)
            .IsUnique()
            .HasDatabaseName(CatalogConstraints.ProductSkuIndex);

        builder.Property(product => product.Name).HasMaxLength(Product.NameMaxLength).IsRequired();
        builder.Property(product => product.Description).HasMaxLength(Product.DescriptionMaxLength).IsRequired();

        // Money is a complex type: no table or ID of its own, just two columns on Products.
        builder.ComplexProperty(product => product.Price, price =>
        {
            price.Property(money => money.Amount)
                .HasColumnName("PriceAmount")
                .HasPrecision(18, Money.DecimalPlaces);
            price.Property(money => money.Currency)
                .HasColumnName("PriceCurrency")
                .HasConversion(currency => currency.Code, code => new Currency(code))
                .HasMaxLength(Currency.Length)
                .IsFixedLength();
        });

        builder.Property(product => product.CategoryId)
            .HasConversion(id => id.Value, value => new CategoryId(value))
            .IsRequired();

        // A real foreign key: both tables are in Catalog's own schema (D8 allows that).
        // Restrict: a category with products can't be deleted. Categories are deactivated, not deleted.
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(product => product.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // Stored as text ("Active"), so the table is readable without the enum's source code.
        builder.Property(product => product.Status)
            .HasConversion<string>()
            .HasMaxLength(20);

        // Calculated in C#, nothing to store.
        builder.Ignore(product => product.IsOrderable);
        builder.Ignore(product => product.DomainEvents);
    }
}
