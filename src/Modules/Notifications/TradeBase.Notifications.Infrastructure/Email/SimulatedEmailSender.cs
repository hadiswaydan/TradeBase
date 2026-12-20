using Microsoft.Extensions.Logging;
using TradeBase.Notifications.Application.Abstractions;

namespace TradeBase.Notifications.Infrastructure.Email;

/// <summary>
/// Pretends to send email: writes it to the log and succeeds (N4), like Payments' simulated
/// provider. To send real email, write another <see cref="IEmailSender"/> (an email service's
/// API, or SMTP) and register it instead in <c>NotificationsModule</c>.
/// </summary>
internal sealed class SimulatedEmailSender(ILogger<SimulatedEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        logger.LogInformation(
            "Simulated email to {To}: {Subject}{NewLine}{Body}",
            message.To,
            message.Subject,
            Environment.NewLine,
            message.Body);
        return Task.CompletedTask;
    }
}
