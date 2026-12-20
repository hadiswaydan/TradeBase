using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;
using TradeBase.Identity.Application.Abstractions;
using TradeBase.Identity.Application.Customers;
using TradeBase.Identity.Application.Employees;
using TradeBase.Identity.Application.Passwords;
using TradeBase.Identity.Application.Queries;
using TradeBase.Identity.Application.SignIn;
using TradeBase.Identity.Contracts;
using TradeBase.Identity.Infrastructure.Contracts;
using TradeBase.Identity.Infrastructure.Persistence;
using TradeBase.Identity.Infrastructure.Queries;
using TradeBase.Identity.Infrastructure.Tokens;
using TradeBase.Identity.Infrastructure.Users;

namespace TradeBase.Identity.Infrastructure;

/// <summary>
/// The one place that wires Identity together, including ASP.NET Core Identity itself. The
/// host adds authentication (checking tokens on requests) separately: that is HTTP plumbing,
/// and the Worker doesn't need it.
/// </summary>
public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, JwtSettings jwt)
    {
        ArgumentNullException.ThrowIfNull(jwt);
        jwt.EnsureValid();

        services.AddIdentityDirectory();

        // The core of ASP.NET Core Identity: UserManager, password hasher, validators. Not
        // AddIdentity(), which also adds cookie sign-in for server-rendered sites.
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            // The user name is the email, validated by the commands (ID5).
            options.User.RequireUniqueEmail = true;
            options.User.AllowedUserNameCharacters = string.Empty;

            // ID7: length over composition rules, as NIST SP 800-63B recommends.
            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredUniqueChars = 1;

            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        });

        // Identity's EF store, made to stage instead of save (ID5). Registered by hand instead of
        // AddEntityFrameworkStores(), which would register the auto-saving one.
        services.AddScoped<IUserStore<ApplicationUser>, StagingUserStore>();

        services.AddSingleton(jwt);
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<ICustomerAccountRepository, CustomerAccountRepository>();
        services.AddScoped<IEmployeeProfileRepository, EmployeeProfileRepository>();
        services.AddScoped<IIdentityReadStore, IdentityReadStore>();

        services.AddValidatorsFromAssemblyContaining<RegisterCustomerValidator>(ServiceLifetime.Singleton);

        services.AddScoped<RegisterCustomerHandler>();
        services.AddScoped<SignInHandler>();
        services.AddScoped<ChangePasswordHandler>();
        services.AddScoped<RenameCustomerAccountHandler>();
        services.AddScoped<SuspendCustomerAccountHandler>();
        services.AddScoped<ReactivateCustomerAccountHandler>();
        services.AddScoped<CreateEmployeeHandler>();
        services.AddScoped<DeactivateEmployeeHandler>();
        services.AddScoped<ReactivateEmployeeHandler>();
        services.AddScoped<GetUserProfileHandler>();
        services.AddScoped<ListCustomerAccountsHandler>();
        services.AddScoped<ListEmployeesHandler>();

        return services;
    }

    /// <summary>
    /// Only what other modules ask Identity (<see cref="ICustomerDirectory"/>), and the database
    /// it reads. For a host that signs nobody in, like the Worker: it needs no signing key.
    /// <see cref="AddIdentityModule"/> includes it.
    /// </summary>
    public static IServiceCollection AddIdentityDirectory(this IServiceCollection services)
    {
        // Not AddModuleDbContext: that requires a ModuleDbContext (see IdentityModuleDbContext).
        services.AddDbContext<IdentityModuleDbContext>((provider, options) => options.UseModuleConnection(
            provider.GetRequiredService<DatabaseSession>().Connection, IdentityModuleDbContext.Schema));

        services.AddScoped<ICustomerDirectory, CustomerDirectory>();
        return services;
    }
}
