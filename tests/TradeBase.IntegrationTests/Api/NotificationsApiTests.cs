using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TradeBase.Api.Controllers.Fulfillment;
using TradeBase.Api.Controllers.Payments;
using TradeBase.BuildingBlocks.Application.Queries;
using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Identity.Application.Abstractions;
using TradeBase.Notifications.Application.Abstractions;
using TradeBase.Payments.Infrastructure.Gateway;

namespace TradeBase.IntegrationTests.Api;

/// <summary>
/// Notifications end to end: the API writes the events, the dispatcher the Worker runs delivers
/// them, and the customer reads the emails sent. The dispatcher is built here from the API's
/// services, because the test runs no Worker.
/// </summary>
public sealed class NotificationsApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_customer_is_emailed_when_the_order_is_placed_paid_and_shipped()
    {
        var (customer, orderId) = await ShippedOrderAsync();
        var email = (await customer.GetFromJsonAsync<UserProfile>("/api/account/me"))!.Email;

        await DispatchOutboxAsync();

        var mine = await MyNotificationsAsync(customer, orderId);
        Assert.Equal(["OrderShipped", "PaymentReceived", "OrderPlaced"], mine.Select(notification => notification.Kind));
        Assert.All(mine, notification => Assert.Equal(email, notification.Recipient));
        Assert.Contains("Tracking number: 1Z-MAIL-001", mine[0].Body, StringComparison.Ordinal);
        Assert.Contains("20.00 EUR", mine[1].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Events_delivered_again_send_nothing_new()
    {
        var (customer, orderId) = await ShippedOrderAsync();
        await DispatchOutboxAsync();

        // As if every commit marking them processed had failed (OB3): all three come again.
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var text = orderId.ToString();
            await scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Messages
                .Where(message => message.Content.Contains(text))
                .ExecuteUpdateAsync(set => set.SetProperty(message => message.ProcessedAt, (DateTimeOffset?)null));
        }

        await DispatchOutboxAsync();

        Assert.Equal(3, (await MyNotificationsAsync(customer, orderId)).Count);
    }

    [Fact]
    public async Task Customers_see_only_their_own_notifications()
    {
        var (_, orderId) = await ShippedOrderAsync();
        await DispatchOutboxAsync();

        var someoneElse = await api.NewCustomerAsync();

        Assert.Empty(await MyNotificationsAsync(someoneElse, orderId));
    }

    [Fact]
    public async Task Only_customers_have_notifications()
    {
        var anonymous = await api.Anonymous().GetAsync("/api/notifications");
        var admin = await (await api.AdministratorAsync()).GetAsync("/api/notifications");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
    }

    /// <summary>What the Worker does every few seconds: deliver one batch. Twice, to be sure every message of this test is in one.</summary>
    private async Task DispatchOutboxAsync()
    {
        var dispatcher = ActivatorUtilities.CreateInstance<OutboxDispatcher>(api.Services);
        await dispatcher.DispatchPendingAsync(CancellationToken.None);
        await dispatcher.DispatchPendingAsync(CancellationToken.None);
    }

    private static async Task<List<NotificationSummary>> MyNotificationsAsync(HttpClient customer, Guid orderId)
    {
        var page = await customer.GetFromJsonAsync<PagedResult<NotificationSummary>>("/api/notifications?pageSize=100");
        return page!.Items.Where(notification => notification.OrderId == orderId).ToList();
    }

    /// <summary>A new customer's order of 2 × 10.00 EUR, paid, then shipped by an administrator.</summary>
    private async Task<(HttpClient Customer, Guid OrderId)> ShippedOrderAsync()
    {
        var admin = await api.AdministratorAsync();
        var (productId, _) = await ApiFactory.StockAProductAsync(admin, quantity: 5);
        var customer = await api.NewCustomerAsync();
        var orderId = await ApiFactory.PlaceOrderAsync(customer, productId, quantity: 2);

        var pay = new HttpRequestMessage(HttpMethod.Post, $"/api/orders/{orderId}/payment/attempts")
        {
            Content = JsonContent.Create(new PayRequest(SimulatedPaymentTokens.Success)),
        };
        pay.Headers.Add(PaymentsController.IdempotencyKeyHeader, Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.OK, (await customer.SendAsync(pay)).StatusCode);

        var shipmentId = await ApiFactory.PostForIdAsync(admin, "/api/shipments", new CreateShipmentRequest(orderId));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/shipments/{shipmentId}/start-picking", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/shipments/{shipmentId}/pack", null)).StatusCode);
        var ship = await admin.PostAsJsonAsync($"/api/shipments/{shipmentId}/ship", new ShipRequest("1z-mail-001"));
        Assert.Equal(HttpStatusCode.NoContent, ship.StatusCode);

        return (customer, orderId);
    }
}
