using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.Payments.Application.Abstractions;
using StockFlow.Payments.Application.Pay;
using StockFlow.Payments.Application.Queries;
using StockFlow.Payments.Infrastructure.Gateway;
using StockFlow.Payments.Infrastructure.IntegrationEvents;
using StockFlow.Payments.Infrastructure.Persistence;
using StockFlow.Payments.Infrastructure.Queries;

namespace StockFlow.Payments.Infrastructure;

/// <summary>The one place that wires Payments together. Same shape as the other modules.</summary>
public static class PaymentsModule
{
    /// <remarks>Needs Orders' <c>IOrderService</c>: add the Orders module too.</remarks>
    public static IServiceCollection AddPaymentsModule(this IServiceCollection services)
    {
        services.AddModuleDbContext<PaymentsDbContext>(PaymentsDbContext.Schema);

        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IPaymentsReadStore, PaymentsReadStore>();

        // What other modules hear about, through the outbox (OB2).
        services.AddSingleton<IIntegrationEventMapper, PaymentsIntegrationEventMapper>();

        // The simulation (P2). A real provider would be registered here instead.
        services.AddSingleton<IPaymentGateway, SimulatedPaymentGateway>();

        services.AddValidatorsFromAssemblyContaining<PayOrderValidator>(ServiceLifetime.Singleton);

        services.AddScoped<PayOrderHandler>();
        services.AddScoped<GetPaymentHandler>();

        return services;
    }
}
