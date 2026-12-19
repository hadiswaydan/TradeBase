using Microsoft.AspNetCore.Identity;
using StockFlow.Identity.Application;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Domain.Users;
using StockFlow.Identity.Infrastructure.Persistence;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Infrastructure.Users;

/// <summary>
/// <see cref="IUserAccounts"/> on top of ASP.NET Core Identity's <see cref="UserManager{TUser}"/>
/// (ID1). Identity does the security-sensitive work: password hashing, the password policy,
/// lockout counting, normalizing emails. This class only translates between its types and the
/// application's.
/// </summary>
/// <remarks>
/// <c>UserManager</c> takes no cancellation token on most methods; it uses the store's. The
/// token parameters are kept on the interface for when that changes, and for the fakes.
/// </remarks>
internal sealed class UserAccounts(UserManager<ApplicationUser> userManager) : IUserAccounts
{
    public async Task<Result> CreateAsync(NewUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        var applicationUser = new ApplicationUser(user.Id, user.Email, user.CustomerId);

        // Hashes the password, applies the password policy, checks the email isn't taken, stages the row.
        var created = await userManager.CreateAsync(applicationUser, user.Password);
        if (!created.Succeeded)
        {
            return IdentityResultErrors.ToError(created, user.Email);
        }

        var roleAdded = await userManager.AddToRoleAsync(applicationUser, user.Role);
        if (!roleAdded.Succeeded)
        {
            // The roles are seeded by the migration, so this is a bug, not a user mistake.
            throw new InvalidOperationException(
                $"Could not give role '{user.Role}' to a new user: {string.Join(", ", roleAdded.Errors.Select(error => error.Code))}.");
        }

        return Result.Success();
    }

    public async Task<UserInfo?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        return user is null ? null : await ToInfoAsync(user);
    }

    public async Task<UserInfo?> FindByIdAsync(UserId userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var user = await userManager.FindByIdAsync(userId.Value.ToString());
        return user is null ? null : await ToInfoAsync(user);
    }

    /// <remarks>
    /// The same steps as Identity's <c>SignInManager.CheckPasswordSignInAsync</c>. That class needs
    /// an HTTP request, so it can't run in the application layer's tests or the Worker; the steps
    /// are short enough to repeat.
    /// </remarks>
    public async Task<PasswordCheck> CheckPasswordAsync(UserId userId, string password, CancellationToken cancellationToken)
    {
        var user = await RequireAsync(userId);

        if (await userManager.IsLockedOutAsync(user))
        {
            return PasswordCheck.LockedOut;
        }

        if (await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.ResetAccessFailedCountAsync(user);
            return PasswordCheck.Succeeded;
        }

        // Counts the failure; at the limit, locks the user out and resets the count (ID7).
        await userManager.AccessFailedAsync(user);
        return await userManager.IsLockedOutAsync(user) ? PasswordCheck.LockedOut : PasswordCheck.Failed;
    }

    public async Task<Result> ChangePasswordAsync(
        UserId userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        var user = await RequireAsync(userId);

        var changed = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        return changed.Succeeded ? Result.Success() : IdentityResultErrors.ToError(changed, user.Email ?? string.Empty);
    }

    private async Task<ApplicationUser> RequireAsync(UserId userId)
    {
        ArgumentNullException.ThrowIfNull(userId);

        return await userManager.FindByIdAsync(userId.Value.ToString())
            ?? throw new InvalidOperationException($"User {userId} does not exist.");
    }

    private async Task<UserInfo> ToInfoAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        if (roles.Count != 1)
        {
            throw new InvalidOperationException($"User {user.Id} has {roles.Count} roles; every user has exactly one (ID3).");
        }

        var email = user.Email ?? throw new InvalidOperationException($"User {user.Id} has no email.");
        return new UserInfo(new UserId(user.Id), email, roles[0], user.CustomerId);
    }
}
