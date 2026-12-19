using Microsoft.AspNetCore.Authentication.JwtBearer;
using StockFlow.Identity.Contracts;
using StockFlow.Identity.Infrastructure.Tokens;

namespace StockFlow.Api.Authentication;

/// <summary>
/// The names endpoints use in <c>[Authorize(Policy = ...)]</c>. A policy says who may call an
/// endpoint; the use case still checks ownership (O8).
/// </summary>
public static class AuthorizationPolicies
{
    /// <summary>A customer user. Requires the customer ID claim, since customer endpoints act on it.</summary>
    public const string Customer = "Customer";

    /// <summary>Warehouse work. Administrators may do it too.</summary>
    public const string WarehouseStaff = "WarehouseStaff";

    public const string Administrator = "Administrator";
}

public static class AuthenticationSetup
{
    /// <summary>
    /// Checks the bearer token on every request (ID4) with the same settings Identity signs
    /// them with, and defines the role-based policies.
    /// </summary>
    public static IServiceCollection AddStockFlowAuthentication(this IServiceCollection services, JwtSettings jwt)
    {
        ArgumentNullException.ThrowIfNull(jwt);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keep the claim names as issued ("sub", "role"), not ASP.NET's long URI versions.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = jwt.CreateValidationParameters();
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.Customer, policy => policy
                .RequireRole(IdentityRoles.Customer)
                .RequireClaim(IdentityClaims.CustomerId))
            .AddPolicy(AuthorizationPolicies.WarehouseStaff, policy => policy
                .RequireRole(IdentityRoles.WarehouseStaff, IdentityRoles.Administrator))
            .AddPolicy(AuthorizationPolicies.Administrator, policy => policy
                .RequireRole(IdentityRoles.Administrator));

        return services;
    }
}
