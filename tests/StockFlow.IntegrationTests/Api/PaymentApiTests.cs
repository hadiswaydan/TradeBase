using System.Net;
using System.Net.Http.Json;
using StockFlow.Api.Controllers.Payments;
using StockFlow.Orders.Application.Abstractions;
using StockFlow.Payments.Application.Abstractions;
using StockFlow.Payments.Application.Pay;
using StockFlow.Payments.Infrastructure.Gateway;

namespace StockFlow.IntegrationTests.Api;

/// <summary>
/// Paying over HTTP, against the real database: the unique indexes and the retry are what make
/// "never twice" true (D5), so these run for real rather than with fakes.
/// </summary>
public sealed class PaymentApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_successful_payment_confirms_the_order_and_keeps_the_stock_reserved()
    {
        var (customer, orderId, warehouseId, productId) = await PlaceOrderAsync(quantity: 2);

        var response = await PayAsync(customer, orderId, NewKey(), SimulatedPaymentTokens.Success);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var attempt = await response.Content.ReadFromJsonAsync<PaymentAttemptResult>();
        Assert.Equal("Succeeded", attempt!.Status);

        var order = await customer.GetFromJsonAsync<OrderDetails>($"/api/orders/{orderId}");
        Assert.Equal("Confirmed", order!.Status);

        // The reservation stays until the goods ship (Fulfillment consumes it).
        var admin = await api.AdministratorAsync();
        Assert.Equal(2, (await ApiFactory.StockOfAsync(admin, warehouseId, productId)).Reserved);
    }

    [Fact]
    public async Task A_declined_card_leaves_the_order_pending_and_a_new_try_can_succeed()
    {
        var (customer, orderId, _, _) = await PlaceOrderAsync(quantity: 1);

        var declined = await PayAsync(customer, orderId, NewKey(), SimulatedPaymentTokens.Declined);
        var first = await declined.Content.ReadFromJsonAsync<PaymentAttemptResult>();
        Assert.Equal(HttpStatusCode.OK, declined.StatusCode);
        Assert.Equal("Failed", first!.Status);
        Assert.Equal("The card was declined.", first.FailureReason);

        var order = await customer.GetFromJsonAsync<OrderDetails>($"/api/orders/{orderId}");
        Assert.Equal("PendingPayment", order!.Status);

        var retry = await PayAsync(customer, orderId, NewKey(), SimulatedPaymentTokens.Success);
        var second = await retry.Content.ReadFromJsonAsync<PaymentAttemptResult>();
        Assert.Equal("Succeeded", second!.Status);

        var payment = await customer.GetFromJsonAsync<PaymentDetails>($"/api/orders/{orderId}/payment");
        Assert.Equal("Succeeded", payment!.Status);
        Assert.Equal(["Failed", "Succeeded"], payment.Attempts.Select(a => a.Status));
    }

    [Fact]
    public async Task Resending_the_same_request_returns_the_same_attempt()
    {
        var (customer, orderId, _, _) = await PlaceOrderAsync(quantity: 1);
        var key = NewKey();

        var first = await (await PayAsync(customer, orderId, key, SimulatedPaymentTokens.Success))
            .Content.ReadFromJsonAsync<PaymentAttemptResult>();
        var again = await (await PayAsync(customer, orderId, key, SimulatedPaymentTokens.Success))
            .Content.ReadFromJsonAsync<PaymentAttemptResult>();

        Assert.Equal(first!.AttemptId, again!.AttemptId);
        var payment = await customer.GetFromJsonAsync<PaymentDetails>($"/api/orders/{orderId}/payment");
        Assert.Single(payment!.Attempts);
    }

    [Fact]
    public async Task Two_copies_of_one_request_at_the_same_moment_make_one_attempt()
    {
        var (customer, orderId, _, _) = await PlaceOrderAsync(quantity: 1);
        var key = NewKey();

        // A double click: both copies start before either has saved anything.
        var responses = await Task.WhenAll(
            PayAsync(customer, orderId, key, SimulatedPaymentTokens.Success),
            PayAsync(customer, orderId, key, SimulatedPaymentTokens.Success));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var attempts = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<PaymentAttemptResult>()));
        Assert.Equal(attempts[0]!.AttemptId, attempts[1]!.AttemptId);

        var payment = await customer.GetFromJsonAsync<PaymentDetails>($"/api/orders/{orderId}/payment");
        Assert.Single(payment!.Attempts);
    }

    [Fact]
    public async Task Paying_again_after_success_is_409()
    {
        var (customer, orderId, _, _) = await PlaceOrderAsync(quantity: 1);
        await PayAsync(customer, orderId, NewKey(), SimulatedPaymentTokens.Success);

        var response = await PayAsync(customer, orderId, NewKey(), SimulatedPaymentTokens.Success);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Payments.AlreadyPaid", await ApiFactory.ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task A_cancelled_order_cannot_be_paid()
    {
        var (customer, orderId, _, _) = await PlaceOrderAsync(quantity: 1);
        await customer.PostAsync($"/api/orders/{orderId}/cancel", content: null);

        var response = await PayAsync(customer, orderId, NewKey(), SimulatedPaymentTokens.Success);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Payments.OrderNotPayable", await ApiFactory.ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Without_an_idempotency_key_the_request_is_400()
    {
        var (customer, orderId, _, _) = await PlaceOrderAsync(quantity: 1);

        var response = await customer.PostAsJsonAsync(
            $"/api/orders/{orderId}/payment/attempts",
            new PayRequest(SimulatedPaymentTokens.Success));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Validation.Failed", await ApiFactory.ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Another_customer_cannot_pay_or_see_the_payment()
    {
        var (_, orderId, _, _) = await PlaceOrderAsync(quantity: 1);
        var stranger = await api.NewCustomerAsync();

        var pay = await PayAsync(stranger, orderId, NewKey(), SimulatedPaymentTokens.Success);
        var read = await stranger.GetAsync($"/api/orders/{orderId}/payment");

        Assert.Equal(HttpStatusCode.NotFound, pay.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
    }

    [Fact]
    public async Task Before_the_first_attempt_there_is_no_payment()
    {
        var (customer, orderId, _, _) = await PlaceOrderAsync(quantity: 1);

        var response = await customer.GetAsync($"/api/orders/{orderId}/payment");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Payments.PaymentNotFound", await ApiFactory.ReadErrorCodeAsync(response));
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    /// <summary>A product in stock, and a new customer who has ordered some of it.</summary>
    private async Task<(HttpClient Customer, Guid OrderId, Guid WarehouseId, Guid ProductId)> PlaceOrderAsync(int quantity)
    {
        var admin = await api.AdministratorAsync();
        var (productId, warehouseId) = await ApiFactory.StockAProductAsync(admin, quantity: 5);

        var customer = await api.NewCustomerAsync();
        var orderId = await ApiFactory.PlaceOrderAsync(customer, productId, quantity);
        return (customer, orderId, warehouseId, productId);
    }

    private static Task<HttpResponseMessage> PayAsync(HttpClient customer, Guid orderId, string key, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/orders/{orderId}/payment/attempts")
        {
            Content = JsonContent.Create(new PayRequest(token)),
        };
        request.Headers.Add(PaymentsController.IdempotencyKeyHeader, key);
        return customer.SendAsync(request);
    }
}
