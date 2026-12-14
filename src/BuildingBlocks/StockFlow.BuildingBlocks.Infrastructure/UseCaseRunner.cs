using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Application.Persistence;

namespace StockFlow.BuildingBlocks.Infrastructure;

/// <summary>
/// Runs a use case in its own DI scope and, after a concurrency conflict, runs it again from
/// the start in a <em>new</em> scope (F5). Hosts (API endpoints, Worker jobs) call use cases
/// through this; use cases themselves know nothing about retries.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a new scope.</b> After a conflict, every DbContext in the scope holds stale data and
/// half-applied changes. Retrying with those would act on numbers that are no longer true. A new
/// scope means new contexts, so the second attempt reads the current state of the database.
/// </para>
/// <para>
/// <b>Why only <see cref="ConcurrencyConflictException"/>.</b> It is the one failure where
/// trying again can give a different, correct answer. Business failures come back as results
/// and are returned unchanged; every other exception is a real error.
/// </para>
/// </remarks>
public sealed class UseCaseRunner(IServiceScopeFactory scopes)
{
    public const int MaxAttempts = 3;

    /// <summary>Resolves <typeparamref name="THandler"/> in a fresh scope per attempt and runs <paramref name="useCase"/>.</summary>
    public Task<TResult> RunAsync<THandler, TResult>(Func<THandler, Task<TResult>> useCase)
        where THandler : notnull =>
        RunAsync(services => useCase(services.GetRequiredService<THandler>()));

    /// <summary>
    /// For work that needs several services from the same scope, such as a use case and the
    /// unit of work. After <see cref="MaxAttempts"/> conflicts the exception is let through;
    /// the API will report it as 409 Conflict.
    /// </summary>
    public async Task<TResult> RunAsync<TResult>(Func<IServiceProvider, Task<TResult>> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        for (var attempt = 1; ; attempt++)
        {
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                return await work(scope.ServiceProvider);
            }
            catch (ConcurrencyConflictException) when (attempt < MaxAttempts)
            {
                // Fall through: the scope is disposed and the loop starts a fresh one.
            }
        }
    }
}
