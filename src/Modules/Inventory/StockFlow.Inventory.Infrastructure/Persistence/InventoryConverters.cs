using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StockFlow.Inventory.Domain.Balances;
using StockFlow.Inventory.Domain.Common;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.Inventory.Domain.Reservations;
using StockFlow.Inventory.Domain.Transfers;

namespace StockFlow.Inventory.Infrastructure.Persistence;

// Inventory's own value types, stored as plain columns. Used by InventoryDbContext's conventions.
// Reading goes through the constructors, so a corrupt row (an empty ID, a zero quantity) fails
// loudly on load instead of producing an invalid object.

internal sealed class InventoryBalanceIdConverter()
    : ValueConverter<InventoryBalanceId, Guid>(id => id.Value, value => new InventoryBalanceId(value));

internal sealed class ReservationIdConverter()
    : ValueConverter<ReservationId, Guid>(id => id.Value, value => new ReservationId(value));

internal sealed class TransferIdConverter()
    : ValueConverter<TransferId, Guid>(id => id.Value, value => new TransferId(value));

internal sealed class MovementIdConverter()
    : ValueConverter<MovementId, Guid>(id => id.Value, value => new MovementId(value));

internal sealed class QuantityConverter()
    : ValueConverter<Quantity, int>(quantity => quantity.Value, value => new Quantity(value));
