using System.Text.RegularExpressions;

namespace TradeBase.Inventory.Domain.Warehouses;

/// <summary>
/// The short, human-readable code of a warehouse, such as <c>AMS-01</c>.
/// Stored trimmed and upper-case, so <c>" ams-01 "</c> and <c>"AMS-01"</c> are the same code.
/// </summary>
/// <remarks>
/// The format is a rule a validator can check without loading anything, so an invalid code
/// reaching the constructor is a bug and throws (F1). Request validators call
/// <see cref="IsValid"/>, so the rule exists in one place only.
/// Uniqueness can't be checked here: like SKU (D6), the application layer checks it and a unique
/// index guarantees it.
/// </remarks>
public sealed partial record WarehouseCode
{
    public const int MinLength = 2;
    public const int MaxLength = 20;

    public WarehouseCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var normalized = Normalize(value);
        if (!HasValidFormat(normalized))
        {
            throw new ArgumentException(
                $"'{value}' is not a valid warehouse code. Use {MinLength}-{MaxLength} letters or digits, optionally separated by single hyphens.",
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

    // Letter/digit groups separated by single hyphens: "AMS-01" yes, "-AMS", "AMS--01", "AMS_01" no.
    [GeneratedRegex("^[A-Z0-9]+(-[A-Z0-9]+)*$")]
    private static partial Regex Format();
}
