using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Orders.Application.Orders;
using StockFlow.Orders.Application.Queries;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Worker;

/// <summary>
/// Expires orders whose 15-minute payment deadline has passed, and releases their stock (D3).
/// Every <see cref="Interval"/> it asks for the overdue orders, then expires each one in its own
/// scope and transaction, through the <see cref="UseCaseRunner"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>One order per transaction.</b> A failure on one order (or a concurrency conflict with a
/// payment arriving at the same moment) affects only that order.
/// </para>
/// <para>
/// <b>Running late is safe.</b> If the Worker is down for an hour, no customer can pay an
/// overdue order meanwhile: <c>Order.Confirm</c> checks the deadline itself. Stock just stays
/// reserved a little longer, until the Worker catches up.
/// </para>
/// </remarks>
internal sealed class ExpireOverdueOrdersJob(UseCaseRunner runner, ILogger<ExpireOverdueOrdersJob> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    private const int BatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await ExpireBatchAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Keep the job alive: the next tick tries again.
                logger.LogError(exception, "Expiring overdue orders failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ExpireBatchAsync(CancellationToken cancellationToken)
    {
        var overdue = await runner.RunAsync<ListOverdueOrdersHandler, IReadOnlyList<Guid>>(
            handler => handler.HandleAsync(BatchSize, cancellationToken));

        foreach (var orderId in overdue)
        {
            try
            {
                var result = await runner.RunAsync<ExpireOrderHandler, Result<bool>>(
                    handler => handler.HandleAsync(orderId, cancellationToken));

                if (result.IsFailure)
                {
                    logger.LogWarning("Order {OrderId} could not be expired: {Error}", orderId, result.Error.Message);
                }
                else if (result.Value)
                {
                    logger.LogInformation("Order {OrderId} expired and its stock was released.", orderId);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Expiring order {OrderId} failed.", orderId);
            }
        }
    }
}
