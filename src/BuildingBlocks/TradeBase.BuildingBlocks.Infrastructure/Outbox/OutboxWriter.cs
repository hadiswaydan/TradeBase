using Microsoft.EntityFrameworkCore;
using TradeBase.SharedKernel.Domain;

namespace TradeBase.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// Turns the domain events of every aggregate a scope is about to save into outbox messages
/// (OB2). The unit of work calls it just before saving, so the messages are part of the commit.
/// </summary>
internal sealed class OutboxWriter(OutboxDbContext outbox, IEnumerable<IIntegrationEventMapper> mappers)
{
    /// <summary>Stages one message per integration event and clears the aggregates' events.</summary>
    public void StageEvents(IReadOnlyList<DbContext> contexts)
    {
        foreach (var context in contexts)
        {
            foreach (var entry in context.ChangeTracker.Entries<IHasDomainEvents>())
            {
                var aggregate = entry.Entity;
                foreach (var domainEvent in aggregate.DomainEvents)
                {
                    StageEvent(domainEvent);
                }

                // Cleared now, so a second commit in the same scope can't write them twice.
                aggregate.ClearDomainEvents();
            }
        }
    }

    private void StageEvent(IDomainEvent domainEvent)
    {
        foreach (var mapper in mappers)
        {
            var integrationEvent = mapper.Map(domainEvent);
            if (integrationEvent is not null)
            {
                outbox.Messages.Add(OutboxMessage.From(integrationEvent));
            }
        }
    }
}
