using FluentValidation;
using StockFlow.SharedKernel.Results;

namespace StockFlow.BuildingBlocks.Application.Validation;

public static class ValidationExtensions
{
    public const string ValidationFailedCode = "Validation.Failed";

    /// <summary>
    /// Runs a validator and turns its outcome into a <see cref="Result"/>. Each use case calls
    /// this first, so malformed input never reaches the domain (F1).
    /// </summary>
    public static async Task<Result> ValidateToResultAsync<T>(
        this IValidator<T> validator,
        T instance,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(validator);

        var outcome = await validator.ValidateAsync(instance, cancellationToken);
        if (outcome.IsValid)
        {
            return Result.Success();
        }

        var message = string.Join(" ", outcome.Errors.Select(error => error.ErrorMessage));
        return Error.Validation(ValidationFailedCode, message);
    }
}
