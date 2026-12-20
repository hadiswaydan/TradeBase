namespace TradeBase.BuildingBlocks.Application.Persistence;

/// <summary>
/// Saves every change made in the current request, across all modules, in one database
/// transaction (F5). The use case that starts a business operation calls it once, at the end.
/// </summary>
/// <remarks>
/// Repositories and contract implementations only <em>stage</em> changes; nothing reaches the
/// database until this is called. That is why Inventory's ReserveStock can join the checkout's
/// transaction: it stages its changes, and Orders commits everything together.
/// </remarks>
public interface IUnitOfWork
{
    /// <exception cref="UniqueConstraintViolationException">A unique index rejected a row.</exception>
    Task CommitAsync(CancellationToken cancellationToken);
}
