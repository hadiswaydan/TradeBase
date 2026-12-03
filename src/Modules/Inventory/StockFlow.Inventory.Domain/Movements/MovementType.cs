namespace StockFlow.Inventory.Domain.Movements;

/// <summary>
/// The kind of physical stock change. Reservations are not movements: they change what can be
/// sold, not what is on the shelf.
/// </summary>
public enum MovementType
{
    /// <summary>Goods arrived from a supplier. Positive.</summary>
    Receipt,

    /// <summary>Goods left for a customer. Negative.</summary>
    Shipment,

    /// <summary>Goods left for another warehouse. Negative.</summary>
    TransferOut,

    /// <summary>Goods arrived from another warehouse. Positive.</summary>
    TransferIn,
}
