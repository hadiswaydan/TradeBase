using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Identity.Application.Customers;
using TradeBase.Identity.Application.Employees;
using TradeBase.Identity.Application.SignIn;
using TradeBase.Identity.Infrastructure;
using TradeBase.Identity.Infrastructure.Persistence;
using TradeBase.Identity.Infrastructure.Tokens;
using TradeBase.SharedKernel.Results;

namespace TradeBase.IntegrationTests.Identity;

/// <summary>
/// A throwaway database with only Identity's schema, wired like the API wires it: real
/// ASP.NET Core Identity, real password hashing, real JWTs.
/// </summary>
public sealed class IdentityDatabaseFixture : IAsyncLifetime
{
    public const string Password = "correct horse battery";

    private ServiceProvider? _services;

    public ServiceProvider Services => _services ?? throw new InvalidOperationException("Fixture not initialized.");

    public UseCaseRunner Runner => Services.GetRequiredService<UseCaseRunner>();

    /// <summary>A random key per run: test tokens are worthless anywhere else.</summary>
    public JwtSettings Jwt { get; } = new()
    {
        Issuer = "TradeBase.Tests",
        Audience = "TradeBase.Tests",
        SigningKey = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Convert.ToBase64String(Guid.NewGuid().ToByteArray()),
        AccessTokenMinutes = 5,
    };

    public async Task InitializeAsync()
    {
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database=TradeBase_Tests_{Guid.NewGuid():N};" +
            "Trusted_Connection=True;TrustServerCertificate=True";

        var services = new ServiceCollection();

        // The hosts add logging themselves; UserManager needs it.
        services.AddLogging();
        services.AddTradeBaseBuildingBlocks(connectionString, "EUR");
        services.AddIdentityModule(Jwt);
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_services is null)
        {
            return;
        }

        await using (var scope = _services.CreateAsyncScope())
        {
            SqlConnection.ClearAllPools();
            await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database.EnsureDeletedAsync();
        }

        await _services.DisposeAsync();
    }

    /// <summary>A unique email per test, so tests sharing the database don't collide.</summary>
    public static string NewEmail(string prefix = "user") => $"{prefix}.{Guid.NewGuid():N}@tradebase.test";

    public Task<Result<RegisterCustomerResponse>> RegisterAsync(string email, string password = Password, string company = "Acme Ltd") =>
        Runner.RunAsync<RegisterCustomerHandler, Result<RegisterCustomerResponse>>(handler =>
            handler.HandleAsync(new RegisterCustomerCommand(email, password, company), CancellationToken.None));

    public Task<Result<SignInResponse>> SignInAsync(string email, string password = Password) =>
        Runner.RunAsync<SignInHandler, Result<SignInResponse>>(handler =>
            handler.HandleAsync(new SignInCommand(email, password), CancellationToken.None));

    public Task<Result<Guid>> CreateEmployeeAsync(string email, string role) =>
        Runner.RunAsync<CreateEmployeeHandler, Result<Guid>>(handler =>
            handler.HandleAsync(new CreateEmployeeCommand(email, Password, "Employee " + email, role), CancellationToken.None));

    /// <summary>Reads straight from the tables, to check what was (or wasn't) saved.</summary>
    public async Task<T> QueryAsync<T>(Func<IdentityModuleDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>());
    }
}
