using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Notifications.Application.Abstractions;
using StockFlow.Notifications.Application.Queries;
using StockFlow.Notifications.Application.Sending;
using StockFlow.Notifications.Infrastructure.Email;
using StockFlow.Notifications.Infrastructure.Persistence;
using StockFlow.Notifications.Infrastructure.Queries;

namespace StockFlow.Notifications.Infrastructure;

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
