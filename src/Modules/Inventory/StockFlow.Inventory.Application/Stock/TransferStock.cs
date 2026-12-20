using FluentValidation;
using StockFlow.BuildingBlocks.Application.Persistence;
using StockFlow.BuildingBlocks.Application.Validation;
using StockFlow.Inventory.Application.Abstractions;
using StockFlow.Inventory.Contracts;
using StockFlow.Inventory.Domain.Common;
using StockFlow.Inventory.Domain.Movements;
using StockFlow.Inventory.Domain.Transfers;
using StockFlow.SharedKernel.Ids;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Inventory.Application.Stock;

/// <param name="UserId">The signed-in employee, from the token: recorded on the transfer and its movements.</param>
public sealed record TransferStockCommand(
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    IReadOnlyList<StockLineInput> Lines,
    Guid UserId);

public sealed class TransferStockValidator : AbstractValidator<TransferStockCommand>
{
    public TransferStockValidator()
    {
        RuleFor(command => command.SourceWarehouseId).NotEmpty();
        RuleFor(command => command.DestinationWarehouseId)
            .NotEmpty()
            .NotEqual(command => command.SourceWarehouseId)
            .WithMessage("The destination must be a different warehouse.");
        RuleFor(command => command.Lines).NotEmpty().SetValidator(new StockLinesValidator());
        RuleFor(command => command.UserId).NotEmpty();
    }
}

/// <summary>
/// Moves stock between two warehouses at once (D4): out of one, into the other, in one
/// transaction. Returns the transfer ID.
/// </summary>
/// <remarks>
/// All or nothing, like Reserve: if any line is short on <em>available</em> stock, nothing moves
/// and the error lists every short line. Reserved stock never leaves: it is promised to orders.
/// Inactive warehouses may send and receive (I2), so stock can be moved out before a site closes.
/// </remarks>
public sealed class TransferStockHandler(
    IValidator<TransferStockCommand> validator,
    IWarehouseRepository warehouses,
    IInventoryBalanceRepository balances,
    IStockTransferRepository transfers,
    IMovementRepository movements,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(TransferStockCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var sourceId = new WarehouseId(command.SourceWarehouseId);
        var destinationId = new WarehouseId(command.DestinationWarehouseId);
        foreach (var warehouseId in new[] { sourceId, destinationId })
        {
            if (await warehouses.GetByIdAsync(warehouseId, cancellationToken) is null)
            {
                return InventoryApplicationErrors.WarehouseNotFound(warehouseId.Value);
            }
        }

        var lines = command.Lines.Select(line => new StockLine(new ProductId(line.ProductId), line.Quantity)).ToList();
        var productIds = lines.Select(line => line.ProductId).ToList();

        // Check every line before changing anything, so the answer lists all shortages at once.
        var source = await Balances.LoadAsync(balances, sourceId, productIds, cancellationToken);
        var shortages = Balances.FindShortages(source, lines);
        if (shortages.Count > 0)
        {
            return InventoryApplicationErrors.InsufficientStock(sourceId, shortages);
        }

        var destination = await Balances.LoadOrOpenAsync(balances, destinationId, productIds, cancellationToken);

        var movedBy = new UserId(command.UserId);
        var now = clock.GetUtcNow();
        var transfer = StockTransfer.Create(
            sourceId,
            destinationId,
            lines.Select(line => new TransferItem(line.ProductId, new Quantity(line.Quantity))),
            movedBy,
            now);
        transfers.Add(transfer);

        var reference = MovementReference.ForTransfer(transfer.Id);
        foreach (var item in transfer.Items)
        {
            // Can't fail: the shortage check above saw the same balances in this same scope.
            var outgoing = source[item.ProductId].TransferOut(item.Quantity, reference, movedBy, now).Value;
            movements.Add(outgoing);
            movements.Add(destination[item.ProductId].TransferIn(item.Quantity, reference, movedBy, now));
        }

        await Balances.CommitAsync(unitOfWork, cancellationToken);
        return transfer.Id.Value;
    }
}
