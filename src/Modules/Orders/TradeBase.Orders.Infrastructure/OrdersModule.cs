using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Application.Checkout;
using TradeBase.Orders.Application.Orders;
using TradeBase.Orders.Application.Queries;
using TradeBase.Orders.Contracts;
using TradeBase.Orders.Infrastructure.Contracts;
using TradeBase.Orders.Infrastructure.IntegrationEvents;
using TradeBase.Orders.Infrastructure.Persistence;
using TradeBase.Orders.Infrastructure.Queries;

namespace TradeBase.Orders.Infrastructure;

/// <summary>The one place that wires Orders together. Same shape as the other modules.</summary>
public static class OrdersModule
{
    /// <remarks>
    /// Needs Catalog's <c>IProductCatalog</c> and Inventory's <c>IInventoryService</c>: add those
    /// modules too.
    /// </remarks>
    public static IServiceCollection AddOrdersModule(this IServiceCollection services)
    {
        services.AddModuleDbContext<OrdersDbContext>(OrdersDbContext.Schema);

        services.AddScoped<IQuoteRepository, QuoteRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrdersReadStore, OrdersReadStore>();

        // What other modules hear about, through the outbox (OB2).
        services.AddSingleton<IIntegrationEventMapper, OrdersIntegrationEventMapper>();

        // The public contract Payments and Fulfillment call.
        services.AddScoped<IOrderService, OrderService>();

        services.AddValidatorsFromAssemblyContaining<RequestQuoteValidator>(ServiceLifetime.Singleton);

        // Customer use cases.
        services.AddScoped<RequestQuoteHandler>();
        services.AddScoped<AcceptQuoteHandler>();
        services.AddScoped<RejectQuoteHandler>();
        services.AddScoped<CancelOrderHandler>();

        // Worker.
        services.AddScoped<ExpireOrderHandler>();
        services.AddScoped<ListOverdueOrdersHandler>();

        // Reached only through IOrderService.
        services.AddScoped<ConfirmOrderPaymentHandler>();
        services.AddScoped<StartOrderProcessingHandler>();
        services.AddScoped<MarkOrderShippedHandler>();
        services.AddScoped<MarkOrderDeliveredHandler>();

        // Queries.
        services.AddScoped<GetQuoteHandler>();
        services.AddScoped<GetOrderHandler>();
        services.AddScoped<ListCustomerOrdersHandler>();

        return services;
    }
}
