using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.IntegrationEvents;

namespace StockFlow.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// One per module: decides which of its domain events other modules hear about, and in what
/// shape (F4, OB2). The unit of work asks every mapper about every domain event it saves.
/// </summary>
public interface IIntegrationEventMapper
{
    /// <summary>
    /// The integration event to write to the outbox, or null if the event belongs to another
    /// module or stays inside this one.
    /// </summary>
    IIntegrationEvent? Map(IDomainEvent domainEvent);
}
