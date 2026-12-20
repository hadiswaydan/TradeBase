using TradeBase.Orders.Domain.Common;
using TradeBase.Orders.Domain.Quotes;
using TradeBase.SharedKernel.Domain;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Domain.Orders;

/// <summary>
/// A committed business transaction: the customer accepted a quote, the stock is reserved, and
/// payment is due within 15 minutes (spec 1.4).
/// </summary>
/// <remarks>
/// <para>
/// <b>Status changes only through the methods below</b>, never by assignment. Each method checks
/// the transition is allowed and appends to <see cref="History"/>. That is the whole point of
/// the aggregate: no code anywhere can put an order into a state the business doesn't allow.
/// </para>
/// <para>
/// <b>The order doesn't release stock itself.</b> It can't see Inventory. Cancel and expire
/// return an outcome; the use case then asks Inventory to release, in the same transaction.
/// </para>
/// <para>
/// <b>Payment and expiration can race</b> (D3). The order carries a row version (configured in
/// Infrastructure), so whichever saves second fails and retries, and then sees the first one's
/// result. <see cref="Confirm"/> also refuses after the deadline, so a late payment can't win
/// even when the Worker hasn't run yet.
/// </para>
/// </remarks>
public sealed class Order : AggregateRoot<OrderId>
{
    /// <summary>Spec 1.4.3. Fixed at creation as <see cref="PaymentDeadline"/>; the single source of truth (D3).</summary>
    public static readonly TimeSpan PaymentWindow = TimeSpan.FromMinutes(15);

    private readonly List<OrderItem> _items;
    private readonly List<OrderStatusChange> _history;

    private Order(
        OrderId id,
        CustomerId customerId,
        WarehouseId warehouseId,
        QuoteId quoteId,
        List<OrderItem> items,
        Money total,
        DateTimeOffset createdAt,
        string placedBy)
        : base(id)
    {
        CustomerId = customerId;
        WarehouseId = warehouseId;
        QuoteId = quoteId;
        _items = items;
        Total = total;
        CreatedAt = createdAt;
        PaymentDeadline = createdAt + PaymentWindow;
        Status = OrderStatus.PendingPayment;
        _history = [new OrderStatusChange(null, OrderStatus.PendingPayment, createdAt, placedBy)];
    }

    // For EF Core only; see Product. EF fills _items and _history from their tables.
#pragma warning disable CS8618
    private Order()
        : base(default!)
    {
        _items = [];
        _history = [];
    }
#pragma warning restore CS8618

    public CustomerId CustomerId { get; }

    /// <summary>The one warehouse that fulfills it (spec 1.3.2) and holds its reservation.</summary>
    public WarehouseId WarehouseId { get; }

    /// <summary>The accepted quote. Unique per order, so one quote can't become two orders.</summary>
    public QuoteId QuoteId { get; }

    public OrderStatus Status { get; private set; }

    /// <summary>Sum of the line totals, fixed at checkout. Stored so Payments can read it without loading items.</summary>
    public Money Total { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset PaymentDeadline { get; }

    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();

    /// <summary>Every status the order has had, oldest first. The first entry is the placement.</summary>
    public IReadOnlyList<OrderStatusChange> History => _history.AsReadOnly();

    /// <summary>True once the deadline has passed. At exactly the deadline, payment is still accepted.</summary>
    public bool IsPaymentOverdue(DateTimeOffset now) => now > PaymentDeadline;

    /// <summary>
    /// Places a new order in <see cref="OrderStatus.PendingPayment"/>. The ID is created here
    /// (F2), so the use case can reserve stock under it before anything is saved. Raises
    /// <see cref="OrderPlaced"/>.
    /// </summary>
    /// <param name="lines">The accepted quantities, all greater than zero (spec 1.3.7).</param>
    public static Order Place(
        CustomerId customerId,
        WarehouseId warehouseId,
        QuoteId quoteId,
        IReadOnlyList<OrderLine> lines,
        UserId placedBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(customerId);
        ArgumentNullException.ThrowIfNull(placedBy);
        ArgumentNullException.ThrowIfNull(warehouseId);
        ArgumentNullException.ThrowIfNull(quoteId);
        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count == 0)
        {
            throw new ArgumentException("An order needs at least one item.", nameof(lines));
        }

        if (lines.Select(line => line.ProductId).Distinct().Count() != lines.Count)
        {
            throw new ArgumentException("Each product can appear only once in an order.", nameof(lines));
        }

        var currency = lines[0].UnitPrice.Currency;
        if (lines.Any(line => line.UnitPrice.Currency != currency))
        {
            throw new ArgumentException("All prices in an order must be in the same currency.", nameof(lines));
        }

        var items = lines
            .Select(line => new OrderItem(OrderItemId.New(), line.ProductId, line.Sku, line.ProductName, line.UnitPrice, line.Quantity))
            .ToList();
        var total = new Money(items.Sum(item => item.LineTotal.Amount), currency);

        var order = new Order(OrderId.New(), customerId, warehouseId, quoteId, items, total, now, OrderActors.User(placedBy));
        order.Raise(new OrderPlaced(order.Id, customerId, total, now));
        return order;
    }

