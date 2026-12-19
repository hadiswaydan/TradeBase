using StockFlow.Orders.Domain.Common;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Orders.Domain.Quotes;

/// <summary>
/// An offer: "warehouse W can give you these quantities at these prices", valid for five
/// minutes (spec section 6). A quote reserves nothing. Accepting it re-checks everything.
/// </summary>
/// <remarks>
/// <para>Three different things, kept apart on purpose (spec section 6):</para>
/// <list type="bullet">
/// <item>a <b>quote</b> is an offer (this class);</item>
/// <item>an <b>order</b> is a committed business transaction (<c>Order</c>);</item>
/// <item>a <b>reservation</b> is an inventory commitment (Inventory's <c>InventoryReservation</c>).</item>
/// </list>
/// <para>
/// The quote never turns into a smaller order on its own. If stock or prices changed, accepting
/// it creates a <em>new</em> quote and marks this one Superseded, and the customer must accept
/// again (spec section 10).
/// </para>
/// </remarks>
public sealed class CheckoutQuote : AggregateRoot<QuoteId>
{
    /// <summary>Spec section 6, step 4.</summary>
    public static readonly TimeSpan ValidFor = TimeSpan.FromMinutes(5);

    private readonly List<QuoteLine> _lines;

    private CheckoutQuote(
        QuoteId id,
        CustomerId customerId,
        WarehouseId warehouseId,
        List<QuoteLine> lines,
        DateTimeOffset createdAt)
        : base(id)
    {
        CustomerId = customerId;
        WarehouseId = warehouseId;
        _lines = lines;
        CreatedAt = createdAt;
        ExpiresAt = createdAt + ValidFor;
        Status = QuoteStatus.Open;
    }

    // For EF Core only; see Product. EF fills _lines from the QuoteLines table.
#pragma warning disable CS8618
    private CheckoutQuote()
        : base(default!)
    {
        _lines = [];
    }
#pragma warning restore CS8618

    public CustomerId CustomerId { get; }

    /// <summary>The one warehouse that would fulfill the order (spec 1.3.2).</summary>
    public WarehouseId WarehouseId { get; }

    public QuoteStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset ExpiresAt { get; }

    /// <summary>When it was accepted, rejected or superseded; null while open.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Set when accepted: the order it became.</summary>
    public OrderId? OrderId { get; private set; }

    /// <summary>Set when superseded: the quote that replaced it.</summary>
    public QuoteId? SupersededBy { get; private set; }

    /// <summary>Every requested product, including those offered 0.</summary>
    public IReadOnlyList<QuoteLine> Lines => _lines.AsReadOnly();

    /// <summary>The lines that would become order items.</summary>
    public IReadOnlyList<QuoteLine> OfferedLines => _lines.Where(line => line.Offered > 0).ToList();

    public Money OfferedTotal => new(_lines.Sum(line => line.OfferedTotal.Amount), _lines[0].UnitPrice.Currency);

    /// <summary>
    /// Chooses a warehouse (spec section 2) and makes an open quote, or fails with
    /// <see cref="OrdersErrors.NothingAvailable"/> when no warehouse can supply anything.
    /// </summary>
    /// <param name="requested">What the customer asked for, with Catalog's current details.</param>
    /// <param name="warehouses">Availability in every active warehouse, from Inventory.</param>
    public static Result<CheckoutQuote> Prepare(
        CustomerId customerId,
        IReadOnlyList<RequestedProduct> requested,
        IReadOnlyList<WarehouseStock> warehouses,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(customerId);
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(warehouses);

        // Validators reject these before the domain is reached, so here they are bugs (F1).
        if (requested.Count == 0)
        {
            throw new ArgumentException("A quote needs at least one product.", nameof(requested));
        }

        if (requested.Select(product => product.ProductId).Distinct().Count() != requested.Count)
        {
            throw new ArgumentException("Each product can appear only once in a quote.", nameof(requested));
        }

        if (requested.Select(product => product.UnitPrice.Currency).Distinct().Count() != 1)
        {
            throw new ArgumentException("All prices in a quote must be in the same currency.", nameof(requested));
        }

        var offer = WarehouseSelection.Choose(requested, warehouses);
        if (offer is null)
        {
            return OrdersErrors.NothingAvailable;
        }

        var lines = requested
            .Select(product => new QuoteLine(
                product.ProductId,
                product.Sku,
                product.Name,
                product.UnitPrice,
                product.Quantity,
                offer.Offered[product.ProductId]))
            .ToList();

        return new CheckoutQuote(QuoteId.New(), customerId, offer.WarehouseId, lines, now);
    }

