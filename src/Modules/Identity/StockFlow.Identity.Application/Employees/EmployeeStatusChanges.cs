using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Application.Employees;

/// <param name="ActingUserId">The administrator doing it, from their token.</param>
public sealed record DeactivateEmployeeCommand(Guid ActingUserId, Guid EmployeeUserId);

public sealed record ReactivateEmployeeCommand(Guid EmployeeUserId);

public sealed class DeactivateEmployeeValidator : AbstractValidator<DeactivateEmployeeCommand>
{
    public DeactivateEmployeeValidator()
    {
        RuleFor(command => command.ActingUserId).NotEmpty();
        RuleFor(command => command.EmployeeUserId).NotEmpty();
    }
}

public sealed class ReactivateEmployeeValidator : AbstractValidator<ReactivateEmployeeCommand>
{
    public ReactivateEmployeeValidator() => RuleFor(command => command.EmployeeUserId).NotEmpty();
}

/// <summary>
/// Administrator: an employee who left can no longer sign in. Idempotent. Refused for one's own
/// account, so the acting administrator always keeps access.
/// </summary>
public sealed class DeactivateEmployeeHandler(
    IValidator<DeactivateEmployeeCommand> validator,
    IEmployeeProfileRepository employees,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(DeactivateEmployeeCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        if (command.ActingUserId == command.EmployeeUserId)
        {
            return IdentityErrors.CannotDeactivateYourself;
        }

        var profile = await employees.GetByIdAsync(new UserId(command.EmployeeUserId), cancellationToken);
        if (profile is null)
        {
            return IdentityErrors.EmployeeNotFound(command.EmployeeUserId);
        }

        profile.Deactivate(clock.GetUtcNow());
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>Administrator: lets a deactivated employee sign in again. Idempotent.</summary>
public sealed class ReactivateEmployeeHandler(
    IValidator<ReactivateEmployeeCommand> validator,
    IEmployeeProfileRepository employees,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(ReactivateEmployeeCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        var profile = await employees.GetByIdAsync(new UserId(command.EmployeeUserId), cancellationToken);
        if (profile is null)
        {
            return IdentityErrors.EmployeeNotFound(command.EmployeeUserId);
        }

        profile.Reactivate();
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
