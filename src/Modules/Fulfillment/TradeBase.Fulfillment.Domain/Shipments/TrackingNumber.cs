namespace TradeBase.Fulfillment.Domain.Shipments;

/// <summary>
/// The carrier's reference for a parcel, such as <c>1Z999AA10123456784</c>. Carriers use
/// different formats, so the only rules are: not blank, at most <see cref="MaxLength"/>
/// characters, stored trimmed and upper-case.
/// </summary>
/// <remarks>
/// Checkable without loading anything, so an invalid value reaching the constructor is a bug
/// and throws (F1). Validators call <see cref="IsValid"/>.
/// </remarks>
public sealed record TrackingNumber
{
    public const int MaxLength = 50;

    public TrackingNumber(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException($"A tracking number must be 1-{MaxLength} characters.", nameof(value));
        }

        Value = value.Trim().ToUpperInvariant();
    }

    public string Value { get; }

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= MaxLength;

    public override string ToString() => Value;
}
