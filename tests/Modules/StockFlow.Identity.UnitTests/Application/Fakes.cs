using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.Identity.Application;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Domain.Customers;
using StockFlow.Identity.Domain.Employees;
using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.UnitTests.Application;

/// <summary>
/// Stands in for ASP.NET Core Identity. It mimics just enough: unique emails, a length-only
/// password policy (ID7), and a lockout flag tests set directly. The real lockout counting is
/// Identity's, and is covered by the integration tests.
/// </summary>
internal sealed class FakeUserAccounts : IUserAccounts
{
    public const int MinimumPasswordLength = 12;

    private readonly Dictionary<UserId, string> _passwords = [];

    public List<UserInfo> Users { get; } = [];

    public HashSet<UserId> LockedOut { get; } = [];

    public int FailedChecks { get; private set; }

    public Task<Result> CreateAsync(NewUser user, CancellationToken cancellationToken)
    {
        if (Users.Any(existing => string.Equals(existing.Email, user.Email, StringComparison.OrdinalIgnoreCase)))
        {
            return Task.FromResult<Result>(IdentityErrors.EmailTaken(user.Email));
        }

        if (user.Password.Length < MinimumPasswordLength)
        {
            return Task.FromResult<Result>(IdentityErrors.PasswordRejected("Passwords must be at least 12 characters."));
        }

        Users.Add(new UserInfo(user.Id, user.Email, user.Role, user.CustomerId));
        _passwords[user.Id] = user.Password;
        return Task.FromResult(Result.Success());
    }

    public Task<UserInfo?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(Users.FirstOrDefault(user => string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)));

    public Task<UserInfo?> FindByIdAsync(UserId userId, CancellationToken cancellationToken) =>
        Task.FromResult(Users.FirstOrDefault(user => user.Id == userId));

    public Task<PasswordCheck> CheckPasswordAsync(UserId userId, string password, CancellationToken cancellationToken)
    {
        if (LockedOut.Contains(userId))
        {
            return Task.FromResult(PasswordCheck.LockedOut);
        }

        if (_passwords[userId] == password)
        {
            return Task.FromResult(PasswordCheck.Succeeded);
        }

        FailedChecks++;
        return Task.FromResult(PasswordCheck.Failed);
    }

    public Task<Result> ChangePasswordAsync(
        UserId userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        if (_passwords[userId] != currentPassword)
        {
            return Task.FromResult<Result>(IdentityErrors.CurrentPasswordIncorrect);
        }

        if (newPassword.Length < MinimumPasswordLength)
        {
            return Task.FromResult<Result>(IdentityErrors.PasswordRejected("Passwords must be at least 12 characters."));
        }

        _passwords[userId] = newPassword;
        return Task.FromResult(Result.Success());
    }

    public bool HasPassword(UserId userId, string password) => _passwords[userId] == password;
}

internal sealed class FakeCustomerAccountRepository : ICustomerAccountRepository
{
    public List<CustomerAccount> Accounts { get; } = [];

    public Task<CustomerAccount?> GetByIdAsync(CustomerId customerId, CancellationToken cancellationToken) =>
        Task.FromResult(Accounts.FirstOrDefault(account => account.Id == customerId));

    public void Add(CustomerAccount account) => Accounts.Add(account);
}

internal sealed class FakeEmployeeProfileRepository : IEmployeeProfileRepository
{
    public List<EmployeeProfile> Profiles { get; } = [];

    public Task<EmployeeProfile?> GetByIdAsync(UserId userId, CancellationToken cancellationToken) =>
        Task.FromResult(Profiles.FirstOrDefault(profile => profile.Id == userId));

    public void Add(EmployeeProfile profile) => Profiles.Add(profile);
}

internal sealed class FakeAccessTokenIssuer(TimeProvider clock) : IAccessTokenIssuer
{
    public List<UserInfo> IssuedTo { get; } = [];

    public AccessToken Issue(UserInfo user)
    {
        IssuedTo.Add(user);
        return new AccessToken($"token-for-{user.Id}", clock.GetUtcNow().AddHours(1));
    }
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Commits { get; private set; }

    /// <summary>Set to simulate the database rejecting a duplicate that slipped past the check.</summary>
    public Exception? FailWith { get; set; }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        Commits++;
        return Task.CompletedTask;
    }
}

internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}
