using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Contracts;
using StockFlow.Identity.Domain.Customers;
using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Application.Customers;

public sealed record RegisterCustomerCommand(string Email, string Password, string CompanyName);

public sealed record RegisterCustomerResponse(Guid UserId, Guid CustomerId);

public sealed class RegisterCustomerValidator : AbstractValidator<RegisterCustomerCommand>
{
    public RegisterCustomerValidator()
    {
        RuleFor(command => command.Email).ValidEmail();
        RuleFor(command => command.Password).ValidPasswordInput();
        RuleFor(command => command.CompanyName).NotEmpty().MaximumLength(CustomerAccount.CompanyNameMaxLength);
    }
}

/// <summary>
/// Self-service sign-up for a business: creates the customer account and its first user, with
/// the Customer role, in one transaction (ID5). The client signs in afterwards.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why one transaction matters.</b> If the user were saved first and the account failed, the
/// email would be taken by a login that belongs to nothing, and signing up again would fail.
/// Both are staged, then committed together, or neither exists.
/// </para>
/// <para>
/// <b>Duplicate emails</b> work like SKUs (D6): Identity checks first, and the unique index on
/// the user name catches two sign-ups racing past that check. Both return the same error.
/// </para>
/// </remarks>
public sealed class RegisterCustomerHandler(
    IValidator<RegisterCustomerCommand> validator,
    IUserAccounts users,
    ICustomerAccountRepository customers,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<RegisterCustomerResponse>> HandleAsync(
        RegisterCustomerCommand command,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var email = command.Email.Trim();
        var account = CustomerAccount.Register(command.CompanyName, clock.GetUtcNow());
        var userId = UserId.New();

        var created = await users.CreateAsync(
            new NewUser(userId, email, command.Password, IdentityRoles.Customer, account.Id),
            cancellationToken);
        if (created.IsFailure)
        {
            // Nothing was committed, and the scope (with the staged user) is thrown away.
            return created.Error;
        }

        customers.Add(account);

        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == IdentityConstraints.UniqueUserNameIndex)
        {
            return IdentityErrors.EmailTaken(email);
        }

        return new RegisterCustomerResponse(userId.Value, account.Id.Value);
    }
}
