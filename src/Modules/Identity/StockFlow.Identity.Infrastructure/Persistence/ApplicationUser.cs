using Microsoft.AspNetCore.Identity;
using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Identity.Infrastructure.Persistence;

/// <summary>
/// A login, as ASP.NET Core Identity stores it: email, password hash, lockout counters, security
/// stamp (spec 3.6). It lives in Infrastructure, not Domain, because it derives from Identity's
/// <see cref="IdentityUser{TKey}"/>, and the domain may not depend on a framework (ID1).
/// </summary>
/// <remarks>
/// The one StockFlow-specific column is <see cref="CustomerId"/>: which business this person
/// signs in for. Null for employees. The user name is always the email (ID5).
/// </remarks>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser(UserId id, string email, CustomerId? customerId)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        // Set here, not by the database, so the use case knows the ID before saving (F2).
        Id = id.Value;
        UserName = email;
        Email = email;
        CustomerId = customerId;
    }

    // For EF Core only.
    private ApplicationUser()
    {
    }

    public CustomerId? CustomerId { get; private set; }
}