    /// <summary>Open, but too old to accept. Past this time the customer must ask again.</summary>
    public bool IsExpired(DateTimeOffset now) => now > ExpiresAt;

    /// <summary>
    /// Whether the quote may be accepted now. An already accepted quote fails here too; the
    /// accept use case checks for that first and returns the existing order instead.
    /// </summary>
    public Result CheckCanAccept(DateTimeOffset now) => Status switch
    {
        QuoteStatus.Accepted => OrdersErrors.QuoteAlreadyAccepted,
        QuoteStatus.Open when IsExpired(now) => OrdersErrors.QuoteExpired,
        QuoteStatus.Open => Result.Success(),
        _ => OrdersErrors.QuoteNotOpen,
    };

    /// <summary>
    /// True if every offered line can still be supplied exactly as quoted: same warehouse, the
    /// product still orderable, the same price, and enough available stock now (spec 1.3:
    /// "never trust the quantities from the original proposal").
    /// </summary>
    /// <param name="current">Catalog's current details for the quote's products.</param>
    /// <param name="stockNow">Current availability in the quote's warehouse; null if it is no longer active.</param>
    public bool StillHolds(IReadOnlyList<RequestedProduct> current, WarehouseStock? stockNow)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (stockNow is null || stockNow.WarehouseId != WarehouseId)
        {
            return false;
        }

        foreach (var line in OfferedLines)
        {
            var product = current.FirstOrDefault(product => product.ProductId == line.ProductId);
            if (product is null || !product.IsOrderable)
            {
                return false;
            }

            if (product.UnitPrice != line.UnitPrice)
            {
                return false;
            }

            if (stockNow.AvailableOf(line.ProductId) < line.Offered)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What the customer originally asked for, to prepare a refreshed quote from.</summary>
    public IReadOnlyList<(ProductId ProductId, int Quantity)> RequestedQuantities() =>
        _lines.Select(line => (line.ProductId, line.Requested)).ToList();

    /// <summary>
    /// Records that the quote became an order. The use case has checked
    /// <see cref="CheckCanAccept"/> and <see cref="StillHolds"/>, so failing here is a bug.
    /// </summary>
    public void Accept(OrderId orderId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(orderId);
        EnsureOpen(now);

        Status = QuoteStatus.Accepted;
        OrderId = orderId;
        ClosedAt = now;
    }

    /// <summary>Records that a newer quote replaced this one, because stock or prices changed.</summary>
    public void Supersede(QuoteId newQuoteId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(newQuoteId);
        if (Status != QuoteStatus.Open)
        {
            throw new InvalidOperationException($"Only an open quote can be superseded; this one is {Status}.");
        }

        Status = QuoteStatus.Superseded;
        SupersededBy = newQuoteId;
        ClosedAt = now;
    }

    /// <summary>
    /// The customer declines the offer (spec 1.3.5). Idempotent. An expired quote can still be
    /// rejected: it just closes it. An accepted quote can't: there is an order now, which is
    /// cancelled instead.
    /// </summary>
    public Result Reject(DateTimeOffset now)
    {
        switch (Status)
        {
            case QuoteStatus.Rejected:
                return Result.Success();
            case QuoteStatus.Accepted:
                return OrdersErrors.QuoteAlreadyAccepted;
            case QuoteStatus.Superseded:
                return OrdersErrors.QuoteNotOpen;
        }

        Status = QuoteStatus.Rejected;
        ClosedAt = now;
        return Result.Success();
    }

    private void EnsureOpen(DateTimeOffset now)
    {
        if (CheckCanAccept(now).IsFailure)
        {
            throw new InvalidOperationException($"The quote can't be accepted: it is {Status}, expiring at {ExpiresAt:O}.");
        }
    }
}
