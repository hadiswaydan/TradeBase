using Microsoft.EntityFrameworkCore;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;

namespace TradeBase.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// The outbox's view of the database: one table, in the <c>outbox</c> schema, with its own
/// migrations like a module's (OB1). It shares the scope's connection, so the unit of work saves
/// it in the same transaction as the modules' changes (F5).
/// </summary>
public sealed class OutboxDbContext(DbContextOptions<OutboxDbContext> options, DatabaseSession session)
    : ModuleDbContext(options, session)
{
    public const string Schema = "outbox";

    /// <summary>
    /// Concurrency column, as a shadow property (see InventoryDbContext). If two Workers deliver
    /// the same message at once, only one can mark it processed; the other retries, finds it
    /// done and skips it.
    /// </summary>
    public const string RowVersion = "RowVersion";

    public DbSet<OutboxMessage> Messages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        var message = modelBuilder.Entity<OutboxMessage>();
        message.ToTable("OutboxMessages");
        message.HasKey(m => m.Id);
        message.Property(m => m.Id).ValueGeneratedNever();
        message.Property(m => m.Type).HasMaxLength(OutboxMessage.TypeMaxLength).IsRequired();
        message.Property(m => m.Content).IsRequired();
        message.Property(m => m.OccurredAt);
        message.Property(m => m.ProcessedAt);
        message.Property(m => m.Attempts);
        message.Property(m => m.LastError).HasMaxLength(OutboxMessage.LastErrorMaxLength);
        message.Property<byte[]>(RowVersion).IsRowVersion();

        // The dispatcher's question: "what is still waiting, oldest first?" Delivered messages
        // are left out of the index, so it stays as small as the backlog.
        message.HasIndex(m => m.OccurredAt)
            .HasDatabaseName("IX_OutboxMessages_Pending")
            .HasFilter("[ProcessedAt] IS NULL");
    }
}
