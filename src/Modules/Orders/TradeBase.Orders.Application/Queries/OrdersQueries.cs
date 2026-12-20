using FluentValidation;
using TradeBase.BuildingBlocks.Application.Queries;
using TradeBase.BuildingBlocks.Application.Validation;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Application.Queries;

// Read use cases, as in the other modules: no aggregates, no unit of work, flat records.
// A customer only ever sees their own quotes and orders; anyone else's look like they don't exist.

public sealed class GetQuoteHandler(IOrdersReadStore readStore)
{
    public async Task<Result<QuoteDetails>> HandleAsync(Guid quoteId, Guid customerId, CancellationToken cancellationToken)
    {
        var quote = await readStore.GetQuoteAsync(quoteId, cancellationToken);
        if (quote is null || quote.CustomerId != customerId)
        {
            return OrdersApplicationErrors.QuoteNotFound(quoteId);
        }

        return quote;
    }
}

public sealed class GetOrderHandler(IOrdersReadStore readStore)
{
    public async Task<Result<OrderDetails>> HandleAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken)
    {
        var order = await readStore.GetOrderAsync(orderId, cancellationToken);
        if (order is null || order.CustomerId != customerId)
        {
            return OrdersApplicationErrors.OrderNotFound(orderId);
        }

        return order;
    }
}

public sealed record ListCustomerOrdersQuery(Guid CustomerId, int Page = 1, int PageSize = 20);

public sealed class ListCustomerOrdersValidator : AbstractValidator<ListCustomerOrdersQuery>
{
    public const int MaxPageSize = 100;

    public ListCustomerOrdersValidator()
    {
        RuleFor(query => query.CustomerId).NotEmpty();
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}

public sealed class ListCustomerOrdersHandler(IValidator<ListCustomerOrdersQuery> validator, IOrdersReadStore readStore)
{
    public async Task<Result<PagedResult<OrderSummary>>> HandleAsync(
        ListCustomerOrdersQuery query,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(query, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        return await readStore.ListCustomerOrdersAsync(query.CustomerId, query.Page, query.PageSize, cancellationToken);
    }
}

/// <summary>For the Worker: which orders to try expiring now (D3).</summary>
public sealed class ListOverdueOrdersHandler(IOrdersReadStore readStore, TimeProvider clock)
{
    public Task<IReadOnlyList<Guid>> HandleAsync(int max, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(max);
        return readStore.ListOverdueOrderIdsAsync(clock.GetUtcNow(), max, cancellationToken);
    }
}
