using System.Net;
using System.Net.Http.Json;
using TradeBase.Api.Controllers.Inventory;
using TradeBase.Api.Controllers.Orders;
using TradeBase.Api.Http;
using TradeBase.Catalog.Application.Categories;
using TradeBase.Catalog.Application.Products;
using TradeBase.Identity.Application.Abstractions;
using TradeBase.Identity.Application.Customers;
using TradeBase.Identity.Application.SignIn;
using TradeBase.Inventory.Application.Abstractions;
using TradeBase.Inventory.Application.Stock;
using TradeBase.Inventory.Application.Warehouses;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Application.Checkout;
using TradeBase.SharedKernel.Results;

namespace TradeBase.IntegrationTests.Api;

/// <summary>
/// Calls the API over HTTP, the way a client would. These tests check what only the API adds:
/// routes, who may call what, status codes and error bodies. The rules themselves are covered
/// by each module's unit tests.
/// </summary>
public sealed class ApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_new_customer_can_register_sign_in_and_read_their_profile()
    {
        var customer = await api.NewCustomerAsync();

        var profile = await customer.GetFromJsonAsync<UserProfile>("/api/account/me");

        Assert.NotNull(profile);
        Assert.Equal("Customer", profile.Role);
    }

    [Fact]
    public async Task A_wrong_password_is_401_with_the_error_code_in_the_body()
    {
        var response = await api.Anonymous().PostAsJsonAsync(
            "/api/account/sign-in",
            new SignInCommand(ApiFactory.AdminEmail, "not the password"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Identity.InvalidCredentials", await ApiFactory.ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Invalid_input_is_400_with_the_validation_code()
    {
        var response = await api.Anonymous().PostAsJsonAsync(
            "/api/account/register",
            new RegisterCustomerCommand("not an email", ApiFactory.Password, "Acme Ltd"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Validation.Failed", await ApiFactory.ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Without_a_token_a_protected_endpoint_is_401()
    {
        var response = await api.Anonymous().GetAsync("/api/account/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_customer_may_not_call_administrator_endpoints()
    {
        var customer = await api.NewCustomerAsync();

        var response = await customer.PostAsJsonAsync(
            "/api/categories",
            new CreateCategoryCommand("Sneaky " + ApiFactory.Unique(), "Should not be created"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Anyone_can_browse_products_without_signing_in()
    {
        var response = await api.Anonymous().GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_customer_can_check_out_and_cancel_and_the_stock_follows()
    {
        var admin = await api.AdministratorAsync();
        var (productId, warehouseId) = await ApiFactory.StockAProductAsync(admin, quantity: 5);
        var customer = await api.NewCustomerAsync();

        // Request a quote for 2 units.
        var quoteResponse = await customer.PostAsJsonAsync(
            "/api/quotes",
            new RequestQuoteRequest([new CheckoutLineInput(productId, 2)]));
        Assert.Equal(HttpStatusCode.Created, quoteResponse.StatusCode);
        var quote = await quoteResponse.Content.ReadFromJsonAsync<QuoteDetails>();

        // Accept it: the order is placed and the stock reserved.
        var acceptResponse = await customer.PostAsync($"/api/quotes/{quote!.QuoteId}/accept", content: null);
        Assert.Equal(HttpStatusCode.Created, acceptResponse.StatusCode);
        var accepted = await acceptResponse.Content.ReadFromJsonAsync<AcceptQuoteResponse>();
        var orderId = accepted!.OrderId!.Value;
        Assert.EndsWith($"/api/orders/{orderId}", acceptResponse.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);

        var order = await customer.GetFromJsonAsync<OrderDetails>($"/api/orders/{orderId}");
        Assert.Equal("PendingPayment", order!.Status);
        Assert.Equal(2, (await ApiFactory.StockOfAsync(admin, warehouseId, productId)).Reserved);

        // Cancel it: the reservation is released.
        var cancelResponse = await customer.PostAsync($"/api/orders/{orderId}/cancel", content: null);
        Assert.Equal(HttpStatusCode.NoContent, cancelResponse.StatusCode);

        var stock = await ApiFactory.StockOfAsync(admin, warehouseId, productId);
        Assert.Equal(0, stock.Reserved);
        Assert.Equal(5, stock.Available);
    }

    [Fact]
    public async Task Another_customers_order_answers_404_as_if_it_did_not_exist()
    {
        var admin = await api.AdministratorAsync();
        var (productId, _) = await ApiFactory.StockAProductAsync(admin, quantity: 1);
        var owner = await api.NewCustomerAsync();
        var orderId = await ApiFactory.PlaceOrderAsync(owner, productId, quantity: 1);

        var stranger = await api.NewCustomerAsync();
        var response = await stranger.GetAsync($"/api/orders/{orderId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Orders.OrderNotFound", await ApiFactory.ReadErrorCodeAsync(response));
    }

    [Theory]
    [InlineData(ErrorKind.Validation, 400)]
    [InlineData(ErrorKind.Unauthorized, 401)]
    [InlineData(ErrorKind.NotFound, 404)]
    [InlineData(ErrorKind.Conflict, 409)]
    [InlineData(ErrorKind.BusinessRule, 422)]
    public void Each_error_kind_has_one_status_code(ErrorKind kind, int expected)
    {
        Assert.Equal(expected, ApiController.StatusCodeFor(kind));
    }
}
