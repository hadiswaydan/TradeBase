using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace StockFlow.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// One database connection per request (or per Worker job), shared by every module's
/// DbContext in that scope (F5). It also keeps track of which contexts were used, so the
/// <see cref="UnitOfWork"/> knows what to save.
/// </summary>
/// <remarks>
/// Sharing one connection is what makes a single local transaction possible. Separate
/// connections inside one transaction would need a distributed transaction, which the spec
/// rules out.
/// </remarks>
public sealed class DatabaseSession : IAsyncDisposable
{
    private readonly List<ModuleDbContext> _contexts = [];

    public DatabaseSession(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Connection = new SqlConnection(connectionString);
    }

    public DbConnection Connection { get; }

    /// <summary>The module contexts created in this scope, in creation order.</summary>
    public IReadOnlyList<ModuleDbContext> Contexts => _contexts;

    public ValueTask DisposeAsync() => Connection.DisposeAsync();

    /// <summary>Called by <see cref="ModuleDbContext"/>'s constructor.</summary>
    internal void Enlist(ModuleDbContext context)
    {
        if (!_contexts.Contains(context))
        {
            _contexts.Add(context);
        }
    }
}
