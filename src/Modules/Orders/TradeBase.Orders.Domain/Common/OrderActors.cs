using TradeBase.SharedKernel.Ids;

namespace TradeBase.Orders.Domain.Common;

/// <summary>
/// Who changed an order's status, as written to its history (spec 1.5: "all transitions are
/// recorded"; O7). Every step a person takes records their user ID: the customer's user who
/// placed, cancelled or paid, the employee who started, shipped or delivered the shipment. Only
/// the Worker's expiration, which no person triggers, records <see cref="System"/>.
/// </summary>
/// <remarks>
/// Stored as text, <c>user:{id}</c> or <c>system</c>, so one column holds both kinds.
/// </remarks>
public static class OrderActors
{
    public const int MaxLength = 100;

    /// <summary>The Worker's expiration job (D3).</summary>
    public const string System = "system";

    public static string User(UserId userId)
    {
        ArgumentNullException.ThrowIfNull(userId);
        return $"user:{userId}";
    }
}
