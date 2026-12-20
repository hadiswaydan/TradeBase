using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.Catalog.Infrastructure.Persistence;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Application.Employees;
using StockFlow.Identity.Contracts;
using StockFlow.Identity.Infrastructure.Persistence;
using StockFlow.Inventory.Infrastructure.Persistence;
using StockFlow.Notifications.Infrastructure.Persistence;
using StockFlow.Orders.Infrastructure.Persistence;
using StockFlow.Fulfillment.Infrastructure.Persistence;
using StockFlow.Payments.Infrastructure.Persistence;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Startup;

/// <summary>
/// Gets the database ready when the API starts (A5). Both steps are switched on by
/// configuration, so a production deployment can leave them off and migrate separately.
/// </summary>
public static class DatabaseSetup
{
    /// <summary>Set to <c>true</c> in appsettings.Development.json.</summary>
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    /// <summary>Email, Password and FullName, kept in user secrets like the signing key.</summary>
    public const string FirstAdministratorSection = "Identity:FirstAdministrator";

    public static async Task PrepareDatabaseAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Configuration.GetValue<bool>(MigrateOnStartupKey))
        {
            await MigrateAsync(app.Services);
        }

        var admin = app.Configuration.GetSection(FirstAdministratorSection);
        if (admin.Exists())
        {
            await EnsureFirstAdministratorAsync(app.Services, admin["Email"], admin["Password"], admin["FullName"]);
        }
    }

    /// <summary>
    /// Applies every module's migrations, and the outbox's. Each keeps its own migration history
    /// in its own schema, so the order doesn't matter; it follows the dependency order to read well.
    /// </summary>
    private static async Task MigrateAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<PaymentsDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<FulfillmentDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();
    }

    /// <summary>
    /// Only an administrator can create employees, so the first administrator has to come from
    /// somewhere else: here. Does nothing if a user with that email already exists, so it is safe
    /// on every start.
    /// </summary>
    private static async Task EnsureFirstAdministratorAsync(IServiceProvider services, string? email, string? password, string? fullName)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(fullName))
        {
            throw new InvalidOperationException(
                $"'{FirstAdministratorSection}' needs Email, Password and FullName. See README, section 8.");
        }

        var runner = services.GetRequiredService<UseCaseRunner>();

        var existing = await runner.RunAsync<IUserAccounts, UserInfo?>(
            users => users.FindByEmailAsync(email, CancellationToken.None));
        if (existing is not null)
        {
            return;
        }

        // Through the normal use case, so the same rules apply as for any other employee.
        var command = new CreateEmployeeCommand(email, password, fullName, IdentityRoles.Administrator);
        var created = await runner.RunAsync<CreateEmployeeHandler, Result<Guid>>(
            handler => handler.HandleAsync(command, CancellationToken.None));
        if (created.IsFailure)
        {
            throw new InvalidOperationException($"The first administrator could not be created: {created.Error.Message}");
        }
    }
}
