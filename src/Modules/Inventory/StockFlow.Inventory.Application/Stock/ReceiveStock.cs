using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Catalog.Contracts;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Domain.Common;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Inventory.Application.Stock;

/// <summary>Goods arriving from a supplier: one delivery, one or more products.</summary>
/// <param name="UserId">The signed-in employee, from the token: recorded on each movement.</param>
public sealed record ReceiveStockCommand(Guid WarehouseId, IReadOnlyList<StockLineInput> Lines, Guid UserId);

public sealed class ReceiveStockValidator : AbstractValidator<ReceiveStockCommand>
{
    public ReceiveStockValidator()
    {
        RuleFor(command => command.WarehouseId).NotEmpty();
        RuleFor(command => command.Lines).NotEmpty().SetValidator(new StockLinesValidator());
        RuleFor(command => command.UserId).NotEmpty();
    }
}

/// <summary>
/// Receives stock. Returns the receipt ID: every movement of this delivery points to it, so the
/// delivery can be found again in the audit trail.
/// </summary>
/// <remarks>
/// There is no Receipt aggregate: a receipt is just the ID that groups these movements. Inactive
/// warehouses can receive (I2). Products must exist in Catalog, archived ones included (I3).
/// </remarks>
public sealed class ReceiveStockHandler(
    IValidator<ReceiveStockCommand> validator,
    IWarehouseRepository warehouses,
    IInventoryBalanceRepository balances,
    IMovementRepository movements,
    IProductCatalog catalog,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(ReceiveStockCommand command, CancellationToken cancellationToken)
    {
        // 1. Validate.
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        // 2. Rules that need other data: the warehouse exists, and Catalog knows every product.
        var warehouseId = new WarehouseId(command.WarehouseId);
        if (await warehouses.GetByIdAsync(warehouseId, cancellationToken) is null)
        {
            return InventoryApplicationErrors.WarehouseNotFound(command.WarehouseId);
        }

        var productIds = command.Lines.Select(line => new ProductId(line.ProductId)).ToList();
        var known = await catalog.GetProductsAsync(productIds, cancellationToken);
        var unknown = productIds.Except(known.Select(product => product.ProductId)).ToList();
        if (unknown.Count > 0)
        {
            return InventoryApplicationErrors.ProductsNotFound(unknown);
        }

        // 3. Load the balances, opening new ones for products this warehouse never had.
        var stock = await Balances.LoadOrOpenAsync(balances, warehouseId, productIds, cancellationToken);

        // 4. Domain: each balance grows and hands back its movement.
        var receiptId = Guid.CreateVersion7();
        var reference = MovementReference.ForReceipt(receiptId);
        var receivedBy = new UserId(command.UserId);
        var now = clock.GetUtcNow();
        foreach (var line in command.Lines)
        {
            var balance = stock[new ProductId(line.ProductId)];
            movements.Add(balance.Receive(new Quantity(line.Quantity), reference, receivedBy, now));
        }

        // 5. Commit. A row-version clash or a duplicate new balance makes the runner retry.
        await Balances.CommitAsync(unitOfWork, cancellationToken);
        return receiptId;
    }
}
