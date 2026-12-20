using TradeBase.Api.Authentication;
using TradeBase.Api.Http;
using TradeBase.Api.Startup;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Catalog.Infrastructure;
using TradeBase.Fulfillment.Infrastructure;
using TradeBase.Identity.Infrastructure;
using TradeBase.Identity.Infrastructure.Tokens;
using TradeBase.Inventory.Infrastructure;
using TradeBase.Notifications.Infrastructure;
using TradeBase.Orders.Infrastructure;
using TradeBase.Payments.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// The composition root: the only place that knows every module exists.
// Building blocks first (database session, unit of work, clock), then each module.

// The connection string is in appsettings.Shared.json, at the root of the repository, shared
// with the Worker, the dotnet ef tools and the tests. Anything else here can override it.
builder.Configuration.AddSharedSettings(builder.Environment.ContentRootPath);
var connectionString = builder.Configuration.GetConnectionString("TradeBase")
    ?? throw new InvalidOperationException("Connection string 'TradeBase' is not configured.");
var currency = builder.Configuration["Store:Currency"]
    ?? throw new InvalidOperationException("Setting 'Store:Currency' is not configured.");

// Issuer and audience come from appsettings.json; the signing key from user secrets (see README).
var jwt = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();

builder.Services.AddTradeBaseBuildingBlocks(connectionString, currency);
builder.Services.AddCatalogModule();
builder.Services.AddInventoryModule();
builder.Services.AddOrdersModule();
builder.Services.AddPaymentsModule();
builder.Services.AddFulfillmentModule();
builder.Services.AddIdentityModule(jwt);

// For the customer's list of notifications. The emails themselves are sent by the Worker.
builder.Services.AddNotificationsModule();

builder.Services.AddTradeBaseAuthentication(jwt);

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
