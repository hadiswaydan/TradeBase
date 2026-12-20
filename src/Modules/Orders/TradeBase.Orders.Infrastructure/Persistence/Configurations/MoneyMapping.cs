using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TradeBase.SharedKernel.Domain;

namespace TradeBase.Orders.Infrastructure.Persistence.Configurations;

/// <summary>
/// Money as two columns, <c>{prefix}Amount</c> and <c>{prefix}Currency</c>, exactly like
/// Catalog's product price. Orders stores three amounts (quote line price, item price, order
/// total), so the mapping is written once here.
/// </summary>
internal static class MoneyMapping
{
    public static void MapMoney(this ComplexPropertyBuilder<Money> money, string prefix)
    {
        money.Property(value => value.Amount)
            .HasColumnName(prefix + "Amount")
            .HasPrecision(18, Money.DecimalPlaces);
        money.Property(value => value.Currency)
            .HasColumnName(prefix + "Currency")
            .HasConversion(currency => currency.Code, code => new Currency(code))
            .HasMaxLength(Currency.Length)
            .IsFixedLength();
    }
}
