using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Authentication;
using StockFlow.Api.Http;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Inventory.Application.Stock;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Controllers.Inventory;

[Route("api/stock-transfers")]
[Authorize(Policy = AuthorizationPolicies.WarehouseStaff)]
public sealed class StockTransfersController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>
    /// Moves available stock from one warehouse to another in one transaction. Returns the
    /// transfer ID.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<IdResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Transfer(TransferStockRequest request, CancellationToken cancellationToken)
    {
        var command = new TransferStockCommand(
            request.SourceWarehouseId,
            request.DestinationWarehouseId,
            request.Lines,
            CurrentUserId());
        var result = await Runner.RunAsync<TransferStockHandler, Result<Guid>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        // 200, not 201: there is no endpoint to read a transfer back yet.
        return Ok(new IdResponse(result.Value));
    }
}

/// <summary>The body of <c>POST /api/stock-transfers</c>. Who moves the stock comes from the token (A4).</summary>
public sealed record TransferStockRequest(
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    IReadOnlyList<StockLineInput> Lines);
