using StockFlow.Api.Authentication;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Catalog.Infrastructure;
using StockFlow.Identity.Infrastructure;
using StockFlow.Identity.Infrastructure.Tokens;
using StockFlow.Inventory.Infrastructure;
using StockFlow.Orders.Infrastructure;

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
builder.Services.AddIdentityModule(jwt);

builder.Services.AddStockFlowAuthentication(jwt);

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Who is calling (reads the bearer token), then what they may do. Order matters.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
