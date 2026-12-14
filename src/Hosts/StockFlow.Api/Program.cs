using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Catalog.Infrastructure;
using StockFlow.Inventory.Infrastructure;
using StockFlow.Orders.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// The composition root: the only place that knows every module exists.
// Building blocks first (database session, unit of work, clock), then each module.
var connectionString = builder.Configuration.GetConnectionString("StockFlow")
    ?? throw new InvalidOperationException("Connection string 'StockFlow' is not configured.");
var currency = builder.Configuration["Store:Currency"]
    ?? throw new InvalidOperationException("Setting 'Store:Currency' is not configured.");

builder.Services.AddStockFlowBuildingBlocks(connectionString, currency);
builder.Services.AddCatalogModule();
builder.Services.AddInventoryModule();
builder.Services.AddOrdersModule();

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

app.UseAuthorization();

app.MapControllers();

app.Run();
