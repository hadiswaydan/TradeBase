using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.BuildingBlocks.Infrastructure.Outbox;
using TradeBase.Catalog.Infrastructure;
using TradeBase.Identity.Infrastructure;
using TradeBase.Inventory.Infrastructure;
using TradeBase.Notifications.Infrastructure;
using TradeBase.Orders.Infrastructure;
using TradeBase.Worker;

var builder = Host.CreateApplicationBuilder(args);

// The Worker's composition root, configured exactly like the API's: same building blocks,
// same modules, so a use case behaves the same whichever host runs it.

// The connection string is in appsettings.Shared.json, at the root of the repository (see the API).
builder.Configuration.AddSharedSettings(builder.Environment.ContentRootPath);
var connectionString = builder.Configuration.GetConnectionString("TradeBase")
    ?? throw new InvalidOperationException("Connection string 'TradeBase' is not configured.");
var currency = builder.Configuration["Store:Currency"]
    ?? throw new InvalidOperationException("Setting 'Store:Currency' is not configured.");

builder.Services.AddTradeBaseBuildingBlocks(connectionString, currency);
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
