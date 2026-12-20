using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TradeBase.BuildingBlocks.Infrastructure.Persistence;
using TradeBase.Payments.Domain.Payments;

namespace TradeBase.Payments.Infrastructure.Persistence;

/// <summary>Payments' view of the database: its own tables, in the <c>payments</c> schema (F5).</summary>
public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options, DatabaseSession session)
    : ModuleDbContext(options, session)
{
    public const string Schema = "payments";

    /// <summary>
    /// Concurrency column on payments, as a shadow property (see InventoryDbContext). Two
    /// successful attempts racing both change the payment's status; only one can save.
    /// </summary>
    public const string RowVersion = "RowVersion";

    public DbSet<Payment> Payments => Set<Payment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.AddSharedIdConversions();
        configurationBuilder.Properties<PaymentId>().HaveConversion<PaymentIdConverter>();
        configurationBuilder.Properties<PaymentAttemptId>().HaveConversion<PaymentAttemptIdConverter>();
        configurationBuilder.Properties<IdempotencyKey>().HaveConversion<IdempotencyKeyConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PaymentsDbContext).Assembly);
    }
}

// Payments' own types, stored as plain columns.

internal sealed class PaymentIdConverter()
    : ValueConverter<PaymentId, Guid>(id => id.Value, value => new PaymentId(value));

internal sealed class PaymentAttemptIdConverter()
    : ValueConverter<PaymentAttemptId, Guid>(id => id.Value, value => new PaymentAttemptId(value));

internal sealed class IdempotencyKeyConverter()
    : ValueConverter<IdempotencyKey, string>(key => key.Value, value => new IdempotencyKey(value));
