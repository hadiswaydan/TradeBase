using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeBase.Api.Authentication;
using TradeBase.Api.Http;
using TradeBase.BuildingBlocks.Application.Queries;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Notifications.Application.Abstractions;
using TradeBase.Notifications.Application.Queries;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Api.Controllers.Notifications;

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
