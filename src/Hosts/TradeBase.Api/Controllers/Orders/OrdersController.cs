using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeBase.Api.Authentication;
using TradeBase.Api.Http;
using TradeBase.BuildingBlocks.Application.Queries;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Application.Orders;
using TradeBase.Orders.Application.Queries;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Api.Controllers.Orders;

/// <summary>
/// The signed-in customer's own orders. Someone else's order answers 404, as if it didn't
/// exist (O8). Orders are created by accepting a quote, not here.
/// </summary>
[Route("api/orders")]
[Authorize(Policy = AuthorizationPolicies.Customer)]
public sealed class OrdersController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>Newest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<OrderSummary>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new ListCustomerOrdersQuery(CurrentCustomerId(), page, pageSize);
        var result = await Runner.RunAsync<ListCustomerOrdersHandler, Result<PagedResult<OrderSummary>>>(
            handler => handler.HandleAsync(query, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>The order with its items and status history.</summary>
    [HttpGet("{orderId:guid}")]
    [ProducesResponseType<OrderDetails>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid orderId, CancellationToken cancellationToken)
    {
        var customerId = CurrentCustomerId();
        var result = await Runner.RunAsync<GetOrderHandler, Result<OrderDetails>>(
            handler => handler.HandleAsync(orderId, customerId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>Cancels an unpaid order and releases its stock. Cancelling twice succeeds.</summary>
    [HttpPost("{orderId:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Cancel(Guid orderId, CancellationToken cancellationToken)
    {
        var command = new CancelOrderCommand(orderId, CurrentCustomerId(), CurrentUserId());
        var result = await Runner.RunAsync<CancelOrderHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }
}
