using StockFlow.Identity.Application.Customers;
using StockFlow.Identity.Application.Employees;
using StockFlow.Identity.Application.Passwords;
using StockFlow.Identity.Application.SignIn;
using StockFlow.Identity.Contracts;

namespace StockFlow.Identity.UnitTests.Application;

/// <summary>One set of fakes plus a factory per handler, like the other modules' test worlds.</summary>
internal sealed class IdentityWorld
{
    public const string GoodPassword = "correct horse battery";

    public IdentityWorld()
    {
        Tokens = new FakeAccessTokenIssuer(Clock);
    }

    public FakeUserAccounts Users { get; } = new();

    public FakeCustomerAccountRepository Customers { get; } = new();

    public FakeEmployeeProfileRepository Employees { get; } = new();

    public FakeAccessTokenIssuer Tokens { get; }

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public TestClock Clock { get; } = new();

    public RegisterCustomerHandler RegisterCustomer() =>
        new(new RegisterCustomerValidator(), Users, Customers, UnitOfWork, Clock);

    public SignInHandler SignIn() =>
        new(new SignInValidator(), Users, Customers, Employees, Tokens, UnitOfWork);

    public CreateEmployeeHandler CreateEmployee() =>
        new(new CreateEmployeeValidator(), Users, Employees, UnitOfWork, Clock);

    public DeactivateEmployeeHandler DeactivateEmployee() =>
        new(new DeactivateEmployeeValidator(), Employees, UnitOfWork, Clock);

    public SuspendCustomerAccountHandler SuspendCustomer() =>
        new(new SuspendCustomerAccountValidator(), Customers, UnitOfWork, Clock);

    public ChangePasswordHandler ChangePassword() =>
        new(new ChangePasswordValidator(), Users, UnitOfWork);

    /// <summary>Registers a customer and returns its IDs; fails the test if it can't.</summary>
    public async Task<RegisterCustomerResponse> RegisterAsync(string email = "buyer@acme.test")
    {
        var result = await RegisterCustomer().HandleAsync(
            new RegisterCustomerCommand(email, GoodPassword, "Acme Ltd"), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    public async Task<Guid> CreateEmployeeAsync(string email = "sam@stockflow.test", string role = IdentityRoles.WarehouseStaff)
    {
        var result = await CreateEmployee().HandleAsync(
            new CreateEmployeeCommand(email, GoodPassword, "Sam Picker", role), CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }
}
