using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StockFlow.Identity.Domain.Users;

namespace StockFlow.Identity.Infrastructure.Persistence;

/// <summary>Stores a <see cref="UserId"/> as a plain GUID, like the shared IDs.</summary>
internal sealed class UserIdConverter() : ValueConverter<UserId, Guid>(id => id.Value, value => new UserId(value));
