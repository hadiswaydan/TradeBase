using FluentValidation;
using TradeBase.BuildingBlocks.Application.Queries;
using TradeBase.BuildingBlocks.Application.Validation;
using TradeBase.Notifications.Application.Abstractions;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Notifications.Application.Queries;

// Read use cases, as in the other modules. A customer sees only their own notifications (N6).

public sealed record ListMyNotificationsQuery(Guid CustomerId, int Page = 1, int PageSize = 20);

public sealed class ListMyNotificationsValidator : AbstractValidator<ListMyNotificationsQuery>
{
    public const int MaxPageSize = 100;

    public ListMyNotificationsValidator()
    {
        RuleFor(query => query.CustomerId).NotEmpty();
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}

public sealed class ListMyNotificationsHandler(
    IValidator<ListMyNotificationsQuery> validator,
    INotificationsReadStore readStore)
{
    public async Task<Result<PagedResult<NotificationSummary>>> HandleAsync(
        ListMyNotificationsQuery query,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(query, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        return await readStore.ListForCustomerAsync(query.CustomerId, query.Page, query.PageSize, cancellationToken);
    }
}
