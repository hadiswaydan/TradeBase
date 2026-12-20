using TradeBase.Inventory.Domain.Transfers;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Inventory.Domain.Movements;

/// <summary>What caused a movement: a receipt, an order or a transfer.</summary>
public enum MovementReferenceType
{
    Receipt,
    Order,
    Transfer,
}

/// <summary>
/// Points from a movement to the business operation that caused it, so an auditor can ask
/// "why did stock change?" and get an answer.
/// </summary>
/// <remarks>
/// Built only through the factory methods, so the type and the ID always match: an order
/// reference always holds an order ID.
/// </remarks>
public sealed record MovementReference
{
    private MovementReference(MovementReferenceType type, Guid id)
    {
        Type = type;
        Id = id;
    }

    public MovementReferenceType Type { get; }

    public Guid Id { get; }

    /// <summary>
    /// A receipt has no aggregate of its own; the Receive stock use case creates one ID per
    /// delivery so all its lines share a reference.
    /// </summary>
    public static MovementReference ForReceipt(Guid receiptId)
    {
        if (receiptId == Guid.Empty)
        {
            throw new ArgumentException("A receipt ID cannot be empty.", nameof(receiptId));
        }

        return new MovementReference(MovementReferenceType.Receipt, receiptId);
    }

    public static MovementReference ForOrder(OrderId orderId)
    {
        ArgumentNullException.ThrowIfNull(orderId);
        return new MovementReference(MovementReferenceType.Order, orderId.Value);
    }

    public static MovementReference ForTransfer(TransferId transferId)
    {
        ArgumentNullException.ThrowIfNull(transferId);
        return new MovementReference(MovementReferenceType.Transfer, transferId.Value);
    }
}
