using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Notifications.Application.Abstractions;
using TradeBase.Notifications.Application.Queries;
using TradeBase.Notifications.Application.Sending;
using TradeBase.Notifications.Infrastructure.Email;
using TradeBase.Notifications.Infrastructure.Persistence;
using TradeBase.Notifications.Infrastructure.Queries;

namespace TradeBase.Notifications.Infrastructure;

/// <summary>The one place that wires Notifications together. Same shape as the other modules.</summary>
public static class NotificationsModule
{
    /// <remarks>
    /// Needs Identity's <c>ICustomerDirectory</c>: add the Identity module, or in a host that signs
    /// nobody in, <c>AddIdentityDirectory</c>. The handlers run where the outbox is dispatched:
    /// the Worker.
    /// </remarks>
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services)
    {
        services.AddModuleDbContext<NotificationsDbContext>(NotificationsDbContext.Schema);

        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationsReadStore, NotificationsReadStore>();

        // The simulation (N4). A real email service would be registered here instead.
        services.AddSingleton<IEmailSender, SimulatedEmailSender>();

        services.AddValidatorsFromAssemblyContaining<ListMyNotificationsValidator>(ServiceLifetime.Singleton);

        // The events Notifications reacts to (N1): OrderPlacedHandler, PaymentSucceededHandler
        // and ShipmentShippedHandler, all in Application/Sending.
        services.AddScoped<CustomerNotifier>();
        services.AddIntegrationEventHandlersFromAssemblyContaining<OrderPlacedHandler>();

        services.AddScoped<ListMyNotificationsHandler>();

        return services;
    }
}
