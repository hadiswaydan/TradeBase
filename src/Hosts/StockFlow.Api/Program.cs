using StockFlow.Api.Authentication;
using StockFlow.Api.Http;
using StockFlow.Api.Startup;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Catalog.Infrastructure;
using StockFlow.Fulfillment.Infrastructure;
using StockFlow.Identity.Infrastructure;
using StockFlow.Identity.Infrastructure.Tokens;
using StockFlow.Inventory.Infrastructure;
using StockFlow.Notifications.Infrastructure;
using StockFlow.Orders.Infrastructure;
using StockFlow.Payments.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// The composition root: the only place that knows every module exists.
// Building blocks first (database session, unit of work, clock), then each module.
var connectionString = builder.Configuration.GetConnectionString("StockFlow")
    ?? throw new InvalidOperationException("Connection string 'StockFlow' is not configured.");
var currency = builder.Configuration["Store:Currency"]
    ?? throw new InvalidOperationException("Setting 'Store:Currency' is not configured.");

// Issuer and audience come from appsettings.json; the signing key from user secrets (see README).
var jwt = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();

builder.Services.AddStockFlowBuildingBlocks(connectionString, currency);
builder.Services.AddCatalogModule();
builder.Services.AddInventoryModule();
builder.Services.AddOrdersModule();
builder.Services.AddPaymentsModule();
builder.Services.AddFulfillmentModule();
builder.Services.AddIdentityModule(jwt);

// For the customer's list of notifications. The emails themselves are sent by the Worker.
builder.Services.AddNotificationsModule();

builder.Services.AddStockFlowAuthentication(jwt);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Every error response is a ProblemDetails body (F1): failed results (ApiController), a
// concurrency conflict that outlived its retries (409), bugs (500), and bare 401/403s.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ConcurrencyConflictHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    // The API description, at /openapi/v1.json.
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Who is calling (reads the bearer token), then what they may do. Order matters.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Migrations and the first administrator, when configured (A5).
await app.PrepareDatabaseAsync();

await app.RunAsync();

/// <summary>Public so the API tests can start the app with WebApplicationFactory.</summary>
public partial class Program;
