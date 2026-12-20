using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Payments.Application.Abstractions;
using TradeBase.Payments.Application.Pay;
using TradeBase.Payments.Application.Queries;
using TradeBase.Payments.Infrastructure.Gateway;
using TradeBase.Payments.Infrastructure.IntegrationEvents;
using TradeBase.Payments.Infrastructure.Persistence;
using TradeBase.Payments.Infrastructure.Queries;

namespace TradeBase.Payments.Infrastructure;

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
