using StockFlow.SharedKernel.Ids;

namespace StockFlow.Orders.Domain.Common;

/// <summary>
/// Who changed an order's status, as written to its history (spec 1.5: "all transitions are
/// recorded"). A plain string for now: there are no user accounts yet (Identity is not built),
/// so the customer is recorded by ID and everything else by the module that acted.
/// </summary>
public static class OrderActors
{
    public const int MaxLength = 100;

    /// <summary>The Worker's expiration job (D3).</summary>
    public const string System = "system";

    /// <summary>Payments confirming a successful payment.</summary>
    public const string Payments = "payments";

    /// <summary>Fulfillment reporting picking, shipping and delivery (D2).</summary>
    public const string Fulfillment = "fulfillment";

    public static string Customer(CustomerId customerId)
    {
        ArgumentNullException.ThrowIfNull(customerId);
        return $"customer:{customerId}";
    }
}
