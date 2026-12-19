using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Application.SignIn;

public sealed record SignInCommand(string Email, string Password);

/// <param name="AccessToken">Sent as <c>Authorization: Bearer &lt;token&gt;</c> until <paramref name="ExpiresAt"/>.</param>
public sealed record SignInResponse(string AccessToken, DateTimeOffset ExpiresAt, Guid UserId, string Role);

public sealed class SignInValidator : AbstractValidator<SignInCommand>
{
    public SignInValidator()
    {
        // No email format check: a malformed email simply has no account (ID8).
        RuleFor(command => command.Email).NotEmpty().MaximumLength(AccountRules.EmailMaxLength);
        RuleFor(command => command.Password).ValidPasswordInput();
    }
}

/// <summary>
/// Checks email and password and, if the person may sign in, issues an access token (ID4).
/// </summary>
/// <remarks>
/// <para>The order of the checks is deliberate (ID8):</para>
/// <list type="number">
/// <item>Unknown email and wrong password give the same error, so nobody can probe for accounts.</item>
/// <item>The password is checked before the account's status. Only someone who knows the
/// password learns that the account is suspended or deactivated.</item>
/// <item>The commit runs even when the password was wrong: the failure count is what leads to a
/// lockout (ID7), so it must be saved.</item>
/// </list>
/// </remarks>
public sealed class SignInHandler(
    IValidator<SignInCommand> validator,
    IUserAccounts users,
    ICustomerAccountRepository customers,
    IEmployeeProfileRepository employees,
    IAccessTokenIssuer tokens,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<SignInResponse>> HandleAsync(SignInCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var user = await users.FindByEmailAsync(command.Email.Trim(), cancellationToken);
        if (user is null)
        {
            return IdentityErrors.InvalidCredentials;
        }

        var check = await users.CheckPasswordAsync(user.Id, command.Password, cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);

        switch (check)
        {
            case PasswordCheck.Failed:
                return IdentityErrors.InvalidCredentials;
            case PasswordCheck.LockedOut:
                return IdentityErrors.LockedOut;
        }

        var refusal = await AccessRefusalAsync(user, cancellationToken);
        if (refusal is not null)
        {
            return refusal;
        }

        var token = tokens.Issue(user);
        return new SignInResponse(token.Value, token.ExpiresAt, user.Id.Value, user.Role);
    }

    /// <summary>A customer needs an active account; an employee an active profile (ID6).</summary>
    private async Task<Error?> AccessRefusalAsync(UserInfo user, CancellationToken cancellationToken)
    {
        if (user.CustomerId is { } customerId)
        {
            var account = await customers.GetByIdAsync(customerId, cancellationToken);
            if (account is null)
            {
                throw new InvalidOperationException($"User {user.Id} points to missing customer account {customerId}.");
            }

            if (!account.IsActive)
            {
                return IdentityErrors.CustomerAccountSuspended;
            }

            return null;
        }

        var profile = await employees.GetByIdAsync(user.Id, cancellationToken);
        if (profile is null)
        {
            throw new InvalidOperationException($"Employee user {user.Id} has no employee profile.");
        }

        if (!profile.IsActive)
        {
            return IdentityErrors.EmployeeDeactivated;
        }

        return null;
    }
}
