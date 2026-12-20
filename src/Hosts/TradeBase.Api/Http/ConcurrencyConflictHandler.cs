using Microsoft.AspNetCore.Diagnostics;
using TradeBase.BuildingBlocks.Application.Persistence;

namespace TradeBase.Api.Http;

/// <summary>
/// Turns a <see cref="ConcurrencyConflictException"/> that survived every retry into 409
/// Conflict (F5). The <see cref="UseCaseRunner"/> already tried three times, so the data is
/// changing very fast; the client may simply try again.
/// </summary>
/// <remarks>
/// Every other exception is a bug and is not handled here: the exception handler middleware
/// logs it and answers 500 with a ProblemDetails body that hides the details.
/// </remarks>
internal sealed class ConcurrencyConflictHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ConcurrencyConflictException)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;

        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
        };
        context.ProblemDetails.Detail = "The data was changed by someone else at the same time. Please try again.";
        context.ProblemDetails.Extensions["code"] = "ConcurrencyConflict";

        return await problemDetails.TryWriteAsync(context);
    }
}
