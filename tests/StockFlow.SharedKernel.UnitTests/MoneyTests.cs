using StockFlow.SharedKernel.Domain;

namespace StockFlow.SharedKernel.UnitTests;

public class MoneyTests
{
    private static readonly Currency Eur = new("EUR");

    [Theory]
    [InlineData("eur")]
    [InlineData(" EUR ")]
    [InlineData("Eur")]
    public void Currency_IsNormalized_SoSpellingsCompareEqual(string code)
    {
        Assert.Equal(Eur, new Currency(code));
    }

    [Theory]
    [InlineData("")]
    [InlineData("EU")]
    [InlineData("EURO")]
    [InlineData("E1R")]
    public void Currency_MustBeThreeLetters(string code)
    {
        Assert.Throws<ArgumentException>(() => new Currency(code));
    }

    [Fact]
    public void Money_WithTheSameAmountAndCurrency_IsEqual()
    {
        Assert.Equal(new Money(10.00m, Eur), new Money(10m, new Currency("eur")));
    }

    [Fact]
    public void Money_InDifferentCurrencies_IsNotEqual()
    {
        Assert.NotEqual(new Money(10m, Eur), new Money(10m, new Currency("USD")));
    }

    [Fact]
    public void Money_CanBeZero()
    {
        Assert.Equal(0m, new Money(0m, Eur).Amount);
    }

    [Fact]
    public void Money_CannotBeNegative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(-0.01m, Eur));
    }

    [Theory]
    [InlineData("10.505")]
    [InlineData("0.001")]
    public void Money_WithMoreThanTwoDecimals_IsRejected_NotRounded(string amount)
    {
        var value = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(Money.HasValidPrecision(value));
        Assert.Throws<ArgumentException>(() => new Money(value, Eur));
    }

    [Theory]
    [InlineData("10")]
    [InlineData("10.5")]
    [InlineData("10.50")]
    [InlineData("10.500")]
    public void Money_WithAtMostTwoSignificantDecimals_IsAccepted(string amount)
    {
        var value = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);

        Assert.True(Money.HasValidPrecision(value));
    }
}
