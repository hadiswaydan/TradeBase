using TradeBase.Inventory.Domain.Common;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.Inventory.Domain.Transfers;

/// <summary>How much of one product a transfer moves.</summary>
public sealed record TransferItem(ProductId ProductId, Quantity Quantity);

/// <summary>
/// An immutable record of stock moved instantly from one warehouse to another (D4).
/// No status and no methods after creation: there is no lifecycle.
/// </summary>
/// <remarks>
/// <para>
/// The transfer records what happened; it does not move stock. The Transfer stock use case
/// creates it first (to get its ID for the movement references), then calls
/// <c>TransferOut</c> on each source balance and <c>TransferIn</c> on each destination balance,
/// all in one transaction.
/// </para>
/// <para>
/// Whether the source has enough available stock is checked by the source balances, not here.
/// </para>
/// </remarks>
public sealed class StockTransfer : AggregateRoot<TransferId>
{
    private readonly List<TransferItem> _items;

    private StockTransfer(
        TransferId id,
        WarehouseId sourceWarehouseId,
        WarehouseId destinationWarehouseId,
        List<TransferItem> items,
        UserId createdBy,
        DateTimeOffset createdAt)
        : base(id)
    {
        SourceWarehouseId = sourceWarehouseId;
        DestinationWarehouseId = destinationWarehouseId;
        _items = items;
        CreatedBy = createdBy;
        CreatedAt = createdAt;
    }

    // For EF Core only; see Warehouse.
#pragma warning disable CS8618
    private StockTransfer()
        : base(default!)
    {
        _items = [];
    }
#pragma warning restore CS8618

    public WarehouseId SourceWarehouseId { get; }

    public WarehouseId DestinationWarehouseId { get; }

    public IReadOnlyList<TransferItem> Items => _items.AsReadOnly();

    /// <summary>The employee who moved the stock. Its movements record the same person.</summary>
    public UserId CreatedBy { get; }

    public DateTimeOffset CreatedAt { get; }

    /// <summary>
    /// The request was validated before reaching here, so the same warehouse twice, no items or a
    /// duplicated product is a bug and throws.
    /// </summary>
    public static StockTransfer Create(
        WarehouseId sourceWarehouseId,
        WarehouseId destinationWarehouseId,
        IEnumerable<TransferItem> items,
        UserId createdBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sourceWarehouseId);
        ArgumentNullException.ThrowIfNull(destinationWarehouseId);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(createdBy);

        if (sourceWarehouseId == destinationWarehouseId)
        {
            throw new ArgumentException("A transfer must go to a different warehouse.", nameof(destinationWarehouseId));
        }

        var itemList = items.ToList();
        if (itemList.Count == 0)
        {
            throw new ArgumentException("A transfer needs at least one item.", nameof(items));
        }

        if (itemList.Select(item => item.ProductId).Distinct().Count() != itemList.Count)
        {
            throw new ArgumentException("Each product can appear only once in a transfer.", nameof(items));
        }

        return new StockTransfer(TransferId.New(), sourceWarehouseId, destinationWarehouseId, itemList, createdBy, now);
    }
}
