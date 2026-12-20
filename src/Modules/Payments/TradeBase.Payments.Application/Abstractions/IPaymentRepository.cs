using TradeBase.Payments.Domain.Payments;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Payments.Application.Abstractions;

/// <summary>Loads and adds payments, with their attempts. Saving happens in the unit of work (F5).</summary>
public interface IPaymentRepository
{
    Task<Payment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken);

    /// <summary>The payment that has an attempt with this key, or null. Keys are unique across all payments (D5).</summary>
    Task<Payment?> GetByAttemptKeyAsync(IdempotencyKey key, CancellationToken cancellationToken);

    void Add(Payment payment);
}
