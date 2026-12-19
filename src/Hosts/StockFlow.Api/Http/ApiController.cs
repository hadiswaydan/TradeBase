using Microsoft.AspNetCore.Mvc;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Identity.Contracts;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Http;

/// <summary>
/// What every StockFlow controller shares. A controller action does three things only: read the
/// request, run one use case through the <see cref="UseCaseRunner"/> (F5), and turn the result
/// into a response. Business rules never live here.
/// </summary>
[ApiController]
public abstract class ApiController(UseCaseRunner runner) : ControllerBase
{
    /// <summary>Runs a use case in its own scope and retries it after a concurrency conflict.</summary>
    protected UseCaseRunner Runner { get; } = runner;

    /// <summary>
    /// The one place an error kind becomes an HTTP status code (F1). Every failed use case goes
    /// through <see cref="ErrorResponse"/>, so the mapping can't differ between endpoints.
    /// </summary>
    public static int StatusCodeFor(ErrorKind kind)
    {
        switch (kind)
        {
            case ErrorKind.Validation:
                return StatusCodes.Status400BadRequest;
            case ErrorKind.Unauthorized:
                return StatusCodes.Status401Unauthorized;
            case ErrorKind.NotFound:
                return StatusCodes.Status404NotFound;
            case ErrorKind.Conflict:
                return StatusCodes.Status409Conflict;
            case ErrorKind.BusinessRule:
                return StatusCodes.Status422UnprocessableEntity;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown error kind.");
        }
    }

    /// <summary>
    /// A failed result as a ProblemDetails response (RFC 9457). The error's code goes in a
    /// <c>code</c> field, because clients may rely on the code but not on the message.
    /// </summary>
    protected ObjectResult ErrorResponse(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var status = StatusCodeFor(error.Kind);
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, statusCode: status, detail: error.Message);
        problem.Extensions["code"] = error.Code;

        var response = new ObjectResult(problem) { StatusCode = status };
        response.ContentTypes.Add("application/problem+json");
        return response;
    }

    /// <summary>
    /// The signed-in user's ID. Only for endpoints that require a signed-in user: there the
    /// token has already been checked, so a missing ID is a bug.
    /// </summary>
    protected Guid CurrentUserId()
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            throw new InvalidOperationException("The endpoint requires a signed-in user, but the token has no user ID.");
        }

        return userId.Value;
    }

    /// <summary>
    /// The customer the signed-in user acts for (O8). Always taken from the token, never from
    /// the request, so a customer can't act for someone else. Only for endpoints behind the
    /// Customer policy, which requires the claim.
    /// </summary>
    protected Guid CurrentCustomerId()
    {
        var customerId = User.GetCustomerId();
        if (customerId is null)
        {
            throw new InvalidOperationException("The Customer policy should have required a customer ID claim.");
        }

        return customerId.Value;
    }
}

/// <summary>The body returned when a use case creates something and only its ID is interesting.</summary>
public sealed record IdResponse(Guid Id);
