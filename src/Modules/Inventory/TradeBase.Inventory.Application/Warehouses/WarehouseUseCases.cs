using FluentValidation;
using TradeBase.BuildingBlocks.Application.Persistence;
using TradeBase.BuildingBlocks.Application.Validation;
using TradeBase.Inventory.Application.Abstractions;
using TradeBase.Inventory.Domain.Warehouses;
using TradeBase.SharedKernel.Ids;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Inventory.Application.Warehouses;

public sealed record RegisterWarehouseCommand(string Code, string Name, int Priority);

public sealed class RegisterWarehouseValidator : AbstractValidator<RegisterWarehouseCommand>
{
    public RegisterWarehouseValidator()
    {
        RuleFor(command => command.Code)
            .Must(WarehouseCode.IsValid)
            .WithMessage($"Code must be {WarehouseCode.MinLength}-{WarehouseCode.MaxLength} letters or digits, optionally separated by single hyphens.");
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Warehouse.NameMaxLength);
        RuleFor(command => command.Priority).GreaterThanOrEqualTo(1);
    }
}

/// <summary>
/// Registers a warehouse. Same shape as Catalog's CreateProduct: two uniqueness rules (code and
/// priority) are checked first for a friendly answer, and enforced by unique indexes (D6).
/// </summary>
public sealed class RegisterWarehouseHandler(
    IValidator<RegisterWarehouseCommand> validator,
    IWarehouseRepository warehouses,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<Guid>> HandleAsync(RegisterWarehouseCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var code = new WarehouseCode(command.Code);
        if (await warehouses.CodeExistsAsync(code, cancellationToken))
        {
            return InventoryApplicationErrors.WarehouseCodeTaken(code.Value);
        }

        if (await warehouses.PriorityTakenAsync(command.Priority, excluding: null, cancellationToken))
        {
            return InventoryApplicationErrors.WarehousePriorityTaken(command.Priority);
        }

        var warehouse = Warehouse.Register(code, command.Name, command.Priority);
        warehouses.Add(warehouse);

        var committed = await WarehouseCommit.CommitAsync(unitOfWork, code.Value, command.Priority, cancellationToken);
        return committed.IsFailure ? committed.Error : warehouse.Id.Value;
    }
}

/// <summary>Name and priority together: the two things an admin edits. The code never changes.</summary>
public sealed record UpdateWarehouseCommand(Guid WarehouseId, string Name, int Priority);

public sealed class UpdateWarehouseValidator : AbstractValidator<UpdateWarehouseCommand>
{
    public UpdateWarehouseValidator()
    {
        RuleFor(command => command.WarehouseId).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Warehouse.NameMaxLength);
        RuleFor(command => command.Priority).GreaterThanOrEqualTo(1);
    }
}

/// <remarks>
/// Because priorities are unique, two warehouses can't swap priorities in one step: move one to a
/// free number first. That is the price of a deterministic last tie-breaker.
/// </remarks>
public sealed class UpdateWarehouseHandler(
    IValidator<UpdateWarehouseCommand> validator,
    IWarehouseRepository warehouses,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(UpdateWarehouseCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateToResultAsync(command, cancellationToken);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        var warehouse = await warehouses.GetByIdAsync(new WarehouseId(command.WarehouseId), cancellationToken);
        if (warehouse is null)
        {
            return InventoryApplicationErrors.WarehouseNotFound(command.WarehouseId);
        }

        if (command.Priority != warehouse.Priority
            && await warehouses.PriorityTakenAsync(command.Priority, warehouse.Id, cancellationToken))
        {
            return InventoryApplicationErrors.WarehousePriorityTaken(command.Priority);
        }

        warehouse.Rename(command.Name);
        warehouse.ChangePriority(command.Priority);

        return await WarehouseCommit.CommitAsync(unitOfWork, warehouse.Code.Value, command.Priority, cancellationToken);
    }
}

/// <summary>Stops new reservations in this warehouse (I2). Idempotent.</summary>
public sealed class DeactivateWarehouseHandler(IWarehouseRepository warehouses, IUnitOfWork unitOfWork)
{
    public Task<Result> HandleAsync(Guid warehouseId, CancellationToken cancellationToken) =>
        WarehouseStatusChange.ApplyAsync(warehouses, unitOfWork, warehouseId, warehouse => warehouse.Deactivate(), cancellationToken);
}

/// <summary>Lets the warehouse take reservations again. Idempotent.</summary>
public sealed class ActivateWarehouseHandler(IWarehouseRepository warehouses, IUnitOfWork unitOfWork)
{
    public Task<Result> HandleAsync(Guid warehouseId, CancellationToken cancellationToken) =>
        WarehouseStatusChange.ApplyAsync(warehouses, unitOfWork, warehouseId, warehouse => warehouse.Activate(), cancellationToken);
}

internal static class WarehouseStatusChange
{
    public static async Task<Result> ApplyAsync(
        IWarehouseRepository warehouses,
        IUnitOfWork unitOfWork,
        Guid warehouseId,
        Action<Warehouse> change,
        CancellationToken cancellationToken)
    {
        if (warehouseId == Guid.Empty)
        {
            return InventoryApplicationErrors.WarehouseNotFound(warehouseId);
        }

        var warehouse = await warehouses.GetByIdAsync(new WarehouseId(warehouseId), cancellationToken);
        if (warehouse is null)
        {
            return InventoryApplicationErrors.WarehouseNotFound(warehouseId);
        }

        change(warehouse);
        await unitOfWork.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>Commit for register and update: a lost race on either unique index gives the same error as the check.</summary>
internal static class WarehouseCommit
{
    public static async Task<Result> CommitAsync(IUnitOfWork unitOfWork, string code, int priority, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.CommitAsync(cancellationToken);
            return Result.Success();
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == InventoryConstraints.WarehouseCodeIndex)
        {
            return InventoryApplicationErrors.WarehouseCodeTaken(code);
        }
        catch (UniqueConstraintViolationException exception)
            when (exception.ConstraintName == InventoryConstraints.WarehousePriorityIndex)
        {
            return InventoryApplicationErrors.WarehousePriorityTaken(priority);
        }
    }
}
