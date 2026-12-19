using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Contracts;
using StockFlow.Identity.Domain.Employees;
using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Application.Employees;

/// <param name="InitialPassword">Set by the administrator and handed to the employee, who should change it.</param>
/// <param name="Role"><see cref="IdentityRoles.WarehouseStaff"/> or <see cref="IdentityRoles.Administrator"/>.</param>
public sealed record CreateEmployeeCommand(string Email, string InitialPassword, string FullName, string Role);

public sealed class CreateEmployeeValidator : AbstractValidator<CreateEmployeeCommand>
{
    public CreateEmployeeValidator()
    {
        RuleFor(command => command.Email).ValidEmail();
        RuleFor(command => command.InitialPassword).ValidPasswordInput();
        RuleFor(command => command.FullName).NotEmpty().MaximumLength(EmployeeProfile.FullNameMaxLength);
        RuleFor(command => command.Role)
            .Must(role => IdentityRoles.EmployeeRoles.Contains(role))
            .WithMessage($"Role must be one of: {string.Join(", ", IdentityRoles.EmployeeRoles)}.");
    }
}

/// <summary>
/// Administrator: adds an employee login and its profile in one transaction. Employees can't sign
/// themselves up; only customers can (ID6). Same duplicate-email handling as
/// <see cref="Customers.RegisterCustomerHandler"/>.
/// </summary>
public sealed class CreateEmployeeHandler(
    IValidator<CreateEmployeeCommand> validator,
    IUserAccounts users,
    IEmployeeProfileRepository employees,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(CreateEmployeeCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var email = command.Email.Trim();
        var userId = UserId.New();

        var created = await users.CreateAsync(
            new NewUser(userId, email, command.InitialPassword, command.Role, CustomerId: null),
            cancellationToken);
        if (created.IsFailure)
        {
            return created.Error;
        }

        employees.Add(EmployeeProfile.Create(userId, command.FullName, clock.GetUtcNow()));

        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == IdentityConstraints.UniqueUserNameIndex)
        {
            return IdentityErrors.EmailTaken(email);
        }

        return userId.Value;
    }
}
