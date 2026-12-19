using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;
using StockFlow.Identity.Domain.Customers;
using StockFlow.Identity.Domain.Employees;
using StockFlow.Identity.Domain.Users;

namespace StockFlow.Identity.Infrastructure.Persistence;

/// <summary>
/// Identity's view of the database, in the <c>identity</c> schema: ASP.NET Core Identity's
/// tables (users, roles, and the claim/login/token tables it manages) plus StockFlow's
/// customer accounts and employee profiles.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why it doesn't derive from <see cref="ModuleDbContext"/>.</b> It must derive from
/// <see cref="IdentityDbContext{TUser, TRole, TKey}"/>, which maps Identity's tables, and C#
/// allows one base class. So it does by hand the one thing <see cref="ModuleDbContext"/> does:
/// enlist with the scope's <see cref="DatabaseSession"/>. Same connection, same transaction (F5).
/// </para>
/// <para>
/// The claim, login and token tables are unused today. They come with Identity, and external
/// sign-in or email confirmation would use them later.
/// </para>
/// </remarks>
public sealed class IdentityModuleDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public const string Schema = "identity";

    public IdentityModuleDbContext(DbContextOptions<IdentityModuleDbContext> options, DatabaseSession session)
        : base(options)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Enlist(this);
    }

    public DbSet<CustomerAccount> CustomerAccounts => Set<CustomerAccount>();

    public DbSet<EmployeeProfile> EmployeeProfiles => Set<EmployeeProfile>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.AddSharedIdConversions();
        configurationBuilder.Properties<UserId>().HaveConversion<UserIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's own mapping first; the configurations below then rename and extend it.
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(typeof(IdentityModuleDbContext).Assembly);
    }
}
