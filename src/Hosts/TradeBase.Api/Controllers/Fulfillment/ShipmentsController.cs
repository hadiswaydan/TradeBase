using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeBase.Api.Authentication;
using TradeBase.Api.Http;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Fulfillment.Application.Abstractions;
using TradeBase.Fulfillment.Application.Queries;
using TradeBase.Fulfillment.Application.Shipments;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Api.Controllers.Fulfillment;

/// <summary>
/// The warehouse's side of an order: take a paid order from the queue, then pick, pack, ship and
/// deliver it. Each step is its own POST, like cancelling an order: each is something a person does.
/// </summary>
[Route("api/shipments")]
[Authorize(Policy = AuthorizationPolicies.WarehouseStaff)]
public sealed class ShipmentsController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>Paid orders no shipment has started yet, oldest first: the work queue.</summary>
    [HttpGet("queue")]
    [ProducesResponseType<IReadOnlyList<OrderAwaitingShipment>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Queue([FromQuery] Guid? warehouseId, CancellationToken cancellationToken)
    {
        var orders = await Runner.RunAsync<ListOrdersAwaitingShipmentHandler, IReadOnlyList<OrderAwaitingShipment>>(
            handler => handler.HandleAsync(warehouseId, cancellationToken));
        return Ok(orders);
    }

    /// <summary>Shipments, oldest first. <c>status</c> is one of Pending, Picking, Packed, Shipped, Delivered.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ShipmentDetails>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] Guid? warehouseId,
        CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<ListShipmentsHandler, Result<IReadOnlyList<ShipmentDetails>>>(
            handler => handler.HandleAsync(status, warehouseId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    [HttpGet("{shipmentId:guid}")]
    [ProducesResponseType<ShipmentDetails>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid shipmentId, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<GetShipmentHandler, Result<ShipmentDetails>>(
            handler => handler.HandleAsync(shipmentId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>Starts shipping a Confirmed order. The order becomes Processing. Returns the shipment ID.</summary>
    [HttpPost]
    [ProducesResponseType<IdResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateShipmentRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateShipmentCommand(request.OrderId, CurrentUserId());
        var result = await Runner.RunAsync<CreateShipmentHandler, Result<Guid>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return CreatedAtAction(nameof(Get), new { shipmentId = result.Value }, new IdResponse(result.Value));
    }

    /// <summary>Pending → Picking. Repeating it is harmless.</summary>
    [HttpPost("{shipmentId:guid}/start-picking")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> StartPicking(Guid shipmentId, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<StartPickingHandler, Result>(
            handler => handler.HandleAsync(shipmentId, cancellationToken));
        return NoContentOrError(result);
    }

    /// <summary>Picking → Packed. Repeating it is harmless.</summary>
    [HttpPost("{shipmentId:guid}/pack")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Pack(Guid shipmentId, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<MarkPackedHandler, Result>(
            handler => handler.HandleAsync(shipmentId, cancellationToken));
        return NoContentOrError(result);
    }

    /// <summary>
    /// Packed → Shipped, with the carrier's tracking number. The stock leaves the warehouse and
    /// the order becomes Shipped, in one transaction. Only once: a repeat is 409 (FU4).
    /// </summary>
    [HttpPost("{shipmentId:guid}/ship")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Ship(Guid shipmentId, ShipRequest request, CancellationToken cancellationToken)
    {
        var command = new ShipShipmentCommand(shipmentId, request.TrackingNumber, CurrentUserId());
        var result = await Runner.RunAsync<ShipShipmentHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        return NoContentOrError(result);
    }

    /// <summary>Shipped → Delivered, for the shipment and the order. Repeating it is harmless.</summary>
    [HttpPost("{shipmentId:guid}/deliver")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deliver(Guid shipmentId, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        var result = await Runner.RunAsync<MarkDeliveredHandler, Result>(
            handler => handler.HandleAsync(shipmentId, userId, cancellationToken));
        return NoContentOrError(result);
    }

    private IActionResult NoContentOrError(Result result)
    {
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }
}

/// <summary>The body of <c>POST /api/shipments</c>. Who starts it comes from the token (A4).</summary>
public sealed record CreateShipmentRequest(Guid OrderId);

/// <summary>The body of <c>POST /api/shipments/{id}/ship</c>.</summary>
public sealed record ShipRequest(string TrackingNumber);
