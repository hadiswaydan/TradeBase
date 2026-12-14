namespace StockFlow.BuildingBlocks.Application.Persistence;

/// <summary>
/// Another request changed the same data between our read and our commit (D1), or SQL Server
/// chose this transaction as a deadlock victim. Nothing was saved.
/// </summary>
/// <remarks>
/// <para>
/// The right reaction is almost never inside the use case: its loaded data is stale. The
/// <c>UseCaseRunner</c> catches this, throws the whole scope away, and runs the use case again
/// from the start with fresh data (F5).
/// </para>
/// <para>
/// A use case may also throw it itself, to ask for that retry. Receive stock does this when two
/// requests try to open the same balance at once.
/// </para>
/// </remarks>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
