using System.Text.RegularExpressions;

namespace StockFlow.Catalog.Domain.Products;

/// <summary>
/// Stock Keeping Unit: the business identity of a product, such as <c>KB-001</c>.
/// Stored trimmed and upper-case, so <c>" kb-001"</c> and <c>"KB-001"</c> are the same SKU.
/// </summary>
/// <remarks>
/// The format can be checked without loading anything, so an invalid SKU reaching the
/// constructor is a bug and throws (F1). Validators call <see cref="IsValid"/>.
/// Uniqueness can't be checked here: the application layer checks it, a unique index
/// guarantees it (D6).
/// </remarks>
public sealed partial record Sku
{
    public const int MinLength = 2;
    public const int MaxLength = 32;

    public Sku(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var normalized = Normalize(value);
        if (!HasValidFormat(normalized))
        {
            throw new ArgumentException(
                $"'{value}' is not a valid SKU. Use {MinLength}-{MaxLength} letters or digits, optionally separated by single hyphens.",
                nameof(value));
        }

        Value = normalized;
    }

    public string Value { get; }

    public static bool IsValid(string? value) => value is not null && HasValidFormat(Normalize(value));

    public override string ToString() => Value;

    private static string Normalize(string value) => value.Trim().ToUpperInvariant();

    private static bool HasValidFormat(string normalized) =>
        normalized.Length is >= MinLength and <= MaxLength && Format().IsMatch(normalized);

    [GeneratedRegex("^[A-Z0-9]+(-[A-Z0-9]+)*$")]
    private static partial Regex Format();
}
