using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Catalog.Infrastructure;
using StockFlow.Inventory.Infrastructure;
using StockFlow.Orders.Infrastructure;
using StockFlow.Worker;

var builder = Host.CreateApplicationBuilder(args);

// The Worker's composition root, configured exactly like the API's: same building blocks,
// same modules, so a use case behaves the same whichever host runs it.
var connectionString = builder.Configuration.GetConnectionString("StockFlow")
    ?? throw new InvalidOperationException("Connection string 'StockFlow' is not configured.");
var currency = builder.Configuration["Store:Currency"]
    ?? throw new InvalidOperationException("Setting 'Store:Currency' is not configured.");

builder.Services.AddStockFlowBuildingBlocks(connectionString, currency);
builder.Services.AddCatalogModule();
builder.Services.AddInventoryModule();
builder.Services.AddOrdersModule();

// D3: the payment deadline is enforced here.
builder.Services.AddHostedService<ExpireOverdueOrdersJob>();

var host = builder.Build();
host.Run();
