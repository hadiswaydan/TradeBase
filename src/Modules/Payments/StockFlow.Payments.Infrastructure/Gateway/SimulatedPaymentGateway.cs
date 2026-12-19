using StockFlow.Payments.Application.Abstractions;

namespace StockFlow.Payments.Infrastructure.Gateway;

/// <summary>
/// The payment tokens the simulation understands (P2). A real provider's browser library would
/// turn the customer's card into a token; here the client picks the outcome it wants to test.
/// </summary>
public static class SimulatedPaymentTokens
{
    public const string Success = "sim_success";

    public const string Declined = "sim_declined";

    public const string InsufficientFunds = "sim_insufficient_funds";
}

/// <summary>
/// Pretends to be a payment provider (spec 1.4: "simulated payments"). Charges nothing and
/// answers straight away, based only on the token. To use a real provider, write another
/// <see cref="IPaymentGateway"/> and register it instead in <c>PaymentsModule</c>.
/// </summary>
internal sealed class SimulatedPaymentGateway : IPaymentGateway
{
    public Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        ChargeResult result;
        switch (request.PaymentToken)
        {
            case SimulatedPaymentTokens.Success:
                result = ChargeResult.Success();
                break;
            case SimulatedPaymentTokens.Declined:
                result = ChargeResult.Declined("The card was declined.");
                break;
            case SimulatedPaymentTokens.InsufficientFunds:
                result = ChargeResult.Declined("The card has insufficient funds.");
                break;
            default:
                // A real provider refuses a token it didn't issue, so the simulation does too.
                result = ChargeResult.Declined("The payment method was not recognized.");
                break;
        }

        return Task.FromResult(result);
    }
}
