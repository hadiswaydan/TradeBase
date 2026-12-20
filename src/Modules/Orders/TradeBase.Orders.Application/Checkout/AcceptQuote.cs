using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.Catalog.Contracts;
using TradeBase.Inventory.Contracts;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Domain.Orders;
using TradeBase.Orders.Domain.Quotes;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Application.Checkout;

/// <param name="CustomerId">The customer account, from the token: whose quotes may be accepted.</param>
/// <param name="UserId">The signed-in user, from the token: recorded as who placed the order.</param>
public sealed record AcceptQuoteCommand(Guid QuoteId, Guid CustomerId, Guid UserId);

/// <summary>
/// The two normal answers to "I accept": an order was placed, or things changed and here is a
/// new quote to look at. Both are successes; a refreshed quote is not an error, it's the
/// system doing its job (spec section 10).
/// </summary>
public sealed record AcceptQuoteResponse(Guid? OrderId, QuoteDetails? RefreshedQuote)
{
    public bool OrderPlaced => OrderId is not null;

    public static AcceptQuoteResponse Placed(OrderId orderId) => new(orderId.Value, null);

    public static AcceptQuoteResponse Refreshed(QuoteDetails quote) => new(null, quote);
}

/// <summary>
/// Checkout, step 2: the heart of the module. Re-checks everything, then in <b>one
/// transaction</b> creates the order, reserves its stock in Inventory and closes the quote
/// (spec 1.3.9, section 5).
/// </summary>
/// <remarks>
/// <para><b>The flow.</b></para>
/// <list type="number">
/// <item>Load the quote. Already accepted? Return the same order (a double click is harmless).</item>
/// <item>Open and not expired? Otherwise fail.</item>
/// <item>Ask Catalog and Inventory again. "Never trust the quantities from the original
/// proposal" (spec 1.3).</item>
/// <item>Anything changed (stock, price, archived product, warehouse closed)? Make a new quote,
/// mark this one Superseded, commit, return the new quote. No order, no reservation.</item>
/// <item>Otherwise place the order, ask Inventory to reserve exactly its quantities, mark the
/// quote Accepted, commit once.</item>
/// </list>
/// <para>
/// <b>Concurrency.</b> Between step 3's read and the commit, another customer can reserve the
/// same stock. Then the balance's row version no longer matches, the commit fails with
/// <see cref="ConcurrencyConflictException"/>, nothing is saved, and the
/// <c>UseCaseRunner</c> runs this again in a fresh scope. The second run sees the lower
/// availability at step 3 and returns a refreshed quote (domain-decisions.md, "Concurrency
/// exercise").
/// </para>
/// </remarks>
public sealed class AcceptQuoteHandler(
    IQuoteRepository quotes,
    IOrderRepository orders,
    IProductCatalog catalog,
    IInventoryService inventory,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AcceptQuoteResponse>> HandleAsync(AcceptQuoteCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.QuoteId == Guid.Empty)
        {
            return OrdersApplicationErrors.QuoteNotFound(command.QuoteId);
        }

        // Someone else's quote looks like it doesn't exist (O8).
        var quote = await quotes.GetByIdAsync(new QuoteId(command.QuoteId), cancellationToken);
        if (quote is null || quote.CustomerId.Value != command.CustomerId)
        {
            return OrdersApplicationErrors.QuoteNotFound(command.QuoteId);
        }

        // Step 1. Accepting twice gives the same order, not a second one.
        if (quote.Status == QuoteStatus.Accepted)
        {
            return AcceptQuoteResponse.Placed(quote.OrderId!);
        }

        // Step 2.
        var now = clock.GetUtcNow();
        var acceptable = quote.CheckCanAccept(now);
        if (acceptable.IsFailure)
        {
            return acceptable.Error;
        }

        // Step 3.
        var current = await CheckoutData.DescribeAsync(catalog, quote.RequestedQuantities(), cancellationToken);
        if (current.IsFailure)
        {
            return current.Error;
        }

        var productIds = quote.Lines.Select(line => line.ProductId).ToList();
        var availability = await CheckoutData.AvailabilityAsync(inventory, productIds, cancellationToken);

        // Step 4.
        var stockNow = availability.FirstOrDefault(warehouse => warehouse.WarehouseId == quote.WarehouseId);
        if (!quote.StillHolds(current.Value, stockNow))
        {
            return await RefreshAsync(quote, current.Value, availability, now, cancellationToken);
        }

        // Step 5.
        var orderLines = quote.OfferedLines
            .Select(line => new OrderLine(line.ProductId, line.Sku, line.ProductName, line.UnitPrice, line.Offered))
            .ToList();
        var order = Order.Place(quote.CustomerId, quote.WarehouseId, quote.Id, orderLines, new UserId(command.UserId), now);

        // The reservation expires with the order's payment deadline; Orders' deadline is the
        // one that counts (D3).
        var stockLines = order.Items.Select(item => new StockLine(item.ProductId, item.Quantity)).ToList();
        var reserved = await inventory.ReserveStockAsync(
            order.Id, order.WarehouseId, stockLines, order.PaymentDeadline, cancellationToken);
        if (reserved.IsFailure)
        {
            // Our step 3 read said yes, Inventory's own check (a moment later) said no: someone
            // reserved in between, or the warehouse was just closed. Same answer as step 4. The
            // failed reservation staged nothing, so the order is simply never added.
            if (reserved.Error.Code is InventoryErrorCodes.InsufficientStock or InventoryErrorCodes.WarehouseInactive)
            {
                var fresh = await CheckoutData.AvailabilityAsync(inventory, productIds, cancellationToken);
                return await RefreshAsync(quote, current.Value, fresh, now, cancellationToken);
            }

            return reserved.Error;
        }

        quote.Accept(order.Id, now);
        orders.Add(order);

        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == OrdersConstraints.OrderPerQuoteIndex)
        {
            // Two accepts of the same quote raced and the other one won. Retrying in a fresh
            // scope reaches step 1, sees the quote accepted, and returns that order.
            throw new ConcurrencyConflictException("The quote was accepted by another request.", exception);
        }

        return AcceptQuoteResponse.Placed(order.Id);
    }

    /// <summary>
    /// Prepares a new quote from what the customer originally asked for, with today's prices
    /// and stock. It may even pick a different warehouse. The old quote points to the new one.
    /// </summary>
    private async Task<Result<AcceptQuoteResponse>> RefreshAsync(
        CheckoutQuote quote,
        IReadOnlyList<RequestedProduct> current,
        IReadOnlyList<WarehouseStock> availability,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var fresh = CheckoutQuote.Prepare(quote.CustomerId, current, availability, now);
        if (fresh.IsFailure)
        {
            // Nothing is available anywhere any more. The old quote stays open; accepting it
            // again re-checks, so it can never slip through.
            return fresh.Error;
        }

        quote.Supersede(fresh.Value.Id, now);
        quotes.Add(fresh.Value);
        await unitOfWork.CommitAsync(cancellationToken);
        return AcceptQuoteResponse.Refreshed(fresh.Value.ToDetails());
    }
}
