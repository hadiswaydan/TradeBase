using Microsoft.EntityFrameworkCore;

namespace StockFlow.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Base class for each module's DbContext (F5). A module maps only its own tables, in its own
/// schema, with its own migrations, so it can't query another module's data even by accident.
/// </summary>
/// <remarks>
/// The constructor registers the context with the scope's <see cref="DatabaseSession"/>. That
/// way the unit of work saves exactly the contexts a request actually used, without any module
/// having to register itself anywhere.
/// </remarks>
public abstract class ModuleDbContext : DbContext
{
    protected ModuleDbContext(DbContextOptions options, DatabaseSession session)
        : base(options)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Enlist(this);
    }
}
