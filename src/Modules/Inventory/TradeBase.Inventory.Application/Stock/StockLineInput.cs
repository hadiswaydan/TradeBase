using FluentValidation;

namespace TradeBase.Inventory.Application.Stock;

/// <summary>One product and quantity in a receipt or transfer, as primitives from the API.</summary>
public sealed record StockLineInput(Guid ProductId, int Quantity);

/// <summary>
/// Rules every list of stock lines must follow. A validator for the whole list, plugged into the
/// receipt and transfer validators with <c>SetValidator</c>, so the rules are written once.
/// </summary>
internal sealed class StockLinesValidator : AbstractValidator<IReadOnlyList<StockLineInput>>
{
    public const int MaxLines = 100;

    public StockLinesValidator()
    {
        RuleFor(lines => lines)
            .Must(lines => lines.Count <= MaxLines)
            .WithMessage($"At most {MaxLines} lines are allowed.")
            .Must(lines => lines.Select(line => line.ProductId).Distinct().Count() == lines.Count)
            .WithMessage("Each product can appear only once.")
            .OverridePropertyName("Lines");

        RuleForEach(lines => lines)
            .ChildRules(line =>
            {
                line.RuleFor(item => item.ProductId).NotEmpty();
                line.RuleFor(item => item.Quantity).GreaterThan(0);
            })
            .OverridePropertyName("Lines");
    }
}
