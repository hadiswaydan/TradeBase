using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Application.Abstractions;

/// <summary>
/// Logins: email, password, lockout and role. Infrastructure implements it with ASP.NET Core
/// Identity's <c>UserManager</c> (ID1). The use cases never see Identity's types, so they can be
/// tested with a fake and read like the other modules' handlers.
/// </summary>
/// <remarks>
/// Like a repository, every method only <em>stages</em> changes. The handler calls the unit of
/// work, so a new user and its customer account are saved in one transaction (F5, ID5).
/// </remarks>
public interface IUserAccounts
{
    /// <summary>
    /// Stages a new user with exactly one role. Fails with <see cref="IdentityErrors.EmailTaken"/>,
    /// <see cref="IdentityErrors.InvalidEmail"/> or <see cref="IdentityErrors.PasswordRejected"/>.
    /// </summary>
    Task<Result> CreateAsync(NewUser user, CancellationToken cancellationToken);

    /// <summary>Case-insensitive, like the unique index.</summary>
    Task<UserInfo?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    Task<UserInfo?> FindByIdAsync(UserId userId, CancellationToken cancellationToken);

    /// <summary>
    /// Checks a password and counts failures: after too many in a row the user is locked out for
    /// a while (ID7). A locked-out user is refused even with the right password.
    /// </summary>
    Task<PasswordCheck> CheckPasswordAsync(UserId userId, string password, CancellationToken cancellationToken);

    /// <summary>
    /// Fails with <see cref="IdentityErrors.CurrentPasswordIncorrect"/> or
    /// <see cref="IdentityErrors.PasswordRejected"/>.
    /// </summary>
    Task<Result> ChangePasswordAsync(
        UserId userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken);
}

/// <param name="Id">Chosen by the use case (F2), so the customer account or employee profile can be created with it.</param>
/// <param name="CustomerId">The account a customer signs in for; null for employees.</param>
public sealed record NewUser(UserId Id, string Email, string Password, string Role, CustomerId? CustomerId);

/// <summary>A user as the use cases need it. No password hash: that never leaves Infrastructure.</summary>
public sealed record UserInfo(UserId Id, string Email, string Role, CustomerId? CustomerId)
{
    public bool IsCustomer => CustomerId is not null;
}

public enum PasswordCheck
{
    Succeeded,
    Failed,
    LockedOut,
}
