using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Domain.Customers;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Application.Customers;

public sealed record SuspendCustomerAccountCommand(Guid CustomerId);

public sealed record ReactivateCustomerAccountCommand(Guid CustomerId);

/// <param name="CustomerId">From the signed-in user's token, so customers rename only their own company (O8).</param>
public sealed record RenameCustomerAccountCommand(Guid CustomerId, string CompanyName);

public sealed class SuspendCustomerAccountValidator : AbstractValidator<SuspendCustomerAccountCommand>
{
    public SuspendCustomerAccountValidator() => RuleFor(command => command.CustomerId).NotEmpty();
}

public sealed class ReactivateCustomerAccountValidator : AbstractValidator<ReactivateCustomerAccountCommand>
{
    public ReactivateCustomerAccountValidator() => RuleFor(command => command.CustomerId).NotEmpty();
}

public sealed class RenameCustomerAccountValidator : AbstractValidator<RenameCustomerAccountCommand>
{
    public RenameCustomerAccountValidator()
    {
        RuleFor(command => command.CustomerId).NotEmpty();
        RuleFor(command => command.CompanyName).NotEmpty().MaximumLength(CustomerAccount.CompanyNameMaxLength);
    }
}

/// <summary>
/// Administrator: stops a business from signing in (ID6). Idempotent. Orders it already placed
/// are not touched: suspension is about access, not about cancelling business.
/// </summary>
public sealed class SuspendCustomerAccountHandler(
    IValidator<SuspendCustomerAccountCommand> validator,
    ICustomerAccountRepository customers,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result> HandleAsync(SuspendCustomerAccountCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        var now = clock.GetUtcNow();
        return await CustomerAccountChange.ApplyAsync(
            customers, unitOfWork, command.CustomerId, account => account.Suspend(now), cancellationToken);
    }
}

/// <summary>Administrator: lets a suspended business sign in again. Idempotent.</summary>
public sealed class ReactivateCustomerAccountHandler(
    IValidator<ReactivateCustomerAccountCommand> validator,
    ICustomerAccountRepository customers,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(ReactivateCustomerAccountCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        return await CustomerAccountChange.ApplyAsync(
            customers, unitOfWork, command.CustomerId, account => account.Reactivate(), cancellationToken);
    }
}

/// <summary>Customer: changes the company name shown on their account.</summary>
public sealed class RenameCustomerAccountHandler(
    IValidator<RenameCustomerAccountCommand> validator,
    ICustomerAccountRepository customers,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(RenameCustomerAccountCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation;
        }

        return await CustomerAccountChange.ApplyAsync(
            customers, unitOfWork, command.CustomerId, account => account.Rename(command.CompanyName), cancellationToken);
    }
}

/// <summary>Load, change, commit: the shared shape of the three handlers above.</summary>
internal static class CustomerAccountChange
{
    public static async Task<Result> ApplyAsync(
        ICustomerAccountRepository customers,
        IUnitOfWork unitOfWork,
        Guid customerId,
        Action<CustomerAccount> change,
        CancellationToken cancellationToken)
    {
        var account = await customers.GetByIdAsync(new CustomerId(customerId), cancellationToken);
        if (account is null)
        {
            return IdentityErrors.CustomerAccountNotFound(customerId);
        }

        change(account);
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
