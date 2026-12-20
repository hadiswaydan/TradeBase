using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.SharedKernel.IntegrationEvents;

namespace StockFlow.IntegrationTests.Outbox;

/// <summary>Reads back what the outbox holds, for tests that check which events a commit wrote.</summary>
internal static class OutboxContents
{
    /// <summary>
    /// Every integration event in the outbox whose JSON mentions <paramref name="id"/> (an
    /// order's or a customer's ID), oldest first. Tests share a database, so a test looks only
    /// at events about the IDs it created.
    /// </summary>
    public static async Task<List<IIntegrationEvent>> EventsMentioningAsync(IServiceProvider services, Guid id)
    {
        await using var scope = services.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();

        // JSON writes a Guid the way Guid.ToString() does: lower case, with dashes.
        var text = id.ToString();
        var messages = await outbox.Messages
            .AsNoTracking()
            .Where(message => message.Content.Contains(text))
            .OrderBy(message => message.OccurredAt)
            .ToListAsync();

        var events = new List<IIntegrationEvent>();
        foreach (var message in messages)
        {
            events.Add(message.ReadEvent());
        }

        return events;
    }
}
