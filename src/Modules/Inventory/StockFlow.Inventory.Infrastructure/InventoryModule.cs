using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Application.Queries;
using StockFlow.Inventory.Application.Reservations;
using StockFlow.Inventory.Application.Stock;
using StockFlow.Inventory.Application.Warehouses;
using StockFlow.Inventory.Contracts;
using StockFlow.Inventory.Infrastructure.Contracts;
using StockFlow.Inventory.Infrastructure.Persistence;
using StockFlow.Inventory.Infrastructure.Queries;

namespace StockFlow.Inventory.Infrastructure;

/// <summary>The one place that wires Inventory together. Same shape as <c>CatalogModule</c>.</summary>
public static class InventoryModule
{
    /// <remarks>Needs Catalog's <c>IProductCatalog</c>: add the Catalog module too (I3).</remarks>
    public static IServiceCollection AddInventoryModule(this IServiceCollection services)
    {
        services.AddModuleDbContext<InventoryDbContext>(InventoryDbContext.Schema);

        services.AddScoped<IWarehouseRepository, WarehouseRepository>();
        services.AddScoped<IInventoryBalanceRepository, InventoryBalanceRepository>();
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IStockTransferRepository, StockTransferRepository>();
        services.AddScoped<IMovementRepository, MovementRepository>();
        services.AddScoped<IInventoryReadStore, InventoryReadStore>();

        // The public contract other modules call.
        services.AddScoped<IInventoryService, InventoryService>();

        services.AddValidatorsFromAssemblyContaining<RegisterWarehouseValidator>(ServiceLifetime.Singleton);

        // Use cases. The three reservation handlers are only reached through IInventoryService.
        services.AddScoped<RegisterWarehouseHandler>();
        services.AddScoped<UpdateWarehouseHandler>();
        services.AddScoped<DeactivateWarehouseHandler>();
        services.AddScoped<ActivateWarehouseHandler>();
        services.AddScoped<ReceiveStockHandler>();
        services.AddScoped<TransferStockHandler>();
        services.AddScoped<ReserveStockHandler>();
        services.AddScoped<ReleaseReservationHandler>();
        services.AddScoped<ConsumeReservationHandler>();
        services.AddScoped<ListWarehousesHandler>();
        services.AddScoped<GetWarehouseStockHandler>();
        services.AddScoped<GetMovementsHandler>();

        return services;
    }
}
