using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Authentication;
using StockFlow.Api.Http;
using StockFlow.BuildingBlocks.Application.Queries;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Application.Customers;
using StockFlow.Identity.Application.Queries;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Controllers.Identity;

/// <summary>Administrators looking after customer accounts.</summary>
[Route("api/customer-accounts")]
[Authorize(Policy = AuthorizationPolicies.Administrator)]
public sealed class CustomerAccountsController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>Customer accounts, optionally filtered by company name or email.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<CustomerAccountSummary>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new ListCustomerAccountsQuery(search, page, pageSize);
        var result = await Runner.RunAsync<ListCustomerAccountsHandler, Result<PagedResult<CustomerAccountSummary>>>(
            handler => handler.HandleAsync(query, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>The account's users can no longer sign in. Idempotent.</summary>
    [HttpPost("{customerId:guid}/suspend")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Suspend(Guid customerId, CancellationToken cancellationToken)
    {
        var command = new SuspendCustomerAccountCommand(customerId);
        var result = await Runner.RunAsync<SuspendCustomerAccountHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    /// <summary>Lets the account's users sign in again. Idempotent.</summary>
    [HttpPost("{customerId:guid}/reactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reactivate(Guid customerId, CancellationToken cancellationToken)
    {
        var command = new ReactivateCustomerAccountCommand(customerId);
        var result = await Runner.RunAsync<ReactivateCustomerAccountHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }
}
