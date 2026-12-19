using StockFlow.SharedKernel.Domain;

namespace StockFlow.Payments.UnitTests;

/// <summary>Shared building blocks so each test shows only what matters to it.</summary>
internal static class TestData
{
    /// <summary>A fixed point in time. Domain methods take <c>now</c> as a parameter (F3).</summary>
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    public static readonly Currency Euro = new("EUR");

    public static Money Eur(decimal amount) => new(amount, Euro);

    public static string NewKey() => Guid.NewGuid().ToString();
}
