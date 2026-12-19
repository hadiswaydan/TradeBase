using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using StockFlow.Identity.Application;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Application.Customers;
using StockFlow.Identity.Application.Employees;
using StockFlow.Identity.Application.Passwords;
using StockFlow.Identity.Application.Queries;
using StockFlow.Identity.Contracts;
using StockFlow.SharedKernel.Results;

namespace StockFlow.IntegrationTests.Identity;

/// <summary>
/// What only a real database and the real ASP.NET Core Identity can show: that Identity's writes
/// join the unit of work's transaction (ID5), that the unique index backs up the email check,
/// that lockout counts survive between requests (ID7), and that issued tokens validate (ID4).
/// </summary>
public sealed class IdentityPersistenceTests(IdentityDatabaseFixture fixture) : IClassFixture<IdentityDatabaseFixture>
{
    [Fact]
    public async Task Register_then_sign_in_issues_a_token_the_api_accepts()
    {
        var email = IdentityDatabaseFixture.NewEmail("buyer");
        var registered = await fixture.RegisterAsync(email, company: "Token Test Ltd");
        Assert.True(registered.IsSuccess, registered.IsFailure ? registered.Error.Message : null);

        var signedIn = await fixture.SignInAsync(email.ToUpperInvariant());
        Assert.True(signedIn.IsSuccess, signedIn.IsFailure ? signedIn.Error.Message : null);

        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(
            signedIn.Value.AccessToken, fixture.Jwt.CreateValidationParameters());
        Assert.True(validation.IsValid, validation.Exception?.Message);
        Assert.Equal(registered.Value.UserId.ToString(), validation.Claims[IdentityClaims.UserId]);
        Assert.Equal(IdentityRoles.Customer, validation.Claims[IdentityClaims.Role]);
        Assert.Equal(registered.Value.CustomerId.ToString(), validation.Claims[IdentityClaims.CustomerId]);

        // The same claims, read the way an API endpoint will read them.
        Assert.Equal(registered.Value.UserId, validation.ClaimsIdentity is { } identity
            ? new System.Security.Claims.ClaimsPrincipal(identity).GetUserId()
            : null);

        var profile = await fixture.Runner.RunAsync<GetUserProfileHandler, Result<UserProfile>>(handler =>
            handler.HandleAsync(registered.Value.UserId, CancellationToken.None));
        Assert.Equal("Token Test Ltd", profile.Value.Customer?.CompanyName);
        Assert.Equal(IdentityRoles.Customer, profile.Value.Role);
        Assert.Null(profile.Value.Employee);
    }

    [Fact]
    public async Task A_rejected_password_saves_neither_the_user_nor_the_account()
    {
        var company = "Weak Password " + Guid.NewGuid().ToString("N");

        var result = await fixture.RegisterAsync(IdentityDatabaseFixture.NewEmail(), password: "short", company: company);

        Assert.Equal("Identity.PasswordRejected", result.Error.Code);
        Assert.False(await fixture.QueryAsync(db => db.CustomerAccounts.AnyAsync(a => a.CompanyName == company)));
    }

    [Fact]
    public async Task A_taken_email_in_another_case_is_refused_and_saves_no_account()
    {
        var email = IdentityDatabaseFixture.NewEmail("dup");
        await fixture.RegisterAsync(email);
        var company = "Second " + Guid.NewGuid().ToString("N");

        var second = await fixture.RegisterAsync(email.ToUpperInvariant(), company: company);

        Assert.Equal(IdentityErrors.EmailTaken(email.ToUpperInvariant()), second.Error);
        Assert.False(await fixture.QueryAsync(db => db.CustomerAccounts.AnyAsync(a => a.CompanyName == company)));
    }

    [Fact]
    public async Task Two_simultaneous_registrations_with_one_email_create_exactly_one_user()
    {
        var email = IdentityDatabaseFixture.NewEmail("race");

        var results = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(i => fixture.RegisterAsync(email, company: $"Racer {i}")));

        Assert.Single(results, result => result.IsSuccess);
        Assert.All(results.Where(result => result.IsFailure), result => Assert.Equal("Identity.EmailTaken", result.Error.Code));
        var normalized = email.ToUpperInvariant();
        Assert.Equal(1, await fixture.QueryAsync(db => db.Users.CountAsync(u => u.NormalizedEmail == normalized)));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_user_out_even_for_the_right_one()
    {
        var email = IdentityDatabaseFixture.NewEmail("lock");
        await fixture.RegisterAsync(email);

        var attempts = new List<Error>();
        for (var i = 0; i < 5; i++)
        {
            attempts.Add((await fixture.SignInAsync(email, "wrong password " + i)).Error);
        }

        // Each attempt ran in its own scope: the count only adds up if every failure was committed.
        Assert.All(attempts.Take(4), error => Assert.Equal(IdentityErrors.InvalidCredentials, error));
        Assert.Equal(IdentityErrors.LockedOut, attempts[4]);
        Assert.Equal(IdentityErrors.LockedOut, (await fixture.SignInAsync(email)).Error);
    }

