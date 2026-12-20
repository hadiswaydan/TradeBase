using TradeBase.SharedKernel.Results;

namespace TradeBase.Payments.Domain;

/// <summary>Business failures the Payments domain itself can return (F1).</summary>
public static class PaymentsErrors
{
    public static readonly Error AlreadyPaid =
        Error.Conflict("Payments.AlreadyPaid", "This order has already been paid.");
}
