using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Infrastructure.Outbox;

namespace StockFlow.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Saves all module contexts of the current scope in one SQL Server transaction (F5).
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the transaction only wraps the writes.</b> Reads earlier in the use case run without
/// a transaction. That is safe because consistency is enforced when writing: unique indexes,
/// CHECK constraints, and row versions on the aggregates that need them (D1). Keeping the
/// transaction short means locks are held for milliseconds, not for the whole request.
/// </para>
/// <para>
/// <b>Why <c>SaveChangesAsync(false)</c>.</b> Normally EF marks changes as saved right after each
/// <c>SaveChanges</c>. With several contexts, the first could be marked saved and then the
/// transaction could fail on the second, leaving the first context believing its rows exist.
/// So every context saves without accepting, and changes are accepted only after the commit.
/// </para>
/// <para>
/// <b>Events go out with the changes.</b> Before saving, the aggregates' domain events become
/// outbox messages (OB2). The outbox is one more context on the same connection, so the
/// messages are committed or rolled back together with the changes they describe.
/// </para>
/// </remarks>
internal sealed partial class UnitOfWork(DatabaseSession session, OutboxWriter outbox) : IUnitOfWork
{
    // SQL Server error numbers for "duplicate key": 2601 is a unique index, 2627 a unique constraint.
    private const int DuplicateKeyInUniqueIndex = 2601;
    private const int DuplicateKeyInUniqueConstraint = 2627;

    // SQL Server chose this transaction as the victim of a deadlock and rolled it back.
    private const int DeadlockVictim = 1205;

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        outbox.StageEvents(session.Contexts);

        var connection = session.Connection;
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            // Disposing a transaction that was never committed rolls it back,
            // so every failure path below ends in a rollback without extra code.
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            try
            {
                foreach (var context in session.Contexts)
                {
                    await context.Database.UseTransactionAsync(transaction, cancellationToken);
                    await context.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                // A row version didn't match: someone else saved this row after we read it (D1).
                throw new ConcurrencyConflictException("The data was changed by another request.", exception);
            }
            catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: DeadlockVictim })
            {
                throw new ConcurrencyConflictException("The transaction was chosen as a deadlock victim.", exception);
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception, out var constraintName))
            {
                throw new UniqueConstraintViolationException(constraintName, exception);
            }
            finally
            {
                foreach (var context in session.Contexts)
                {
                    await context.Database.UseTransactionAsync(null, CancellationToken.None);
                }
            }

            foreach (var context in session.Contexts)
            {
                context.ChangeTracker.AcceptAllChanges();
            }
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception, [NotNullWhen(true)] out string? constraintName)
    {
        if (exception.InnerException is SqlException
            {
                Number: DuplicateKeyInUniqueIndex or DuplicateKeyInUniqueConstraint,
            } sqlException)
        {
            var match = ConstraintNamePattern().Match(sqlException.Message);
            constraintName = match.Success ? match.Groups[1].Value : string.Empty;
            return true;
        }

        constraintName = null;
        return false;
    }

    // SQL Server names the index in the message: "... with unique index 'IX_Products_Sku'."
    [GeneratedRegex("(?:unique index|constraint) '([^']+)'")]
    private static partial Regex ConstraintNamePattern();
}
