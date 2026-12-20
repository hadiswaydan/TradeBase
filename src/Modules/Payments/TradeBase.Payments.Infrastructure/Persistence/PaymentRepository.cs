using Microsoft.EntityFrameworkCore;
using TradeBase.Payments.Application.Abstractions;
using TradeBase.Payments.Domain.Payments;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Payments.Infrastructure.Persistence;

// Attempts are a plain one-to-many relationship, so they must be included explicitly.
internal sealed class PaymentRepository(PaymentsDbContext db) : IPaymentRepository
{
    public Task<Payment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken) =>
        db.Payments
            .Include(payment => payment.Attempts)
            .FirstOrDefaultAsync(payment => payment.OrderId == orderId, cancellationToken);

    public Task<Payment?> GetByAttemptKeyAsync(IdempotencyKey key, CancellationToken cancellationToken) =>
        db.Payments
            .Include(payment => payment.Attempts)
            .FirstOrDefaultAsync(payment => payment.Attempts.Any(attempt => attempt.IdempotencyKey == key), cancellationToken);

    public void Add(Payment payment) => db.Payments.Add(payment);
}
