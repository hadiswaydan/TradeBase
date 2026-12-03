namespace StockFlow.SharedKernel.Domain;

/// <summary>
/// Something meaningful that happened inside a module, named in the past tense
/// (<c>OrderConfirmed</c>). Domain events never leave their module; other modules see
/// integration events from the module's Contracts project instead (F4).
/// </summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
