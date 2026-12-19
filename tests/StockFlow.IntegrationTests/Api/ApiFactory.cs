using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Api.Startup;
using StockFlow.Catalog.Infrastructure.Persistence;
using StockFlow.Identity.Application.Customers;
using StockFlow.Identity.Application.SignIn;

namespace StockFlow.IntegrationTests.Api;

/// <summary>
/// The whole API, started in memory exactly as <c>Program.cs</c> builds it, against a throwaway
/// database. Startup applies the migrations and creates the first administrator (A5), the same
/// way a developer's machine does.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "correct horse battery";

    public const string AdminEmail = "admin@stockflow.test";

    private static int _nextPriority;

    private readonly string _connectionString =
        $"Server=(localdb)\\MSSQLLocalDB;Database=StockFlow_Tests_{Guid.NewGuid():N};" +
        "Trusted_Connection=True;TrustServerCertificate=True";

    /// <summary>Warehouse priorities must be unique, and the tests share one database.</summary>
    public static int NextPriority() => Interlocked.Increment(ref _nextPriority);

    /// <summary>A unique suffix for emails, SKUs, codes and names, so tests never collide.</summary>
    public static string Unique() => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not "Development": that would load the developer's own user secrets.
        builder.UseEnvironment("Testing");

        builder.UseSetting("ConnectionStrings:StockFlow", _connectionString);
        builder.UseSetting(DatabaseSetup.MigrateOnStartupKey, "true");

        // A random key per run: test tokens are worthless anywhere else.
        builder.UseSetting("Identity:Jwt:SigningKey", Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"));

        builder.UseSetting(DatabaseSetup.FirstAdministratorSection + ":Email", AdminEmail);
        builder.UseSetting(DatabaseSetup.FirstAdministratorSection + ":Password", Password);
        builder.UseSetting(DatabaseSetup.FirstAdministratorSection + ":FullName", "Test Administrator");
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            SqlConnection.ClearAllPools();

            // Any module's context will do: dropping the database drops every schema.
            await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.EnsureDeletedAsync();
        }

        await DisposeAsync();
    }

    /// <summary>A client with no token: an anonymous visitor.</summary>
    public HttpClient Anonymous() => CreateClient();

    /// <summary>Signs in and returns a client that sends the access token on every request.</summary>
    public async Task<HttpClient> SignedInAsync(string email, string password = Password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/account/sign-in", new SignInCommand(email, password));
        response.EnsureSuccessStatusCode();

        var token = await response.Content.ReadFromJsonAsync<SignInResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    public Task<HttpClient> AdministratorAsync() => SignedInAsync(AdminEmail);

    /// <summary>Registers a new customer business and returns a client signed in as its user.</summary>
    public async Task<HttpClient> NewCustomerAsync()
    {
        var email = $"customer.{Unique()}@stockflow.test".ToLowerInvariant();
        var command = new RegisterCustomerCommand(email, Password, "Customer " + Unique());
        var response = await Anonymous().PostAsJsonAsync("/api/account/register", command);
        response.EnsureSuccessStatusCode();

        return await SignedInAsync(email);
    }

    /// <summary>The <c>code</c> field of a ProblemDetails response: what clients rely on.</summary>
    public static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (!body.RootElement.TryGetProperty("code", out var code))
        {
            return null;
        }

        return code.GetString();
    }
}
