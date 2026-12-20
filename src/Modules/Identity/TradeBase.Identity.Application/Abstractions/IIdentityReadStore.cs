using TradeBase.BuildingBlocks.Application.Queries;

namespace TradeBase.Identity.Application.Abstractions;

/// <summary>Read-only queries; same idea as Catalog's read store.</summary>
public interface IIdentityReadStore
{
    Task<UserProfile?> GetUserProfileAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Ordered by company name. <paramref name="search"/> matches part of the name.</summary>
    Task<PagedResult<CustomerAccountSummary>> ListCustomerAccountsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>Ordered by full name, inactive employees included.</summary>
    Task<IReadOnlyList<EmployeeSummary>> ListEmployeesAsync(CancellationToken cancellationToken);
}

/// <summary>"Who am I": a customer has <see cref="Customer"/>, an employee has <see cref="Employee"/>.</summary>
public sealed record UserProfile(
    Guid UserId,
    string Email,
    string Role,
    CustomerAccountSummary? Customer,
    EmployeeSummary? Employee);

public sealed record CustomerAccountSummary(Guid CustomerId, string CompanyName, string Status, DateTimeOffset RegisteredAt);

public sealed record EmployeeSummary(Guid UserId, string Email, string FullName, string Role, bool IsActive);
