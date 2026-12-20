using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TradeBase.Orders.Domain.Orders;
using TradeBase.Orders.Domain.Quotes;

namespace TradeBase.Orders.Infrastructure.Persistence;

// Orders' own ID types, stored as plain GUID columns. Used by OrdersDbContext's conventions.

internal sealed class QuoteIdConverter()
    : ValueConverter<QuoteId, Guid>(id => id.Value, value => new QuoteId(value));

internal sealed class OrderItemIdConverter()
    : ValueConverter<OrderItemId, Guid>(id => id.Value, value => new OrderItemId(value));
