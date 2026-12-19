using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application;
using StockFlow.Identity.Application.Customers;
using StockFlow.Identity.Application.Employees;
using StockFlow.Identity.Application.Passwords;
using StockFlow.Identity.Contracts;
using StockFlow.Identity.Domain.Customers;
using StockFlow.Identity.Domain.Users;

namespace StockFlow.Identity.UnitTests.Application;

public sealed class AdministrationTests
{
    private readonly IdentityWorld _world = new();

    [Fact]
    public async Task Create_employee_creates_the_user_and_its_profile_in_one_commit()
    {
        var userId = await _world.CreateEmployeeAsync(role: IdentityRoles.WarehouseStaff);

        var user = Assert.Single(_world.Users.Users);
        var profile = Assert.Single(_world.Employees.Profiles);
        Assert.Equal(userId, user.Id.Value);
        Assert.Equal(user.Id, profile.Id);
        Assert.Equal(IdentityRoles.WarehouseStaff, user.Role);
        Assert.Null(user.CustomerId);
        Assert.Equal(1, _world.UnitOfWork.Commits);
    }

    [Theory]
    [InlineData(IdentityRoles.Customer)]
    [InlineData("SuperUser")]
    public async Task An_employee_cannot_get_a_customer_or_unknown_role(string role)
    {
        var result = await _world.CreateEmployee().HandleAsync(
            new CreateEmployeeCommand("sam@stockflow.test", IdentityWorld.GoodPassword, "Sam", role), CancellationToken.None);

        Assert.Equal(ValidationExtensions.ValidationFailedCode, result.Error.Code);
        Assert.Empty(_world.Users.Users);
    }

    [Fact]
    public async Task An_administrator_cannot_deactivate_themselves()
    {
        var adminId = await _world.CreateEmployeeAsync(role: IdentityRoles.Administrator);

        var result = await _world.DeactivateEmployee().HandleAsync(
            new DeactivateEmployeeCommand(adminId, adminId), CancellationToken.None);

        Assert.Equal(IdentityErrors.CannotDeactivateYourself, result.Error);
        Assert.True(_world.Employees.Profiles[0].IsActive);
    }

    [Fact]
    public async Task Deactivate_employee_marks_the_profile_inactive()
    {
        var adminId = await _world.CreateEmployeeAsync("admin@stockflow.test", IdentityRoles.Administrator);
        var staffId = await _world.CreateEmployeeAsync("sam@stockflow.test");

        var result = await _world.DeactivateEmployee().HandleAsync(
            new DeactivateEmployeeCommand(adminId, staffId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(_world.Employees.Profiles.Single(profile => profile.Id == new UserId(staffId)).IsActive);
    }

    [Fact]
    public async Task Deactivating_an_unknown_employee_is_not_found()
    {
        var result = await _world.DeactivateEmployee().HandleAsync(
            new DeactivateEmployeeCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Identity.EmployeeNotFound", result.Error.Code);
    }

    [Fact]
    public async Task Suspend_customer_account_suspends_and_commits()
    {
        var registered = await _world.RegisterAsync();

        var result = await _world.SuspendCustomer().HandleAsync(
            new SuspendCustomerAccountCommand(registered.CustomerId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CustomerAccountStatus.Suspended, _world.Customers.Accounts[0].Status);
        Assert.Equal(2, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Suspending_an_unknown_account_is_not_found()
    {
        var result = await _world.SuspendCustomer().HandleAsync(
            new SuspendCustomerAccountCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Identity.CustomerAccountNotFound", result.Error.Code);
    }

    [Fact]
    public async Task Change_password_needs_the_current_one()
    {
        var registered = await _world.RegisterAsync();

        var result = await _world.ChangePassword().HandleAsync(
            new ChangePasswordCommand(registered.UserId, "not my password", "a brand new passphrase"), CancellationToken.None);

        Assert.Equal(IdentityErrors.CurrentPasswordIncorrect, result.Error);
        Assert.True(_world.Users.HasPassword(new(registered.UserId), IdentityWorld.GoodPassword));
        Assert.Equal(1, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Change_password_replaces_it_and_commits()
    {
        var registered = await _world.RegisterAsync();

        var result = await _world.ChangePassword().HandleAsync(
            new ChangePasswordCommand(registered.UserId, IdentityWorld.GoodPassword, "a brand new passphrase"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(_world.Users.HasPassword(new(registered.UserId), "a brand new passphrase"));
        Assert.Equal(2, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Change_password_for_an_unknown_user_is_not_found()
    {
        var result = await _world.ChangePassword().HandleAsync(
            new ChangePasswordCommand(Guid.NewGuid(), IdentityWorld.GoodPassword, "a brand new passphrase"), CancellationToken.None);

        Assert.Equal("Identity.UserNotFound", result.Error.Code);
    }
}