    /// <summary>
    /// Payment succeeded (spec 1.4.4). Refused after the deadline, even if the Worker hasn't
    /// expired the order yet (D3). Confirming an order that is already confirmed or further
    /// along changes nothing and succeeds, so a repeated message is harmless.
    /// </summary>
    public Result Confirm(DateTimeOffset now, UserId paidBy)
    {
        if (Status is OrderStatus.Confirmed or OrderStatus.Processing or OrderStatus.Shipped or OrderStatus.Delivered)
        {
            return Result.Success();
        }

        if (Status != OrderStatus.PendingPayment)
        {
            return OrdersErrors.OrderNotPendingPayment;
        }

        if (IsPaymentOverdue(now))
        {
            return OrdersErrors.PaymentDeadlinePassed;
        }

        MoveTo(OrderStatus.Confirmed, now, OrderActors.User(paidBy));
        return Result.Success();
    }

    /// <summary>
    /// The customer cancels before paying (spec 1.5). Idempotent: cancelling twice succeeds and
    /// reports <see cref="CancelOutcome.AlreadyCancelled"/>, so the stock isn't released twice.
    /// Overrides the spec's example: a refused cancel is a result, not an exception (F1).
    /// </summary>
    public Result<CancelOutcome> Cancel(DateTimeOffset now, UserId cancelledBy)
    {
        switch (Status)
        {
            case OrderStatus.Cancelled:
                return CancelOutcome.AlreadyCancelled;
            case OrderStatus.Expired:
                return OrdersErrors.OrderAlreadyExpired;
            case OrderStatus.PendingPayment:
                MoveTo(OrderStatus.Cancelled, now, OrderActors.User(cancelledBy));
                return CancelOutcome.Cancelled;
            default:
                return OrdersErrors.OrderAlreadyPaid;
        }
    }

    /// <summary>
    /// The payment deadline passed without payment (D3). Only the Worker calls this. The use
    /// case skips orders that are no longer pending, so the errors here are for direct callers.
    /// </summary>
    public Result Expire(DateTimeOffset now)
    {
        if (Status != OrderStatus.PendingPayment)
        {
            return OrdersErrors.OrderNotPendingPayment;
        }

        if (!IsPaymentOverdue(now))
        {
            return OrdersErrors.PaymentDeadlineNotReached;
        }

        MoveTo(OrderStatus.Expired, now, OrderActors.System);
        return Result.Success();
    }

    /// <summary>Fulfillment created the shipment (D2). Idempotent.</summary>
    public Result StartProcessing(DateTimeOffset now, UserId changedBy) =>
        Advance(OrderStatus.Confirmed, OrderStatus.Processing, now, changedBy);

    /// <summary>The shipment left the warehouse (D2). Idempotent.</summary>
    public Result MarkAsShipped(DateTimeOffset now, UserId changedBy) =>
        Advance(OrderStatus.Processing, OrderStatus.Shipped, now, changedBy);

    /// <summary>The shipment arrived (D2, spec 1.6.6). Idempotent.</summary>
    public Result MarkAsDelivered(DateTimeOffset now, UserId changedBy) =>
        Advance(OrderStatus.Shipped, OrderStatus.Delivered, now, changedBy);

    /// <summary>The fulfillment steps share one shape: exactly one allowed previous status.</summary>
    private Result Advance(OrderStatus from, OrderStatus to, DateTimeOffset now, UserId changedBy)
    {
        if (Status == to)
        {
            return Result.Success();
        }

        if (Status != from)
        {
            return OrdersErrors.InvalidTransition(Status, to);
        }

        MoveTo(to, now, OrderActors.User(changedBy));
        return Result.Success();
    }

    /// <summary>The only place <see cref="Status"/> is assigned after creation, so history can't be skipped.</summary>
    private void MoveTo(OrderStatus to, DateTimeOffset now, string changedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(changedBy);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(changedBy.Length, OrderActors.MaxLength, nameof(changedBy));

        _history.Add(new OrderStatusChange(Status, to, now, changedBy));
        Status = to;
    }
}
