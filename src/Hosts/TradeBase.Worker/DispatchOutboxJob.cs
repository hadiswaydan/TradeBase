using TradeBase.BuildingBlocks.Infrastructure.Outbox;

namespace TradeBase.Worker;

/// <summary>
/// Delivers the outbox's integration events to their handlers (OB3). Every
/// <see cref="Interval"/> it asks the <see cref="OutboxDispatcher"/> to deliver one batch.
/// </summary>
/// <remarks>
/// One batch per tick, even when more is waiting. A message that failed is retried on a later
/// tick, never straight away, so its <see cref="OutboxMessage.MaxAttempts"/> tries are spread
/// over time instead of used up within a second (OB4).
/// </remarks>
internal sealed class DispatchOutboxJob(OutboxDispatcher dispatcher, ILogger<DispatchOutboxJob> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await dispatcher.DispatchPendingAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Keep the job alive: the next tick tries again.
                logger.LogError(exception, "Dispatching the outbox failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
