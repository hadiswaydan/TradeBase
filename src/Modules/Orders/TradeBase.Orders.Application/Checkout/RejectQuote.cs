using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Domain.Quotes;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Orders.Application.Checkout;

public sealed record RejectQuoteCommand(Guid QuoteId, Guid CustomerId);

/// <summary>The customer declines the offer (spec 1.3.5). Nothing was reserved, so nothing to give back.</summary>
public sealed class RejectQuoteHandler(IQuoteRepository quotes, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result> HandleAsync(RejectQuoteCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.QuoteId == Guid.Empty)
        {
            return OrdersApplicationErrors.QuoteNotFound(command.QuoteId);
        }

        var quote = await quotes.GetByIdAsync(new QuoteId(command.QuoteId), cancellationToken);
        if (quote is null || quote.CustomerId.Value != command.CustomerId)
        {
            return OrdersApplicationErrors.QuoteNotFound(command.QuoteId);
        }

        var rejected = quote.Reject(clock.GetUtcNow());
        if (rejected.IsFailure)
        {
            return rejected.Error;
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
