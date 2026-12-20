namespace TradeBase.Payments.Domain.Payments;

/// <summary>
/// The client's name for one payment attempt (D5). The client sends the <b>same</b> key when it
/// resends the same request (a timeout, a double click) and a <b>new</b> key when the customer
/// deliberately tries again. Usually a GUID the client generates, but any short text works.
/// </summary>
/// <remarks>
/// Like <c>Sku</c>, the format can be checked without loading anything, so an invalid key
/// reaching the constructor is a bug and throws (F1). Validators call <see cref="IsValid"/>.
/// </remarks>
public sealed record IdempotencyKey
{
    public const int MaxLength = 100;

    public IdempotencyKey(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException($"An idempotency key must be 1-{MaxLength} characters.", nameof(value));
        }

        Value = value.Trim();
    }

    public string Value { get; }

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= MaxLength;

    public override string ToString() => Value;
}
