using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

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
    private readonly List<DbContext> _contexts = [];

    public DatabaseSession(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Connection = new SqlConnection(connectionString);
    }

    public DbConnection Connection { get; }

    /// <summary>The module contexts created in this scope, in creation order.</summary>
    public IReadOnlyList<DbContext> Contexts => _contexts;

    public ValueTask DisposeAsync() => Connection.DisposeAsync();

    /// <summary>
    /// Adds a context to the ones the unit of work saves. <see cref="ModuleDbContext"/>'s
    /// constructor calls it. A context that must derive from another base class, like Identity's
    /// (which derives from ASP.NET Core Identity's <c>IdentityDbContext</c>), calls it itself.
    /// </summary>
    public void Enlist(DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!_contexts.Contains(context))
        {
            _contexts.Add(context);
        }
    }
}
