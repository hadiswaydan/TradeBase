using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Contracts;
using StockFlow.Inventory.Contracts;
using StockFlow.Orders.Application.Abstractions;
using StockFlow.Orders.Domain.Quotes;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Orders.Application.Checkout;

/// <summary>One product and quantity the customer wants, as primitives from the API.</summary>
public sealed record CheckoutLineInput(Guid ProductId, int Quantity);

/// <param name="CustomerId">From the signed-in user, once Identity exists; never from the request body.</param>
public sealed record RequestQuoteCommand(Guid CustomerId, IReadOnlyList<CheckoutLineInput> Lines);

public sealed class RequestQuoteValidator : AbstractValidator<RequestQuoteCommand>
{
    public const int MaxLines = 100;

    public RequestQuoteValidator()
    {
        RuleFor(command => command.CustomerId).NotEmpty();
        RuleFor(command => command.Lines)
            .NotEmpty()
            .Must(lines => lines.Count <= MaxLines)
            .WithMessage($"At most {MaxLines} lines are allowed.")
            .Must(lines => lines.Select(line => line.ProductId).Distinct().Count() == lines.Count)
            .WithMessage("Each product can appear only once.");
        RuleForEach(command => command.Lines).ChildRules(line =>
        {
            line.RuleFor(item => item.ProductId).NotEmpty();
            line.RuleFor(item => item.Quantity).GreaterThan(0);
        });
    }
}

/// <summary>
/// Checkout, step 1 (spec section 6): the customer says what they want; StockFlow picks the
/// warehouse, works out what it can offer at today's prices, and saves that as a quote valid
/// for five minutes. Nothing is reserved.
/// </summary>
public sealed class RequestQuoteHandler(
    IValidator<RequestQuoteCommand> validator,
    IProductCatalog catalog,
    IInventoryService inventory,
    IQuoteRepository quotes,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<QuoteDetails>> HandleAsync(RequestQuoteCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var lines = command.Lines.Select(line => (ProductId: new ProductId(line.ProductId), line.Quantity)).ToList();
        var requested = await CheckoutData.DescribeAsync(catalog, lines, cancellationToken);
        if (requested.IsFailure)
        {
            return requested.Error;
        }

        var productIds = lines.Select(line => line.ProductId).ToList();
        var availability = await CheckoutData.AvailabilityAsync(inventory, productIds, cancellationToken);

        var quote = CheckoutQuote.Prepare(new CustomerId(command.CustomerId), requested.Value, availability, clock.GetUtcNow());
        if (quote.IsFailure)
        {
            return quote.Error;
        }

        quotes.Add(quote.Value);
        await unitOfWork.CommitAsync(cancellationToken);
        return quote.Value.ToDetails();
    }
}
