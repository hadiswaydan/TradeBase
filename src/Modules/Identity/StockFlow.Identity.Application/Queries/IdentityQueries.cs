using FluentValidation;
using StockFlow.BuildingBlocks.Application.Queries;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Identity.Application.Queries;

/// <summary>"Who am I", for the signed-in user. Read-only, like every query handler.</summary>
public sealed class GetUserProfileHandler(IIdentityReadStore readStore)
{
    public async Task<Result<UserProfile>> HandleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var profile = await readStore.GetUserProfileAsync(userId, cancellationToken);
        if (profile is null)
        {
            return IdentityErrors.UserNotFound(userId);
        }

        return profile;
    }
}

public sealed record ListCustomerAccountsQuery(string? Search, int Page = 1, int PageSize = 20);

public sealed class ListCustomerAccountsValidator : AbstractValidator<ListCustomerAccountsQuery>
{
    public const int MaxPageSize = 100;

    public ListCustomerAccountsValidator()
    {
        RuleFor(query => query.Search).MaximumLength(100);
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, MaxPageSize);
    }
}

/// <summary>Administrator: all customer accounts, suspended ones included.</summary>
public sealed class ListCustomerAccountsHandler(
    IValidator<ListCustomerAccountsQuery> validator,
    IIdentityReadStore readStore)
{
    public async Task<Result<PagedResult<CustomerAccountSummary>>> HandleAsync(
        ListCustomerAccountsQuery query,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(query, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        return await readStore.ListCustomerAccountsAsync(search, query.Page, query.PageSize, cancellationToken);
    }
}

/// <summary>Administrator: every employee, inactive ones included.</summary>
public sealed class ListEmployeesHandler(IIdentityReadStore readStore)
{
    public async Task<Result<IReadOnlyList<EmployeeSummary>>> HandleAsync(CancellationToken cancellationToken)
    {
        var employees = await readStore.ListEmployeesAsync(cancellationToken);
        return Result<IReadOnlyList<EmployeeSummary>>.Success(employees);
    }
}
