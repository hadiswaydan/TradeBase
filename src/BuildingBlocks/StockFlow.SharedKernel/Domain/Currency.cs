namespace StockFlow.SharedKernel.Domain;

/// <summary>
/// An ISO 4217 currency code, such as <c>EUR</c>. Stored trimmed and upper-case, so
/// <c>"eur"</c> and <c>"EUR"</c> are the same currency and compare equal.
/// </summary>
/// <remarks>
/// StockFlow uses one configured currency (spec 1.1). Clients never send a currency; the
/// application takes it from configuration, so "wrong currency" can't happen.
/// </remarks>
public sealed record Currency
{
    public const int Length = 3;

    public Currency(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        var normalized = code.Trim().ToUpperInvariant();
        if (normalized.Length != Length || !normalized.All(char.IsAsciiLetterUpper))
        {
            throw new ArgumentException($"'{code}' is not a valid currency code. Use 3 letters, such as EUR.", nameof(code));
        }

        Code = normalized;
    }

    public string Code { get; }

    public override string ToString() => Code;
}
