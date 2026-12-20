using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Application;
using StockFlow.BuildingBlocks.Application.IntegrationEvents;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.BuildingBlocks.Infrastructure.Persistence;
using StockFlow.SharedKernel.Domain;

namespace StockFlow.BuildingBlocks.Infrastructure;

public static class BuildingBlocksServiceCollectionExtensions
{
    /// <summary>
    /// Registers what every module relies on: the per-request database session, the unit of
    /// work and the outbox it writes to, the clock (F3) and the store settings. Hosts call this
    /// once, before adding modules.
    /// </summary>
    public static IServiceCollection AddStockFlowBuildingBlocks(
        this IServiceCollection services,
        string connectionString,
        string currencyCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new StoreSettings(new Currency(currencyCode)));
        services.AddScoped(_ => new DatabaseSession(connectionString));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddModuleDbContext<OutboxDbContext>(OutboxDbContext.Schema);
        services.AddScoped<OutboxWriter>();
        services.AddSingleton<UseCaseRunner>();
        return services;
    }

    /// <summary>
    /// Registers a module's DbContext on the scope's shared connection, with its migration
    /// history kept in the module's own schema.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services, string schema)
        where TContext : ModuleDbContext
    {
        services.AddDbContext<TContext>((provider, options) =>
            options.UseModuleConnection(provider.GetRequiredService<DatabaseSession>().Connection, schema));
        return services;
    }

    /// <summary>
    /// Registers, scoped, every class in <typeparamref name="T"/>'s assembly that implements
    /// <see cref="IIntegrationEventHandler{TEvent}"/>, once per event it handles. The same idea
    /// as FluentValidation's <c>AddValidatorsFromAssemblyContaining</c>. It also keeps the
    /// module's Infrastructure from naming other modules' events (README rule 3).
    /// </summary>
    public static IServiceCollection AddIntegrationEventHandlersFromAssemblyContaining<T>(this IServiceCollection services)
    {
        foreach (var type in typeof(T).Assembly.GetTypes())
        {
            if (!type.IsClass || type.IsAbstract)
            {
                continue;
            }

            foreach (var implemented in type.GetInterfaces())
            {
                var isHandler = implemented.IsGenericType
                    && implemented.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>);
                if (isHandler)
                {
                    services.AddScoped(implemented, type);
                }
            }
        }

        return services;
    }

    /// <summary>Shared by runtime registration and each module's design-time factory, so both configure EF identically.</summary>
    public static TBuilder UseModuleConnection<TBuilder>(
        this TBuilder options,
        DbConnection connection,
        string schema)
        where TBuilder : DbContextOptionsBuilder
    {
        ArgumentNullException.ThrowIfNull(options);
        options.UseSqlServer(connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", schema));
        return options;
    }
}
