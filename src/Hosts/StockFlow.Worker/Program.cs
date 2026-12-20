using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.BuildingBlocks.Infrastructure.Outbox;
using StockFlow.Catalog.Infrastructure;
using StockFlow.Identity.Infrastructure;
using StockFlow.Inventory.Infrastructure;
using StockFlow.Notifications.Infrastructure;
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

// The outbox's handlers: Notifications emails customers, and asks Identity who they are. Only
// Identity's directory: the Worker signs nobody in, so it needs no signing key.
builder.Services.AddIdentityDirectory();
builder.Services.AddNotificationsModule();

// D3: the payment deadline is enforced here.
builder.Services.AddHostedService<ExpireOverdueOrdersJob>();

// OB3: integration events are delivered here, after their commit, to the handlers of the
// modules added above.
builder.Services.AddSingleton<OutboxDispatcher>();
builder.Services.AddHostedService<DispatchOutboxJob>();

var host = builder.Build();
host.Run();
