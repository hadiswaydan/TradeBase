using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Payments.Application;
using StockFlow.Payments.Domain.Payments;
using StockFlow.SharedKernel.Domain;

namespace StockFlow.Payments.Infrastructure.Persistence;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        // Safety net, like Orders' CHECKs: Payment.Start never creates a free payment.
        builder.ToTable("Payments", table =>
            table.HasCheckConstraint("CK_Payments_Amount_Positive", "[Amount] > 0"));

        builder.HasKey(payment => payment.Id);
        builder.Property(payment => payment.Id).ValueGeneratedNever();

        builder.Property(payment => payment.OrderId);
        builder.Property(payment => payment.CustomerId);
        builder.Property(payment => payment.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(payment => payment.CreatedAt);
        builder.Property(payment => payment.CompletedAt);

        // Money as two columns, "Amount" and "Currency", like Catalog's price.
        builder.ComplexProperty(payment => payment.Amount, amount =>
        {
            amount.Property(money => money.Amount)
                .HasColumnName("Amount")
                .HasPrecision(18, Money.DecimalPlaces);
            amount.Property(money => money.Currency)
                .HasColumnName("Currency")
                .HasConversion(currency => currency.Code, code => new Currency(code))
                .HasMaxLength(Currency.Length)
                .IsFixedLength();
        });

        // D5: one payment per order. No foreign key to Orders' table: modules don't share keys (D8).
        builder.HasIndex(payment => payment.OrderId)
            .IsUnique()
            .HasDatabaseName(PaymentsConstraints.PaymentPerOrderIndex);

        builder.Property<byte[]>(PaymentsDbContext.RowVersion).IsRowVersion();

        builder.HasMany(payment => payment.Attempts)
            .WithOne()
            .HasForeignKey(PaymentAttemptConfiguration.PaymentIdColumn)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(payment => payment.Attempts)
            .HasField("_attempts")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(payment => payment.DomainEvents);
    }
}

internal sealed class PaymentAttemptConfiguration : IEntityTypeConfiguration<PaymentAttempt>
{
    public const string PaymentIdColumn = "PaymentId";

    public void Configure(EntityTypeBuilder<PaymentAttempt> builder)
    {
        builder.ToTable("PaymentAttempts");

        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.Id).ValueGeneratedNever();

        builder.Property(attempt => attempt.IdempotencyKey).HasMaxLength(IdempotencyKey.MaxLength).IsRequired();
        builder.Property(attempt => attempt.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(attempt => attempt.FailureReason).HasMaxLength(PaymentAttempt.FailureReasonMaxLength);
        builder.Property(attempt => attempt.CreatedAt);

        // The foreign key to the payment. It isn't a property of PaymentAttempt (an attempt never
        // needs it), so it is declared here, before the index below uses it.
        builder.Property<PaymentId>(PaymentIdColumn);

        // D5: a key names exactly one attempt, ever. This is what makes a resent request safe.
        builder.HasIndex(attempt => attempt.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName(PaymentsConstraints.AttemptKeyIndex);

        // D5: at most one successful attempt per payment. A unique index on PaymentId alone would
        // forbid a second failed attempt too, so it only covers the rows where Status = 'Succeeded'.
        builder.HasIndex(PaymentIdColumn)
            .IsUnique()
            .HasFilter("[Status] = 'Succeeded'")
            .HasDatabaseName(PaymentsConstraints.OneSucceededAttemptIndex);
    }
}
