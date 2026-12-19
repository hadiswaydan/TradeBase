using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Identity.Domain.Customers;
using StockFlow.Identity.Domain.Employees;

namespace StockFlow.Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="CustomerAccount"/> to <c>identity.CustomerAccounts</c>. No row version: no
/// rule depends on what was read before writing. Two administrators suspending at once both
/// mean "suspended".
/// </summary>
internal sealed class CustomerAccountConfiguration : IEntityTypeConfiguration<CustomerAccount>
{
    public void Configure(EntityTypeBuilder<CustomerAccount> builder)
    {
        builder.ToTable("CustomerAccounts", table =>
            table.HasCheckConstraint("CK_CustomerAccounts_Status", "[Status] IN ('Active', 'Suspended')"));

        builder.HasKey(account => account.Id);
        builder.Property(account => account.Id).ValueGeneratedNever();

        // Not unique: two businesses can share a name. Indexed for the admin list's ordering.
        builder.Property(account => account.CompanyName).HasMaxLength(CustomerAccount.CompanyNameMaxLength).IsRequired();
        builder.HasIndex(account => account.CompanyName);

        builder.Property(account => account.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(account => account.RegisteredAt);
        builder.Property(account => account.SuspendedAt);

        builder.Ignore(account => account.IsActive);
        builder.Ignore(account => account.DomainEvents);
    }
}

/// <summary>
/// Maps <see cref="EmployeeProfile"/> to <c>identity.EmployeeProfiles</c>. Its key is the
/// employee's user ID.
/// </summary>
/// <remarks>
/// There is no foreign key to <c>Users</c>: EF Core can't relate a <c>UserId</c> property to
/// Identity's plain <c>Guid</c> key. Both rows are created by the same use case in the same
/// transaction, which is what keeps them together (ID2).
/// </remarks>
internal sealed class EmployeeProfileConfiguration : IEntityTypeConfiguration<EmployeeProfile>
{
    public void Configure(EntityTypeBuilder<EmployeeProfile> builder)
    {
        builder.ToTable("EmployeeProfiles");

        builder.HasKey(profile => profile.Id);
        builder.Property(profile => profile.Id).ValueGeneratedNever();

        builder.Property(profile => profile.FullName).HasMaxLength(EmployeeProfile.FullNameMaxLength).IsRequired();
        builder.Property(profile => profile.IsActive);
        builder.Property(profile => profile.CreatedAt);
        builder.Property(profile => profile.DeactivatedAt);

        builder.Ignore(profile => profile.DomainEvents);
    }
}
