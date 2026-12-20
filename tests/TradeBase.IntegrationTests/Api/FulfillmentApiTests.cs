using System.Net;
using System.Net.Http.Json;
using TradeBase.Api.Controllers.Fulfillment;
using TradeBase.Api.Controllers.Payments;
using TradeBase.Api.Http;
using TradeBase.Fulfillment.Application.Abstractions;
using TradeBase.Fulfillment.Application.Queries;
using TradeBase.Fulfillment.Contracts.IntegrationEvents;
using TradeBase.Identity.Application.Abstractions;
using TradeBase.IntegrationTests.Outbox;
using TradeBase.Inventory.Application.Abstractions;
using TradeBase.Orders.Application.Abstractions;
using TradeBase.Orders.Contracts.IntegrationEvents;
using TradeBase.Payments.Contracts.IntegrationEvents;
using TradeBase.Payments.Infrastructure.Gateway;

namespace TradeBase.IntegrationTests.Api;

/// <summary>
/// From a paid order to a delivered parcel, over HTTP and against the real database. Shipping
/// spans three modules in one transaction (D2), so it runs for real rather than with fakes.
/// </summary>
public sealed class FulfillmentApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_paid_order_goes_from_the_queue_to_delivered()
    {
        var paid = await PaidOrderAsync(quantity: 2);
        var admin = await api.AdministratorAsync();

        // In the queue while no shipment has started.
        var queue = await admin.GetFromJsonAsync<List<OrderAwaitingShipment>>($"/api/shipments/queue?warehouseId={paid.WarehouseId}");
        var waiting = Assert.Single(queue!);
        Assert.Equal(paid.OrderId, waiting.OrderId);

        // Create: the order becomes Processing and leaves the queue.
        var created = await admin.PostAsJsonAsync("/api/shipments", new CreateShipmentRequest(paid.OrderId));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var shipmentId = (await created.Content.ReadFromJsonAsync<IdResponse>())!.Id;
        Assert.Equal("Processing", await OrderStatusAsync(paid.Customer, paid.OrderId));
        Assert.Empty((await admin.GetFromJsonAsync<List<OrderAwaitingShipment>>($"/api/shipments/queue?warehouseId={paid.WarehouseId}"))!);

        // Pick and pack: warehouse detail only, the order doesn't change.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/shipments/{shipmentId}/start-picking", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/shipments/{shipmentId}/pack", null)).StatusCode);
        Assert.Equal("Processing", await OrderStatusAsync(paid.Customer, paid.OrderId));

        // Ship: stock leaves the warehouse and the order becomes Shipped, together.
        var ship = await admin.PostAsJsonAsync($"/api/shipments/{shipmentId}/ship", new ShipRequest("1z-test-001"));
        Assert.Equal(HttpStatusCode.NoContent, ship.StatusCode);
        Assert.Equal("Shipped", await OrderStatusAsync(paid.Customer, paid.OrderId));
        var stock = await ApiFactory.StockOfAsync(admin, paid.WarehouseId, paid.ProductId);
        Assert.Equal(3, stock.OnHand);
        Assert.Equal(0, stock.Reserved);

        // The customer sees the tracking number.
        var mine = await paid.Customer.GetFromJsonAsync<ShipmentDetails>($"/api/orders/{paid.OrderId}/shipment");
        Assert.Equal("Shipped", mine!.Status);
        Assert.Equal("1Z-TEST-001", mine.TrackingNumber);

        // Deliver.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/shipments/{shipmentId}/deliver", null)).StatusCode);
        Assert.Equal("Delivered", await OrderStatusAsync(paid.Customer, paid.OrderId));
        var delivered = await admin.GetFromJsonAsync<ShipmentDetails>($"/api/shipments/{shipmentId}");
        Assert.Equal("Delivered", delivered!.Status);
        Assert.NotNull(delivered.DeliveredAt);

        // Every step records who took it (O7): the customer's user placed and paid, the employee
        // started, shipped and delivered. The stock movements name the employee too.
        var customerUser = (await paid.Customer.GetFromJsonAsync<UserProfile>("/api/account/me"))!.UserId;
        var employee = (await admin.GetFromJsonAsync<UserProfile>("/api/account/me"))!.UserId;
        var order = await paid.Customer.GetFromJsonAsync<OrderDetails>($"/api/orders/{paid.OrderId}");
        Assert.Equal(
            [$"user:{customerUser}", $"user:{customerUser}", $"user:{employee}", $"user:{employee}", $"user:{employee}"],
            order!.History.Select(entry => entry.ChangedBy));
        var movements = await admin.GetFromJsonAsync<List<MovementEntry>>(
            $"/api/warehouses/{paid.WarehouseId}/products/{paid.ProductId}/movements");
        Assert.All(movements!, movement => Assert.Equal(employee, movement.PerformedBy));

        // Each module told the others what happened, through the outbox (OB2): placed by
        // Orders, paid by Payments, shipped with its tracking number by Fulfillment.
        var events = await OutboxContents.EventsMentioningAsync(api.Services, paid.OrderId);
        Assert.Equal(3, events.Count);
        Assert.IsType<OrderPlacedIntegrationEvent>(events[0]);
        Assert.IsType<PaymentSucceededIntegrationEvent>(events[1]);
        var shipped = Assert.IsType<ShipmentShippedIntegrationEvent>(events[2]);
        Assert.Equal((shipmentId, "1Z-TEST-001"), (shipped.ShipmentId, shipped.TrackingNumber));
    }

    [Fact]
    public async Task An_unpaid_order_cannot_be_shipped()
    {
        var admin = await api.AdministratorAsync();
        var (productId, _) = await ApiFactory.StockAProductAsync(admin, quantity: 5);
        var customer = await api.NewCustomerAsync();
        var orderId = await ApiFactory.PlaceOrderAsync(customer, productId, quantity: 1);

        var response = await admin.PostAsJsonAsync("/api/shipments", new CreateShipmentRequest(orderId));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Fulfillment.OrderNotReadyToShip", await ApiFactory.ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task Two_clerks_creating_the_same_shipment_at_once_make_one()
    {
        var paid = await PaidOrderAsync(quantity: 1);
        var admin = await api.AdministratorAsync();

        var responses = await Task.WhenAll(
            admin.PostAsJsonAsync("/api/shipments", new CreateShipmentRequest(paid.OrderId)),
            admin.PostAsJsonAsync("/api/shipments", new CreateShipmentRequest(paid.OrderId)));

        var statuses = responses.Select(response => response.StatusCode).OrderBy(status => status).ToList();
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], statuses);
    }

    [Fact]
    public async Task Two_clerks_shipping_the_same_parcel_at_once_take_the_stock_out_once()
    {
        var paid = await PaidOrderAsync(quantity: 2);
        var admin = await api.AdministratorAsync();
        var shipmentId = await PackedShipmentAsync(admin, paid.OrderId);

        var responses = await Task.WhenAll(
            admin.PostAsJsonAsync($"/api/shipments/{shipmentId}/ship", new ShipRequest("1Z-RACE-A")),
            admin.PostAsJsonAsync($"/api/shipments/{shipmentId}/ship", new ShipRequest("1Z-RACE-B")));

        var statuses = responses.Select(response => response.StatusCode).OrderBy(status => status).ToList();
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], statuses);
        var stock = await ApiFactory.StockOfAsync(admin, paid.WarehouseId, paid.ProductId);
        Assert.Equal(3, stock.OnHand);

        // The losing request's ShipmentShipped was rolled back with its changes.
        var events = await OutboxContents.EventsMentioningAsync(api.Services, paid.OrderId);
        Assert.Single(events, integrationEvent => integrationEvent is ShipmentShippedIntegrationEvent);
    }

    [Fact]
    public async Task Shipping_before_packing_is_409_and_moves_no_stock()
    {
        var paid = await PaidOrderAsync(quantity: 1);
        var admin = await api.AdministratorAsync();
        var shipmentId = await ApiFactory.PostForIdAsync(admin, "/api/shipments", new CreateShipmentRequest(paid.OrderId));

        var response = await admin.PostAsJsonAsync($"/api/shipments/{shipmentId}/ship", new ShipRequest("1Z-EARLY"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Fulfillment.InvalidStatusTransition", await ApiFactory.ReadErrorCodeAsync(response));
        Assert.Equal(1, (await ApiFactory.StockOfAsync(admin, paid.WarehouseId, paid.ProductId)).Reserved);
    }

    [Fact]
    public async Task Customers_cannot_move_shipments_or_see_other_customers_shipments()
    {
        var paid = await PaidOrderAsync(quantity: 1);
        var admin = await api.AdministratorAsync();
        await ApiFactory.PostForIdAsync(admin, "/api/shipments", new CreateShipmentRequest(paid.OrderId));
        var stranger = await api.NewCustomerAsync();

        var create = await paid.Customer.PostAsJsonAsync("/api/shipments", new CreateShipmentRequest(paid.OrderId));
        var peek = await stranger.GetAsync($"/api/orders/{paid.OrderId}/shipment");

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, peek.StatusCode);
    }

    [Fact]
    public async Task An_unknown_status_filter_is_400()
    {
        var admin = await api.AdministratorAsync();

        var response = await admin.GetAsync("/api/shipments?status=Lost");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Fulfillment.UnknownStatus", await ApiFactory.ReadErrorCodeAsync(response));
    }

    // ---- Helpers -----------------------------------------------------------------------------

    private sealed record PaidOrder(HttpClient Customer, Guid OrderId, Guid WarehouseId, Guid ProductId);

    /// <summary>5 units in a new warehouse; a new customer orders some and pays.</summary>
    private async Task<PaidOrder> PaidOrderAsync(int quantity)
    {
        var admin = await api.AdministratorAsync();
        var (productId, warehouseId) = await ApiFactory.StockAProductAsync(admin, quantity: 5);
        var customer = await api.NewCustomerAsync();
        var orderId = await ApiFactory.PlaceOrderAsync(customer, productId, quantity);

        var pay = new HttpRequestMessage(HttpMethod.Post, $"/api/orders/{orderId}/payment/attempts")
        {
            Content = JsonContent.Create(new PayRequest(SimulatedPaymentTokens.Success)),
        };
        pay.Headers.Add(PaymentsController.IdempotencyKeyHeader, Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.OK, (await customer.SendAsync(pay)).StatusCode);

        return new PaidOrder(customer, orderId, warehouseId, productId);
    }

    private static async Task<Guid> PackedShipmentAsync(HttpClient admin, Guid orderId)
    {
        var shipmentId = await ApiFactory.PostForIdAsync(admin, "/api/shipments", new CreateShipmentRequest(orderId));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/shipments/{shipmentId}/start-picking", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/shipments/{shipmentId}/pack", null)).StatusCode);
        return shipmentId;
    }

    private static async Task<string> OrderStatusAsync(HttpClient customer, Guid orderId)
    {
        var order = await customer.GetFromJsonAsync<OrderDetails>($"/api/orders/{orderId}");
        return order!.Status;
    }
}
