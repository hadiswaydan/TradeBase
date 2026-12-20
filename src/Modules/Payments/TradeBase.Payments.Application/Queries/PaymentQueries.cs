using TradeBase.Payments.Application.Abstractions;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Payments.Application.Queries;

/// <summary>
/// The payment of one of the customer's orders, with every attempt. Someone else's looks like it
/// doesn't exist (O8).
/// </summary>
public sealed class GetPaymentHandler(IPaymentsReadStore readStore)
{
    public async Task<Result<PaymentDetails>> HandleAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken)
    {
        var payment = await readStore.GetByOrderIdAsync(orderId, cancellationToken);
        if (payment is null || payment.CustomerId != customerId)
        {
            return PaymentsApplicationErrors.PaymentNotFound(orderId);
        }

        return payment;
    }
}
