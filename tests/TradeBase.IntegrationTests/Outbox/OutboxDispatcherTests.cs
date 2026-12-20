using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure.Outbox;

namespace TradeBase.IntegrationTests.Outbox;

/// <summary>
/// Delivering outbox messages through real SQL Server (OB3, OB4). Tests share one database, so
/// a run may also deliver another test's leftover messages; each test checks only its own.
/// </summary>
public class OutboxDispatcherTests(OutboxDatabaseFixture outbox) : IClassFixture<OutboxDatabaseFixture>
{
    [Fact]
    public async Task AMessage_GoesToEveryHandler_AndIsMarkedProcessed_SoItIsDeliveredOnce()
    {
        var integrationEvent = SomethingHappened.Now(Behavior.Succeed);
        var messageId = await outbox.WriteAsync(integrationEvent);

        await outbox.Dispatcher.DispatchPendingAsync(CancellationToken.None);
        await outbox.Dispatcher.DispatchPendingAsync(CancellationToken.None);

        Assert.Equal(1, outbox.Deliveries.Count(nameof(FirstHandler), integrationEvent.Id));
        Assert.Equal(1, outbox.Deliveries.Count(nameof(SecondHandler), integrationEvent.Id));
        var message = await outbox.FindAsync(messageId);
        Assert.NotNull(message.ProcessedAt);
        Assert.Equal(0, message.Attempts);
    }

    [Fact]
    public async Task AFailedDelivery_IsRecorded_AndTriedAgain_OnTheNextRun()
    {
        var integrationEvent = SomethingHappened.Now(Behavior.SecondFailsTheFirstTime);
        var messageId = await outbox.WriteAsync(integrationEvent);

        await outbox.Dispatcher.DispatchPendingAsync(CancellationToken.None);

        var failed = await outbox.FindAsync(messageId);
        Assert.Null(failed.ProcessedAt);
        Assert.Equal(1, failed.Attempts);
        Assert.Equal("InvalidOperationException: The test handler failed on purpose.", failed.LastError);

        await outbox.Dispatcher.DispatchPendingAsync(CancellationToken.None);

        Assert.NotNull((await outbox.FindAsync(messageId)).ProcessedAt);

        // At least once: the retry goes to every handler again, including the first one, which
        // had already succeeded. That's why handlers must cope with repeats.
        Assert.Equal(2, outbox.Deliveries.Count(nameof(FirstHandler), integrationEvent.Id));
        Assert.Equal(2, outbox.Deliveries.Count(nameof(SecondHandler), integrationEvent.Id));
    }

    [Fact]
    public async Task AMessage_ThatKeepsFailing_IsGivenUp_AfterMaxAttempts()
    {
        var integrationEvent = SomethingHappened.Now(Behavior.AlwaysFail);
        var messageId = await outbox.WriteAsync(integrationEvent);

        for (var run = 0; run < OutboxMessage.MaxAttempts + 2; run++)
        {
            await outbox.Dispatcher.DispatchPendingAsync(CancellationToken.None);
        }

        var message = await outbox.FindAsync(messageId);
        Assert.Null(message.ProcessedAt);
        Assert.Equal(OutboxMessage.MaxAttempts, message.Attempts);
        Assert.Equal(OutboxMessage.MaxAttempts, outbox.Deliveries.Count(nameof(FirstHandler), integrationEvent.Id));
    }

    [Fact]
    public async Task AHandlersDatabaseChanges_AreSavedWithTheMessage()
    {
        var integrationEvent = SomethingHappened.Now(Behavior.WriteFollowUp);
        await outbox.WriteAsync(integrationEvent);

        await outbox.Dispatcher.DispatchPendingAsync(CancellationToken.None);

        Assert.Equal(1, await outbox.CountMessagesOfEventAsync(integrationEvent.FollowUpId));
    }

    [Fact]
    public async Task AFailedHandlersDatabaseChanges_AreThrownAway()
    {
        var integrationEvent = SomethingHappened.Now(Behavior.WriteFollowUpThenFail);
        var messageId = await outbox.WriteAsync(integrationEvent);

        await outbox.Dispatcher.DispatchPendingAsync(CancellationToken.None);

        Assert.Equal(1, (await outbox.FindAsync(messageId)).Attempts);
        Assert.Equal(0, await outbox.CountMessagesOfEventAsync(integrationEvent.FollowUpId));
    }

    [Fact]
    public async Task AMessageWhoseEventTypeNoLongerExists_IsAFailure_NotACrash()
    {
        var messageId = await outbox.WriteAsync(SomethingHappened.Now(Behavior.Succeed));
        await using (var scope = outbox.Services.CreateAsyncScope())
        {
            // As if the event's class had been renamed since the message was written (OB5).
            await scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Messages
                .Where(message => message.Id == messageId)
                .ExecuteUpdateAsync(set => set.SetProperty(message => message.Type, "TradeBase.Gone, TradeBase.Nowhere"));
        }

        await outbox.Dispatcher.DispatchPendingAsync(CancellationToken.None);

        var message = await outbox.FindAsync(messageId);
        Assert.Null(message.ProcessedAt);
        Assert.Equal(1, message.Attempts);
        Assert.Contains("TradeBase.Gone", message.LastError, StringComparison.Ordinal);
    }
}
