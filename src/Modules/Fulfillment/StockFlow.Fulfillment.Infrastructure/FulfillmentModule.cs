using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.Fulfillment.Application.Abstractions;
using StockFlow.Fulfillment.Application.Queries;
using StockFlow.Fulfillment.Application.Shipments;
using StockFlow.Fulfillment.Infrastructure.IntegrationEvents;
using StockFlow.Fulfillment.Infrastructure.Persistence;
using StockFlow.Fulfillment.Infrastructure.Queries;

namespace StockFlow.Fulfillment.Infrastructure;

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
