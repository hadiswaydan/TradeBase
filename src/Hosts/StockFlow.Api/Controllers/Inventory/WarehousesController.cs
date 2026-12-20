using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Authentication;
using StockFlow.Api.Http;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Application.Queries;
using StockFlow.Inventory.Application.Stock;
using StockFlow.Inventory.Application.Warehouses;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Controllers.Inventory;

/// <summary>
/// Warehouses and the stock in them. Warehouse staff do the daily work (look at stock, receive
/// deliveries); administrators set warehouses up (A3).
/// </summary>
[Route("api/warehouses")]
[Authorize(Policy = AuthorizationPolicies.WarehouseStaff)]
public sealed class WarehousesController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>Every warehouse, active or not, by priority.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<WarehouseSummary>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        // Listing can't fail, so this handler returns the list itself rather than a Result.
        var warehouses = await Runner.RunAsync<ListWarehousesHandler, IReadOnlyList<WarehouseSummary>>(
            handler => handler.HandleAsync(cancellationToken));

        return Ok(warehouses);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.Administrator)]
    [ProducesResponseType<IdResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterWarehouseCommand command, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<RegisterWarehouseHandler, Result<Guid>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return CreatedAtAction(nameof(GetStock), new { warehouseId = result.Value }, new IdResponse(result.Value));
    }

    /// <summary>Renames the warehouse or changes its priority. The code never changes.</summary>
    [HttpPut("{warehouseId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.Administrator)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid warehouseId, UpdateWarehouseRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateWarehouseCommand(warehouseId, request.Name, request.Priority);
        var result = await Runner.RunAsync<UpdateWarehouseHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    /// <summary>The warehouse takes no new reservations; it can still receive stock (I2). Idempotent.</summary>
    [HttpPost("{warehouseId:guid}/deactivate")]
    [Authorize(Policy = AuthorizationPolicies.Administrator)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(Guid warehouseId, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<DeactivateWarehouseHandler, Result>(
            handler => handler.HandleAsync(warehouseId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    [HttpPost("{warehouseId:guid}/activate")]
    [Authorize(Policy = AuthorizationPolicies.Administrator)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Activate(Guid warehouseId, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<ActivateWarehouseHandler, Result>(
            handler => handler.HandleAsync(warehouseId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    /// <summary>On hand, reserved and available for every product stocked in the warehouse.</summary>
    [HttpGet("{warehouseId:guid}/stock")]
    [ProducesResponseType<IReadOnlyList<StockLevel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStock(Guid warehouseId, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<GetWarehouseStockHandler, Result<IReadOnlyList<StockLevel>>>(
            handler => handler.HandleAsync(warehouseId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>The audit trail of one product in one warehouse.</summary>
    [HttpGet("{warehouseId:guid}/products/{productId:guid}/movements")]
    [ProducesResponseType<IReadOnlyList<MovementEntry>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMovements(Guid warehouseId, Guid productId, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<GetMovementsHandler, Result<IReadOnlyList<MovementEntry>>>(
            handler => handler.HandleAsync(warehouseId, productId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>A delivery arrived. Returns the receipt ID that groups its movements.</summary>
    [HttpPost("{warehouseId:guid}/receipts")]
    [ProducesResponseType<IdResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReceiveStock(Guid warehouseId, ReceiveStockRequest request, CancellationToken cancellationToken)
    {
        var command = new ReceiveStockCommand(warehouseId, request.Lines, CurrentUserId());
        var result = await Runner.RunAsync<ReceiveStockHandler, Result<Guid>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        // 200, not 201: a receipt is only an ID grouping movements, there is nothing to GET at a URL.
        return Ok(new IdResponse(result.Value));
    }
}

public sealed record UpdateWarehouseRequest(string Name, int Priority);

public sealed record ReceiveStockRequest(IReadOnlyList<StockLineInput> Lines);
