using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Authentication;
using StockFlow.Api.Http;
using StockFlow.BuildingBlocks.Application.Queries;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Notifications.Application.Abstractions;
using StockFlow.Notifications.Application.Queries;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Controllers.Notifications;

/// <summary>
/// The emails sent to the signed-in customer's business (N6). The emails are simulated, so this
/// is where a customer, or a tester, reads them.
/// </summary>
[Route("api/notifications")]
[Authorize(Policy = AuthorizationPolicies.Customer)]
public sealed class NotificationsController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>Newest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<NotificationSummary>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new ListMyNotificationsQuery(CurrentCustomerId(), page, pageSize);
        var result = await Runner.RunAsync<ListMyNotificationsHandler, Result<PagedResult<NotificationSummary>>>(
            handler => handler.HandleAsync(query, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }
}
