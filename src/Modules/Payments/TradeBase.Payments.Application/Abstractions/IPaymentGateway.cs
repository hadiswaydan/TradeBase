using TradeBase.SharedKernel.Domain;

namespace TradeBase.Payments.Application.Abstractions;

/// <summary>
/// The payment provider, as Payments needs it (P2). Today it is a simulation
/// (<c>SimulatedPaymentGateway</c>); a real provider such as Stripe would be another class
/// behind this same interface, and the use case wouldn't change (spec 1.4).
/// </summary>
public interface IPaymentGateway
{
    /// <summary>
    /// Charges the customer. A refusal (card declined) is a normal answer, not an exception;
    /// only a broken connection to the provider throws.
    /// </summary>
    Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken cancellationToken);
}

/// <param name="IdempotencyKey">
/// Passed on to the provider. Real providers accept one too, so even if our commit fails after
/// a successful charge, retrying with the same key never charges the customer twice.
/// </param>
/// <param name="PaymentToken">
/// Stands for the customer's card. Real providers give the browser a token like this, so card
/// numbers never reach TradeBase. The simulation reads the outcome from it (P2).
/// </param>
public sealed record ChargeRequest(string IdempotencyKey, Money Amount, string PaymentToken);

/// <summary>The provider's answer.</summary>
public sealed record ChargeResult(bool Succeeded, string? FailureReason)
{
    public static ChargeResult Success() => new(true, null);

    public static ChargeResult Declined(string reason) => new(false, reason);
}
