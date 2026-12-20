using System.Security.Claims;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Identity.Contracts;

/// <summary>
/// What an access token says about the signed-in user (ID4), and helpers to read it back. The
/// token is the only thing other modules' endpoints need: they never call Identity to learn who
/// is asking.
/// </summary>
/// <remarks>
/// Claim names are the standard short JWT ones (<c>sub</c>, <c>email</c>, <c>role</c>), plus
/// <see cref="CustomerId"/> for customers. The API must read tokens with inbound claim mapping
/// turned off, otherwise ASP.NET renames them to long URIs.
/// </remarks>
public static class IdentityClaims
{
    /// <summary>The user's ID (JWT "subject").</summary>
    public const string UserId = "sub";

    public const string Email = "email";

    public const string Role = "role";

    /// <summary>The customer account the user signs in for. Present only for customers.</summary>
    public const string CustomerId = "customer_id";

    /// <summary>The signed-in user's ID, or null if the principal isn't a TradeBase user.</summary>
    public static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return Guid.TryParse(principal.FindFirst(UserId)?.Value, out var id) && id != Guid.Empty ? id : null;
    }

    /// <summary>
    /// The customer the signed-in user acts for (O8), or null for employees. Orders' handlers take
    /// this as their <c>CustomerId</c> input.
    /// </summary>
    public static CustomerId? GetCustomerId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return Guid.TryParse(principal.FindFirst(CustomerId)?.Value, out var id) && id != Guid.Empty
            ? new CustomerId(id)
            : null;
    }
}
