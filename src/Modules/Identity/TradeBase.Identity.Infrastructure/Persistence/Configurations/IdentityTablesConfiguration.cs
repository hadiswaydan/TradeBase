using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeBase.Identity.Contracts;
using TradeBase.Identity.Domain.Customers;

namespace TradeBase.Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Adjusts the tables ASP.NET Core Identity maps: shorter names (the schema already says
/// "identity", so <c>AspNet</c> prefixes add nothing) and TradeBase's link from a user to its
/// customer account.
/// </summary>
/// <remarks>
/// Identity's own indexes are kept as they are. The one use cases react to is
/// <c>UserNameIndex</c>, unique on the normalized user name, i.e. the email (ID5).
/// </remarks>
internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("Users");

        // Same schema, so a real foreign key (D8 forbids them only between modules).
        builder.Property(user => user.CustomerId);
        builder.HasOne<CustomerAccount>()
            .WithMany()
            .HasForeignKey(user => user.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(user => user.CustomerId);
    }
}

/// <summary>
/// The three roles are data every environment needs, so the migration inserts them (ID3). Fixed
/// IDs and concurrency stamps: a changing value would make every new migration update them.
/// </summary>
internal sealed class RoleConfiguration : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> builder)
    {
        builder.ToTable("Roles");

        builder.HasData(
            Role("0195d5a4-0000-7000-8000-000000000001", IdentityRoles.Customer),
            Role("0195d5a4-0000-7000-8000-000000000002", IdentityRoles.WarehouseStaff),
            Role("0195d5a4-0000-7000-8000-000000000003", IdentityRoles.Administrator));
    }

    private static IdentityRole<Guid> Role(string id, string name) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
        ConcurrencyStamp = id,
    };
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<IdentityUserRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> builder) => builder.ToTable("UserRoles");
}

internal sealed class UserClaimConfiguration : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> builder) => builder.ToTable("UserClaims");
}

internal sealed class UserLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder) => builder.ToTable("UserLogins");
}

internal sealed class UserTokenConfiguration : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> builder) => builder.ToTable("UserTokens");
}

internal sealed class RoleClaimConfiguration : IEntityTypeConfiguration<IdentityRoleClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRoleClaim<Guid>> builder) => builder.ToTable("RoleClaims");
}
