using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Authentication;
using StockFlow.Api.Http;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Payments.Application.Abstractions;
using StockFlow.Payments.Application.Pay;
using StockFlow.Payments.Application.Queries;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Controllers.Payments;

/// <summary>
/// Paying one of the customer's orders. An order has one payment; each try is an attempt under
/// it (D5), so the routes follow that shape.
/// </summary>
[Route("api/orders/{orderId:guid}/payment")]
[Authorize(Policy = AuthorizationPolicies.Customer)]
public sealed class PaymentsController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>The name of the header that carries the client's idempotency key (P5).</summary>
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    /// <summary>The payment and every attempt so far. 404 until the first attempt.</summary>
    [HttpGet]
    [ProducesResponseType<PaymentDetails>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid orderId, CancellationToken cancellationToken)
    {
        var customerId = CurrentCustomerId();
        var result = await Runner.RunAsync<GetPaymentHandler, Result<PaymentDetails>>(
            handler => handler.HandleAsync(orderId, customerId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// One try at paying. Send a new <c>Idempotency-Key</c> for each try, and the same one when
    /// resending a request whose answer got lost: that returns the stored answer and charges
    /// nothing. A declined card is 200 with <c>"status": "Failed"</c>: the attempt was made and
    /// recorded, and the customer may try again until the deadline (P4).
    /// </summary>
    [HttpPost("attempts")]
    [ProducesResponseType<PaymentAttemptResult>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Pay(
        Guid orderId,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        PayRequest request,
        CancellationToken cancellationToken)
    {
        // A missing header becomes "", which the validator rejects with the usual 400 body.
        var command = new PayOrderCommand(orderId, CurrentCustomerId(), CurrentUserId(), idempotencyKey ?? string.Empty, request.PaymentToken);
        var result = await Runner.RunAsync<PayOrderHandler, Result<PaymentAttemptResult>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }
}

/// <param name="PaymentToken">
/// Stands for the customer's card. The simulation accepts <c>sim_success</c>,
/// <c>sim_declined</c> and <c>sim_insufficient_funds</c>.
/// </param>
public sealed record PayRequest(string PaymentToken);
