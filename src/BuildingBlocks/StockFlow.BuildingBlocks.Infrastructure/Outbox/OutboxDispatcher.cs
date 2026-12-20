using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StockFlow.BuildingBlocks.Application.IntegrationEvents;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.SharedKernel.IntegrationEvents;

namespace StockFlow.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// Delivers waiting outbox messages to the handlers registered for them (OB3). The Worker calls
/// it on a timer; tests call it directly.
/// </summary>
/// <remarks>
/// <para>
/// <b>One message, one scope, one transaction.</b> The handlers run, then the message is marked
/// processed, then the unit of work commits both: whatever a handler staged in the database is
/// saved if and only if the message is marked done.
/// </para>
/// <para>
/// <b>A failure affects only its own message.</b> Its changes are thrown away with its scope,
/// and a fresh scope records the attempt. It is tried again on the next run, up to
/// <see cref="OutboxMessage.MaxAttempts"/> times (OB4). The messages after it don't wait.
/// </para>
/// </remarks>
public sealed class OutboxDispatcher(UseCaseRunner runner, TimeProvider clock, ILogger<OutboxDispatcher> logger)
{
    public const int BatchSize = 50;

    private static readonly MethodInfo CallHandlersOfTypeMethod =
        typeof(OutboxDispatcher).GetMethod(nameof(CallHandlersOfTypeAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>
    /// Delivers up to <see cref="BatchSize"/> waiting messages, oldest first. Returns how many it
    /// tried.
    /// </summary>
    public async Task<int> DispatchPendingAsync(CancellationToken cancellationToken)
    {
        var pending = await runner.RunAsync(services => ListPendingAsync(services, cancellationToken));

        foreach (var messageId in pending)
        {
            try
            {
                await runner.RunAsync(services => DeliverAsync(services, messageId, cancellationToken));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                await runner.RunAsync(services => RecordFailureAsync(services, messageId, exception, cancellationToken));
            }
        }

        return pending.Count;
    }

    private static async Task<List<Guid>> ListPendingAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var outbox = services.GetRequiredService<OutboxDbContext>();

        return await outbox.Messages
            .AsNoTracking()
            .Where(message => message.ProcessedAt == null && message.Attempts < OutboxMessage.MaxAttempts)
            .OrderBy(message => message.OccurredAt)
            .ThenBy(message => message.Id)
            .Select(message => message.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> DeliverAsync(IServiceProvider services, Guid messageId, CancellationToken cancellationToken)
    {
        var outbox = services.GetRequiredService<OutboxDbContext>();
        var message = await outbox.Messages.SingleOrDefaultAsync(m => m.Id == messageId, cancellationToken);
        if (message is null || message.ProcessedAt is not null)
        {
            // Another Worker delivered it after this one listed it.
            return false;
        }

        var integrationEvent = message.ReadEvent();
        await CallHandlersAsync(services, integrationEvent, cancellationToken);

        message.MarkProcessed(clock.GetUtcNow());
        await services.GetRequiredService<IUnitOfWork>().CommitAsync(cancellationToken);
        return true;
    }

    private async Task<bool> RecordFailureAsync(
        IServiceProvider services,
        Guid messageId,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var outbox = services.GetRequiredService<OutboxDbContext>();
        var message = await outbox.Messages.SingleOrDefaultAsync(m => m.Id == messageId, cancellationToken);
        if (message is null || message.ProcessedAt is not null)
        {
            return false;
        }

        message.RecordFailure($"{exception.GetType().Name}: {exception.Message}");
        await services.GetRequiredService<IUnitOfWork>().CommitAsync(cancellationToken);

        if (message.Attempts >= OutboxMessage.MaxAttempts)
        {
            logger.LogError(
                exception,
                "Outbox message {MessageId} ({Type}) failed {Attempts} times and will not be tried again.",
                message.Id,
                message.Type,
                message.Attempts);
        }
        else
        {
            logger.LogWarning(
                exception,
                "Outbox message {MessageId} ({Type}) failed; it will be tried again.",
                message.Id,
                message.Type);
        }

        return true;
    }

    /// <summary>
    /// Handlers are registered as <c>IIntegrationEventHandler&lt;OrderPlacedIntegrationEvent&gt;</c>,
    /// but the event's type is only known at run time, from the message. So this one step uses
    /// reflection: it calls <see cref="CallHandlersOfTypeAsync{TEvent}"/> with <c>TEvent</c> set
    /// to the event's real type. Everything from there on is ordinary code.
    /// </summary>
    private static Task CallHandlersAsync(
        IServiceProvider services,
        IIntegrationEvent integrationEvent,
        CancellationToken cancellationToken)
    {
        var method = CallHandlersOfTypeMethod.MakeGenericMethod(integrationEvent.GetType());
        return (Task)method.Invoke(null, [services, integrationEvent, cancellationToken])!;
    }

    /// <summary>
    /// Calls every handler registered for <typeparamref name="TEvent"/>, one after the other.
    /// No handler is fine: the message is still marked processed.
    /// </summary>
    private static async Task CallHandlersOfTypeAsync<TEvent>(
        IServiceProvider services,
        TEvent integrationEvent,
        CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        foreach (var handler in services.GetServices<IIntegrationEventHandler<TEvent>>())
        {
            await handler.HandleAsync(integrationEvent, cancellationToken);
        }
    }
}
