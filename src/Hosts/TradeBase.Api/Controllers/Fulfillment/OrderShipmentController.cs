using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeBase.Api.Authentication;
using TradeBase.Api.Http;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Fulfillment.Application.Abstractions;
using TradeBase.Fulfillment.Application.Queries;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Api.Controllers.Fulfillment;

/// <summary>The customer's view: where is my parcel? Read-only; staff move shipments along.</summary>
[Route("api/orders/{orderId:guid}/shipment")]
[Authorize(Policy = AuthorizationPolicies.Customer)]
public sealed class OrderShipmentController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>The shipment of one of the customer's orders, with its tracking number once shipped. 404 until it exists.</summary>
    [HttpGet]
    [ProducesResponseType<ShipmentDetails>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid orderId, CancellationToken cancellationToken)
    {
        var customerId = CurrentCustomerId();
        var result = await Runner.RunAsync<GetOrderShipmentHandler, Result<ShipmentDetails>>(
            handler => handler.HandleAsync(orderId, customerId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }
}
