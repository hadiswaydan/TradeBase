using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TradeBase.SharedKernel.Ids;

namespace TradeBase.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Teaches EF Core, once per DbContext, to store every SharedKernel ID as a plain GUID column.
/// A module calls this from <c>ConfigureConventions</c>, and then never has to write
/// <c>HasConversion</c> for these IDs again, on any property of any entity.
/// </summary>
public static class SharedIdConversions
{
    public static ModelConfigurationBuilder AddSharedIdConversions(this ModelConfigurationBuilder configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        configuration.Properties<ProductId>().HaveConversion<ProductIdConverter>();
        configuration.Properties<OrderId>().HaveConversion<OrderIdConverter>();
        configuration.Properties<WarehouseId>().HaveConversion<WarehouseIdConverter>();
        configuration.Properties<CustomerId>().HaveConversion<CustomerIdConverter>();
        configuration.Properties<UserId>().HaveConversion<UserIdConverter>();
        return configuration;
    }
}

public sealed class ProductIdConverter() : ValueConverter<ProductId, Guid>(id => id.Value, value => new ProductId(value));

public sealed class OrderIdConverter() : ValueConverter<OrderId, Guid>(id => id.Value, value => new OrderId(value));

public sealed class WarehouseIdConverter() : ValueConverter<WarehouseId, Guid>(id => id.Value, value => new WarehouseId(value));

public sealed class CustomerIdConverter() : ValueConverter<CustomerId, Guid>(id => id.Value, value => new CustomerId(value));

public sealed class UserIdConverter() : ValueConverter<UserId, Guid>(id => id.Value, value => new UserId(value));
