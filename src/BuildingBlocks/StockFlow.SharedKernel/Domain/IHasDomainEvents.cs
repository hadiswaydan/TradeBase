namespace StockFlow.SharedKernel.Domain;

/// <summary>
/// Anything that records domain events: every <see cref="AggregateRoot{TId}"/>. It exists so the
/// unit of work can find the events of every aggregate it saves without knowing their ID types.
/// </summary>
public interface IHasDomainEvents
{
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
