using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeBase.Api.Authentication;
using TradeBase.Api.Http;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Application.Checkout;
using TradeBase.Orders.Application.Queries;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Api.Controllers.Orders;

/// <summary>
/// Checkout, step by step: request a quote, read it, then accept or reject it. Customers only,
/// and always for the customer in the token (O8).
/// </summary>
[Route("api/quotes")]
[Authorize(Policy = AuthorizationPolicies.Customer)]
public sealed class QuotesController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>
    /// What the store can offer for these products right now: one warehouse, possibly fewer
    /// units than asked. Nothing is reserved yet.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<QuoteDetails>(StatusCodes.Status201Created)]
    public async Task<IActionResult> RequestQuote(RequestQuoteRequest request, CancellationToken cancellationToken)
    {
        var command = new RequestQuoteCommand(CurrentCustomerId(), request.Lines);
        var result = await Runner.RunAsync<RequestQuoteHandler, Result<QuoteDetails>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        var quote = result.Value;
        return CreatedAtAction(nameof(Get), new { quoteId = quote.QuoteId }, quote);
    }

    [HttpGet("{quoteId:guid}")]
    [ProducesResponseType<QuoteDetails>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid quoteId, CancellationToken cancellationToken)
    {
        var customerId = CurrentCustomerId();
        var result = await Runner.RunAsync<GetQuoteHandler, Result<QuoteDetails>>(
            handler => handler.HandleAsync(quoteId, customerId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Turns the quote into an order and reserves its stock. Two successful outcomes:
    /// <list type="bullet">
    /// <item>201 with the new order's ID, if the quote still holds.</item>
    /// <item>200 with a refreshed quote, if prices or stock changed since. The customer reads
    /// it and accepts that one instead.</item>
    /// </list>
    /// </summary>
    [HttpPost("{quoteId:guid}/accept")]
    [ProducesResponseType<AcceptQuoteResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<AcceptQuoteResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Accept(Guid quoteId, CancellationToken cancellationToken)
    {
        var command = new AcceptQuoteCommand(quoteId, CurrentCustomerId(), CurrentUserId());
        var result = await Runner.RunAsync<AcceptQuoteHandler, Result<AcceptQuoteResponse>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        var response = result.Value;
        if (!response.OrderPlaced)
        {
            return Ok(response);
        }

        return CreatedAtAction(nameof(OrdersController.Get), "Orders", new { orderId = response.OrderId }, response);
    }

    /// <summary>The customer doesn't want this quote. Idempotent.</summary>
    [HttpPost("{quoteId:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reject(Guid quoteId, CancellationToken cancellationToken)
    {
        var command = new RejectQuoteCommand(quoteId, CurrentCustomerId());
        var result = await Runner.RunAsync<RejectQuoteHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }
}

public sealed record RequestQuoteRequest(IReadOnlyList<CheckoutLineInput> Lines);