    [Fact]
    public async Task A_successful_sign_in_resets_the_failure_count()
    {
        var email = IdentityDatabaseFixture.NewEmail("reset");
        await fixture.RegisterAsync(email);

        for (var i = 0; i < 4; i++)
        {
            await fixture.SignInAsync(email, "wrong password " + i);
        }

        Assert.True((await fixture.SignInAsync(email)).IsSuccess);
        Assert.Equal(0, await fixture.QueryAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.AccessFailedCount).SingleAsync()));
    }

    [Fact]
    public async Task A_suspended_account_cannot_sign_in_until_reactivated()
    {
        var email = IdentityDatabaseFixture.NewEmail("suspend");
        var registered = await fixture.RegisterAsync(email);

        await fixture.Runner.RunAsync<SuspendCustomerAccountHandler, Result>(handler =>
            handler.HandleAsync(new SuspendCustomerAccountCommand(registered.Value.CustomerId), CancellationToken.None));
        Assert.Equal(IdentityErrors.CustomerAccountSuspended, (await fixture.SignInAsync(email)).Error);

        await fixture.Runner.RunAsync<ReactivateCustomerAccountHandler, Result>(handler =>
            handler.HandleAsync(new ReactivateCustomerAccountCommand(registered.Value.CustomerId), CancellationToken.None));
        Assert.True((await fixture.SignInAsync(email)).IsSuccess);
    }

    [Fact]
    public async Task Employees_sign_in_with_their_role_and_lose_access_when_deactivated()
    {
        var adminEmail = IdentityDatabaseFixture.NewEmail("admin");
        var staffEmail = IdentityDatabaseFixture.NewEmail("staff");
        var adminId = (await fixture.CreateEmployeeAsync(adminEmail, IdentityRoles.Administrator)).Value;
        var staffId = (await fixture.CreateEmployeeAsync(staffEmail, IdentityRoles.WarehouseStaff)).Value;

        var signedIn = await fixture.SignInAsync(staffEmail);
        var claims = (await new JsonWebTokenHandler().ValidateTokenAsync(
            signedIn.Value.AccessToken, fixture.Jwt.CreateValidationParameters())).Claims;
        Assert.Equal(IdentityRoles.WarehouseStaff, claims[IdentityClaims.Role]);
        Assert.False(claims.ContainsKey(IdentityClaims.CustomerId));

        var employees = await fixture.Runner.RunAsync<ListEmployeesHandler, Result<IReadOnlyList<EmployeeSummary>>>(handler =>
            handler.HandleAsync(CancellationToken.None));
        var staff = Assert.Single(employees.Value, employee => employee.UserId == staffId);
        Assert.Equal(IdentityRoles.WarehouseStaff, staff.Role);
        Assert.Equal(staffEmail, staff.Email);

        await fixture.Runner.RunAsync<DeactivateEmployeeHandler, Result>(handler =>
            handler.HandleAsync(new DeactivateEmployeeCommand(adminId, staffId), CancellationToken.None));
        Assert.Equal(IdentityErrors.EmployeeDeactivated, (await fixture.SignInAsync(staffEmail)).Error);
        Assert.True((await fixture.SignInAsync(adminEmail)).IsSuccess);
    }

    [Fact]
    public async Task After_a_password_change_only_the_new_password_works()
    {
        var email = IdentityDatabaseFixture.NewEmail("change");
        var registered = await fixture.RegisterAsync(email);
        const string newPassword = "an entirely new passphrase";

        var changed = await fixture.Runner.RunAsync<ChangePasswordHandler, Result>(handler => handler.HandleAsync(
            new ChangePasswordCommand(registered.Value.UserId, IdentityDatabaseFixture.Password, newPassword),
            CancellationToken.None));

        Assert.True(changed.IsSuccess, changed.IsFailure ? changed.Error.Message : null);
        Assert.Equal(IdentityErrors.InvalidCredentials, (await fixture.SignInAsync(email)).Error);
        Assert.True((await fixture.SignInAsync(email, newPassword)).IsSuccess);
    }

    [Fact]
    public async Task Customer_accounts_can_be_searched_by_part_of_the_name()
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        await fixture.RegisterAsync(IdentityDatabaseFixture.NewEmail(), company: $"Beta {marker} Ltd");
        await fixture.RegisterAsync(IdentityDatabaseFixture.NewEmail(), company: $"Alpha {marker} Ltd");

        var page = await fixture.Runner.RunAsync<ListCustomerAccountsHandler, Result<StockFlow.BuildingBlocks.Application.Queries.PagedResult<CustomerAccountSummary>>>(
            handler => handler.HandleAsync(new ListCustomerAccountsQuery(marker), CancellationToken.None));

        Assert.Equal(2, page.Value.TotalCount);
        Assert.Equal([$"Alpha {marker} Ltd", $"Beta {marker} Ltd"], page.Value.Items.Select(item => item.CompanyName));
    }
}
