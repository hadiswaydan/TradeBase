using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Fulfillment.Application.Abstractions;
using TradeBase.Fulfillment.Application.Queries;
using TradeBase.Fulfillment.Application.Shipments;
using TradeBase.Fulfillment.Infrastructure.IntegrationEvents;
using TradeBase.Fulfillment.Infrastructure.Persistence;
using TradeBase.Fulfillment.Infrastructure.Queries;

namespace TradeBase.Fulfillment.Infrastructure;

/// <summary>The one place that wires Fulfillment together. Same shape as the other modules.</summary>
public static class FulfillmentModule
{
    /// <remarks>Needs Orders' <c>IOrderService</c> and Inventory's <c>IInventoryService</c>: add those modules too.</remarks>
    public static IServiceCollection AddFulfillmentModule(this IServiceCollection services)
    {
        services.AddModuleDbContext<FulfillmentDbContext>(FulfillmentDbContext.Schema);

        services.AddScoped<IShipmentRepository, ShipmentRepository>();
        services.AddScoped<IShipmentsReadStore, ShipmentsReadStore>();

        // What other modules hear about, through the outbox (OB2).
        services.AddSingleton<IIntegrationEventMapper, FulfillmentIntegrationEventMapper>();

        services.AddValidatorsFromAssemblyContaining<CreateShipmentValidator>(ServiceLifetime.Singleton);

        services.AddScoped<CreateShipmentHandler>();
        services.AddScoped<StartPickingHandler>();
        services.AddScoped<MarkPackedHandler>();
        services.AddScoped<ShipShipmentHandler>();
        services.AddScoped<MarkDeliveredHandler>();

        services.AddScoped<ListOrdersAwaitingShipmentHandler>();
        services.AddScoped<ListShipmentsHandler>();
        services.AddScoped<GetShipmentHandler>();
        services.AddScoped<GetOrderShipmentHandler>();

        return services;
    }
}
