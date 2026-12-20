using System.Collections.Concurrent;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Application.IntegrationEvents;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.SharedKernel.IntegrationEvents;

namespace StockFlow.IntegrationTests.Outbox;

/// <summary>
/// A throwaway database with only the outbox, and two handlers for a test event. No module is
/// needed: the dispatcher doesn't care who wrote a message or who handles it.
/// </summary>
public sealed class OutboxDatabaseFixture : IAsyncLifetime
{
    private ServiceProvider? _services;

    public ServiceProvider Services => _services ?? throw new InvalidOperationException("Fixture not initialized.");

    public OutboxDispatcher Dispatcher => Services.GetRequiredService<OutboxDispatcher>();

    public Deliveries Deliveries => Services.GetRequiredService<Deliveries>();

    public async Task InitializeAsync()
    {
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database=StockFlow_Tests_{Guid.NewGuid():N};" +
            "Trusted_Connection=True;TrustServerCertificate=True";

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddStockFlowBuildingBlocks(connectionString, "EUR");

        // As the Worker registers it.
        services.AddSingleton<OutboxDispatcher>();

        services.AddSingleton<Deliveries>();
        services.AddScoped<IIntegrationEventHandler<SomethingHappened>, FirstHandler>();
        services.AddScoped<IIntegrationEventHandler<SomethingHappened>, SecondHandler>();
        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Database.MigrateAsync();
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
            await scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Database.EnsureDeletedAsync();
        }

        await _services.DisposeAsync();
    }

    /// <summary>Writes the event to the outbox and commits, as a module's use case would. Returns the message's ID.</summary>
    public async Task<Guid> WriteAsync(IIntegrationEvent integrationEvent)
    {
        await using var scope = Services.CreateAsyncScope();
        var message = OutboxMessage.From(integrationEvent);
        scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Messages.Add(message);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
        return message.Id;
    }

    public async Task<OutboxMessage> FindAsync(Guid messageId)
    {
        await using var scope = Services.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();
        return await outbox.Messages.AsNoTracking().SingleAsync(message => message.Id == messageId);
    }

    /// <summary>
    /// How many messages hold the event with this <see cref="SomethingHappened.Id"/>. Not just
    /// "mention it": the event that asked for a follow-up mentions the follow-up's ID too.
    /// </summary>
    public async Task<int> CountMessagesOfEventAsync(Guid eventId)
    {
        var count = 0;
        foreach (var integrationEvent in await OutboxContents.EventsMentioningAsync(Services, eventId))
        {
            if (integrationEvent is SomethingHappened happened && happened.Id == eventId)
            {
                count++;
            }
        }

        return count;
    }
}

/// <summary>What the handlers do with the event. The first handler always runs first.</summary>
public enum Behavior
{
    Succeed,

    /// <summary>The first handler fails every time.</summary>
    AlwaysFail,

    /// <summary>The second handler fails on its first delivery, after the first one succeeded.</summary>
    SecondFailsTheFirstTime,

    /// <summary>The first handler writes a follow-up event to the outbox: a database change.</summary>
    WriteFollowUp,

    /// <summary>The first handler writes a follow-up event, then fails.</summary>
    WriteFollowUpThenFail,
}

/// <param name="FollowUpId">For the WriteFollowUp behaviors: the ID of the event to write.</param>
public sealed record SomethingHappened(Guid Id, Behavior Behavior, Guid FollowUpId, DateTimeOffset OccurredAt)
    : IIntegrationEvent
{
    public static SomethingHappened Now(Behavior behavior) =>
        new(Guid.NewGuid(), behavior, Guid.NewGuid(), TimeProvider.System.GetUtcNow());
}

/// <summary>Every delivery, by handler, so tests can count them.</summary>
public sealed class Deliveries
{
    private readonly ConcurrentQueue<(string Handler, Guid EventId)> _deliveries = new();

    public void Record(string handler, Guid eventId) => _deliveries.Enqueue((handler, eventId));

    public int Count(string handler, Guid eventId)
    {
        var count = 0;
        foreach (var delivery in _deliveries)
        {
            if (delivery.Handler == handler && delivery.EventId == eventId)
            {
                count++;
            }
        }

        return count;
    }
}

internal sealed class FirstHandler(Deliveries deliveries, OutboxDbContext outbox)
    : IIntegrationEventHandler<SomethingHappened>
{
    public Task HandleAsync(SomethingHappened integrationEvent, CancellationToken cancellationToken)
    {
        deliveries.Record(nameof(FirstHandler), integrationEvent.Id);

        if (integrationEvent.Behavior is Behavior.WriteFollowUp or Behavior.WriteFollowUpThenFail)
        {
            var followUp = new SomethingHappened(integrationEvent.FollowUpId, Behavior.Succeed, Guid.NewGuid(), integrationEvent.OccurredAt);
            outbox.Messages.Add(OutboxMessage.From(followUp));
        }

        if (integrationEvent.Behavior is Behavior.AlwaysFail or Behavior.WriteFollowUpThenFail)
        {
            throw new InvalidOperationException("The test handler failed on purpose.");
        }

        return Task.CompletedTask;
    }
}

internal sealed class SecondHandler(Deliveries deliveries) : IIntegrationEventHandler<SomethingHappened>
{
    public Task HandleAsync(SomethingHappened integrationEvent, CancellationToken cancellationToken)
    {
        deliveries.Record(nameof(SecondHandler), integrationEvent.Id);

        var firstDelivery = deliveries.Count(nameof(SecondHandler), integrationEvent.Id) == 1;
        if (integrationEvent.Behavior == Behavior.SecondFailsTheFirstTime && firstDelivery)
        {
            throw new InvalidOperationException("The test handler failed on purpose.");
        }

        return Task.CompletedTask;
    }
}
