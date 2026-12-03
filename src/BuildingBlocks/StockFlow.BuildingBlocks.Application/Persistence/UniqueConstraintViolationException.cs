namespace StockFlow.BuildingBlocks.Application.Persistence;

/// <summary>
/// A unique index rejected a row: two requests raced past the application's own uniqueness
/// check (D6). Infrastructure translates the database error into this, so the application layer
/// can react without knowing anything about SQL Server.
/// </summary>
/// <remarks>
/// Use cases catch it for the index they care about and return the <em>same</em> error as their
/// own check would have, so the client can't tell which of the two caught the duplicate.
/// </remarks>
public sealed class UniqueConstraintViolationException : Exception
{
    public UniqueConstraintViolationException(string constraintName, Exception innerException)
        : base($"Unique constraint '{constraintName}' was violated.", innerException)
    {
        ConstraintName = constraintName;
    }

    /// <summary>The name of the index or constraint, as configured in Infrastructure.</summary>
    public string ConstraintName { get; }
}
