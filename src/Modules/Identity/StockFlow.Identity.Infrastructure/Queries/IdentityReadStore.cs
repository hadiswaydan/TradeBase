using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Application.Queries;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Domain.Customers;
using StockFlow.Identity.Domain.Employees;
using StockFlow.Identity.Domain.Users;
using StockFlow.Identity.Infrastructure.Persistence;

namespace StockFlow.Identity.Infrastructure.Queries;

/// <summary>Read-only queries, <c>AsNoTracking</c>, mapped in C# (same approach as Catalog).</summary>
internal sealed class IdentityReadStore(IdentityModuleDbContext db) : IIdentityReadStore
{
    public async Task<UserProfile?> GetUserProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return null;
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var roles = await RolesByUserAsync([userId], cancellationToken);
        var role = roles.GetValueOrDefault(userId, string.Empty);

        CustomerAccountSummary? customer = null;
        if (user.CustomerId is { } customerId)
        {
            var account = await db.CustomerAccounts.AsNoTracking()
                .FirstAsync(a => a.Id == customerId, cancellationToken);
            customer = ToSummary(account);
        }

        var id = new UserId(userId);
        var profile = await db.EmployeeProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        var employee = profile is null ? null : ToSummary(profile, user, role);

        return new UserProfile(user.Id, user.Email ?? string.Empty, role, customer, employee);
    }

    public async Task<PagedResult<CustomerAccountSummary>> ListCustomerAccountsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.CustomerAccounts.AsNoTracking();
        if (search is not null)
        {
            // LIKE '%search%', case-insensitive under SQL Server's default collation.
            query = query.Where(account => account.CompanyName.Contains(search));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var accounts = await query
            .OrderBy(account => account.CompanyName)
            .ThenBy(account => account.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerAccountSummary>(accounts.Select(ToSummary).ToList(), page, pageSize, totalCount);
    }

    public async Task<IReadOnlyList<EmployeeSummary>> ListEmployeesAsync(CancellationToken cancellationToken)
    {
        var profiles = await db.EmployeeProfiles.AsNoTracking()
            .OrderBy(profile => profile.FullName)
            .ThenBy(profile => profile.Id)
            .ToListAsync(cancellationToken);

        // Joined in C#: EF can't join a UserId key to Identity's Guid key (see EmployeeProfileConfiguration).
        var userIds = profiles.Select(profile => profile.Id.Value).ToList();
        var users = await db.Users.AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, cancellationToken);
        var roles = await RolesByUserAsync(userIds, cancellationToken);

        return profiles
            .Select(profile => ToSummary(profile, users[profile.Id.Value], roles.GetValueOrDefault(profile.Id.Value, string.Empty)))
            .ToList();
    }

    /// <summary>Each user's role name. There are only three roles, so they are all loaded.</summary>
    private async Task<Dictionary<Guid, string>> RolesByUserAsync(List<Guid> userIds, CancellationToken cancellationToken)
    {
        var roleNames = await db.Roles
            .AsNoTracking()
            .ToDictionaryAsync(role => role.Id, role => role.Name ?? string.Empty, cancellationToken);

        var userRoles = await db.UserRoles
            .AsNoTracking()
            .Where(userRole => userIds.Contains(userRole.UserId))
            .ToListAsync(cancellationToken);

        return userRoles.ToDictionary(userRole => userRole.UserId, userRole => roleNames[userRole.RoleId]);
    }

    private static CustomerAccountSummary ToSummary(CustomerAccount account) =>
        new(account.Id.Value, account.CompanyName, account.Status.ToString(), account.RegisteredAt);

    private static EmployeeSummary ToSummary(EmployeeProfile profile, ApplicationUser user, string role) =>
        new(profile.Id.Value, user.Email ?? string.Empty, profile.FullName, role, profile.IsActive);
}
