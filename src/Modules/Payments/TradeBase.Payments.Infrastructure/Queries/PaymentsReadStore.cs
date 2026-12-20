using Microsoft.EntityFrameworkCore;
using TradeBase.Payments.Application.Abstractions;
using TradeBase.Payments.Infrastructure.Persistence;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Payments.Infrastructure.Queries;

/// <summary>No tracking, flat records. Never used to change data.</summary>
internal sealed class PaymentsReadStore(PaymentsDbContext db) : IPaymentsReadStore
{
    public async Task<PaymentDetails?> GetByOrderIdAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (orderId == Guid.Empty)
        {
            return null;
        }

        var id = new OrderId(orderId);
        var payment = await db.Payments
            .AsNoTracking()
            .Include(payment => payment.Attempts)
            .FirstOrDefaultAsync(payment => payment.OrderId == id, cancellationToken);
        if (payment is null)
        {
            return null;
        }

        var attempts = payment.Attempts
            .OrderBy(attempt => attempt.CreatedAt)
            .Select(attempt => new PaymentAttemptDetails(attempt.Id.Value, attempt.Status.ToString(), attempt.FailureReason, attempt.CreatedAt))
            .ToList();

        return new PaymentDetails(
            payment.Id.Value,
            payment.OrderId.Value,
            payment.CustomerId.Value,
            payment.Status.ToString(),
            payment.Amount.Amount,
            payment.Amount.Currency.Code,
            payment.CreatedAt,
            payment.CompletedAt,
            attempts);
    }
}
