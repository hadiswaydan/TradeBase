namespace TradeBase.Inventory.Domain.Reservations;

/// <summary>
/// <code>
///           Release(reason)
///  Active ───────────────► Released   (terminal)
///    │
///    └──── Consume() ─────► Consumed   (terminal)
/// </code>
/// </summary>
public enum ReservationStatus
{
    /// <summary>Stock is set aside for the order.</summary>
    Active,

    /// <summary>Stock was given back without shipping (order cancelled or expired).</summary>
    Released,

    /// <summary>Stock was shipped.</summary>
    Consumed,
}

/// <summary>Why a reservation was released. Orders decides; Inventory records it (D3).</summary>
public enum ReleaseReason
{
    Cancelled,
    Expired,
}

/// <summary>
/// What <see cref="InventoryReservation.Release"/> did, so the use case knows whether to give
/// stock back to the balances.
/// </summary>
public enum ReleaseOutcome
{
    /// <summary>The reservation was active and is now released: release each item on its balance.</summary>
    Released,

    /// <summary>It was already released: do nothing, or the stock would be given back twice.</summary>
    AlreadyReleased,
}
