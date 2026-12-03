using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Catalog.Application;
using StockFlow.Catalog.Domain.Categories;

namespace StockFlow.Catalog.Infrastructure.Persistence.Configurations;

/// <summary>Maps a <see cref="Category"/> to <c>catalog.Categories</c>. Same patterns as <see cref="ProductConfiguration"/>.</summary>
internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");

        builder.HasKey(category => category.Id);
        builder.Property(category => category.Id)
            .HasConversion(id => id.Value, value => new CategoryId(value))
            .ValueGeneratedNever();

        // SQL Server's default collation compares text case-insensitively, so "Tools" and
        // "tools" collide here, matching the repository's own check.
        builder.Property(category => category.Name).HasMaxLength(Category.NameMaxLength).IsRequired();
        builder.HasIndex(category => category.Name)
            .IsUnique()
            .HasDatabaseName(CatalogConstraints.CategoryNameIndex);

        builder.Property(category => category.Description).HasMaxLength(Category.DescriptionMaxLength).IsRequired();
        builder.Property(category => category.IsActive);

        builder.Ignore(category => category.DomainEvents);
    }
}
