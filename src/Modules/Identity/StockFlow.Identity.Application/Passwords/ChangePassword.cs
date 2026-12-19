using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Application.Passwords;

/// <param name="UserId">From the signed-in user's token: people change only their own password.</param>
public sealed record ChangePasswordCommand(Guid UserId, string CurrentPassword, string NewPassword);

public sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.CurrentPassword).ValidPasswordInput();
        RuleFor(command => command.NewPassword).ValidPasswordInput();
    }
}

/// <summary>
/// Requires the current password, so a stolen token alone can't take over the account. Tokens
/// already issued stay valid until they expire (known gap, see the module doc).
/// </summary>
public sealed class ChangePasswordHandler(
    IValidator<ChangePasswordCommand> validator,
    IUserAccounts users,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        var userId = new UserId(command.UserId);
        if (await users.FindByIdAsync(userId, cancellationToken) is null)
        {
            return IdentityErrors.UserNotFound(command.UserId);
        }

        var changed = await users.ChangePasswordAsync(userId, command.CurrentPassword, command.NewPassword, cancellationToken);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
