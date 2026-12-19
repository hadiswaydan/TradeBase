using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application;
using StockFlow.Identity.Application.Customers;
using StockFlow.Identity.Application.SignIn;
using StockFlow.Identity.Contracts;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.UnitTests.Application;

public sealed class RegistrationAndSignInTests
{
    private readonly IdentityWorld _world = new();

    [Fact]
    public async Task Register_creates_the_account_and_its_customer_user_in_one_commit()
    {
        var response = await _world.RegisterAsync();

        var account = Assert.Single(_world.Customers.Accounts);
        var user = Assert.Single(_world.Users.Users);
        Assert.Equal(response.CustomerId, account.Id.Value);
        Assert.Equal(response.UserId, user.Id.Value);
        Assert.Equal(IdentityRoles.Customer, user.Role);
        Assert.Equal(account.Id, user.CustomerId);
        Assert.Equal(_world.Clock.Now, account.RegisteredAt);
        Assert.Equal(1, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Register_with_a_taken_email_saves_nothing()
    {
        await _world.RegisterAsync("buyer@acme.test");

        var result = await _world.RegisterCustomer().HandleAsync(
            new RegisterCustomerCommand("BUYER@acme.test", IdentityWorld.GoodPassword, "Other Ltd"), CancellationToken.None);

        Assert.Equal("Identity.EmailTaken", result.Error.Code);
        Assert.Equal(ErrorKind.Conflict, result.Error.Kind);
        Assert.Single(_world.Customers.Accounts);
        Assert.Equal(1, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task Register_with_a_password_the_policy_rejects_saves_nothing()
    {
        var result = await _world.RegisterCustomer().HandleAsync(
            new RegisterCustomerCommand("buyer@acme.test", "short", "Acme Ltd"), CancellationToken.None);

        Assert.Equal("Identity.PasswordRejected", result.Error.Code);
        Assert.Empty(_world.Customers.Accounts);
        Assert.Equal(0, _world.UnitOfWork.Commits);
    }

    [Theory]
    [InlineData("not-an-email", "Acme Ltd")]
    [InlineData("buyer@acme.test", "")]
    public async Task Register_rejects_malformed_input(string email, string companyName)
    {
        var result = await _world.RegisterCustomer().HandleAsync(
            new RegisterCustomerCommand(email, IdentityWorld.GoodPassword, companyName), CancellationToken.None);

        Assert.Equal(ValidationExtensions.ValidationFailedCode, result.Error.Code);
        Assert.Empty(_world.Users.Users);
    }

    [Fact]
    public async Task Register_reports_a_duplicate_caught_by_the_unique_index_as_email_taken()
    {
        _world.UnitOfWork.FailWith = new UniqueConstraintViolationException(
            IdentityConstraints.UniqueUserNameIndex, new InvalidOperationException("duplicate key"));

        var result = await _world.RegisterCustomer().HandleAsync(
            new RegisterCustomerCommand("buyer@acme.test", IdentityWorld.GoodPassword, "Acme Ltd"), CancellationToken.None);

        Assert.Equal("Identity.EmailTaken", result.Error.Code);
    }

    [Fact]
    public async Task Sign_in_with_the_right_password_issues_a_token()
    {
        var registered = await _world.RegisterAsync();

        var result = await _world.SignIn().HandleAsync(
            new SignInCommand(" buyer@acme.test ", IdentityWorld.GoodPassword), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(registered.UserId, result.Value.UserId);
        Assert.Equal(IdentityRoles.Customer, result.Value.Role);
        Assert.Equal($"token-for-{registered.UserId}", result.Value.AccessToken);
        Assert.Equal(new CustomerId(registered.CustomerId), Assert.Single(_world.Tokens.IssuedTo).CustomerId);
    }

    [Fact]
    public async Task Unknown_email_and_wrong_password_give_the_same_error()
    {
        await _world.RegisterAsync();

        var unknown = await _world.SignIn().HandleAsync(
            new SignInCommand("nobody@acme.test", IdentityWorld.GoodPassword), CancellationToken.None);
        var wrong = await _world.SignIn().HandleAsync(
            new SignInCommand("buyer@acme.test", "wrong password!!"), CancellationToken.None);

        Assert.Equal(unknown.Error, wrong.Error);
        Assert.Equal(ErrorKind.Unauthorized, wrong.Error.Kind);
        Assert.Empty(_world.Tokens.IssuedTo);
    }

    [Fact]
    public async Task A_wrong_password_is_committed_so_failures_add_up_to_a_lockout()
    {
        await _world.RegisterAsync();
        var commitsBefore = _world.UnitOfWork.Commits;

        await _world.SignIn().HandleAsync(new SignInCommand("buyer@acme.test", "wrong password!!"), CancellationToken.None);

        Assert.Equal(1, _world.Users.FailedChecks);
        Assert.Equal(commitsBefore + 1, _world.UnitOfWork.Commits);
    }

    [Fact]
    public async Task A_locked_out_user_is_refused_even_with_the_right_password()
    {
        var registered = await _world.RegisterAsync();
        _world.Users.LockedOut.Add(new(registered.UserId));

        var result = await _world.SignIn().HandleAsync(
            new SignInCommand("buyer@acme.test", IdentityWorld.GoodPassword), CancellationToken.None);

        Assert.Equal(IdentityErrors.LockedOut, result.Error);
        Assert.Empty(_world.Tokens.IssuedTo);
    }

    [Fact]
    public async Task A_suspended_customer_with_the_right_password_is_told_the_account_is_suspended()
    {
        await _world.RegisterAsync();
        _world.Customers.Accounts[0].Suspend(_world.Clock.Now);

        var result = await _world.SignIn().HandleAsync(
            new SignInCommand("buyer@acme.test", IdentityWorld.GoodPassword), CancellationToken.None);

        Assert.Equal(IdentityErrors.CustomerAccountSuspended, result.Error);
        Assert.Empty(_world.Tokens.IssuedTo);
    }

    [Fact]
    public async Task A_suspended_account_is_not_revealed_without_the_right_password()
    {
        await _world.RegisterAsync();
        _world.Customers.Accounts[0].Suspend(_world.Clock.Now);

        var result = await _world.SignIn().HandleAsync(
            new SignInCommand("buyer@acme.test", "wrong password!!"), CancellationToken.None);

        Assert.Equal(IdentityErrors.InvalidCredentials, result.Error);
    }

    [Fact]
    public async Task An_active_employee_signs_in_without_a_customer_id()
    {
        var userId = await _world.CreateEmployeeAsync(role: IdentityRoles.Administrator);

        var result = await _world.SignIn().HandleAsync(
            new SignInCommand("sam@stockflow.test", IdentityWorld.GoodPassword), CancellationToken.None);

        Assert.Equal(userId, result.Value.UserId);
        Assert.Equal(IdentityRoles.Administrator, result.Value.Role);
        Assert.Null(Assert.Single(_world.Tokens.IssuedTo).CustomerId);
    }

    [Fact]
    public async Task A_deactivated_employee_is_refused()
    {
        await _world.CreateEmployeeAsync();
        _world.Employees.Profiles[0].Deactivate(_world.Clock.Now);

        var result = await _world.SignIn().HandleAsync(
            new SignInCommand("sam@stockflow.test", IdentityWorld.GoodPassword), CancellationToken.None);

        Assert.Equal(IdentityErrors.EmployeeDeactivated, result.Error);
    }
}
