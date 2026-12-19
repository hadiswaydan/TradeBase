using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Authentication;
using StockFlow.Api.Http;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Identity.Application.Abstractions;
using StockFlow.Identity.Application.Employees;
using StockFlow.Identity.Application.Queries;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Controllers.Identity;

/// <summary>Administrators looking after warehouse staff and other administrators.</summary>
[Route("api/employees")]
[Authorize(Policy = AuthorizationPolicies.Administrator)]
public sealed class EmployeesController(UseCaseRunner runner) : ApiController(runner)
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmployeeSummary>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<ListEmployeesHandler, Result<IReadOnlyList<EmployeeSummary>>>(
            handler => handler.HandleAsync(cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>Creates the employee's user and profile. Role is WarehouseStaff or Administrator.</summary>
    [HttpPost]
    [ProducesResponseType<IdResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateEmployeeCommand command, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<CreateEmployeeHandler, Result<Guid>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        // There is no "get one employee" endpoint yet, so the location is the list.
        return CreatedAtAction(nameof(List), null, new IdResponse(result.Value));
    }

    /// <summary>The employee can no longer sign in. An administrator can't deactivate themselves.</summary>
    [HttpPost("{userId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(Guid userId, CancellationToken cancellationToken)
    {
        var command = new DeactivateEmployeeCommand(CurrentUserId(), userId);
        var result = await Runner.RunAsync<DeactivateEmployeeHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    [HttpPost("{userId:guid}/reactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reactivate(Guid userId, CancellationToken cancellationToken)
    {
        var command = new ReactivateEmployeeCommand(userId);
        var result = await Runner.RunAsync<ReactivateEmployeeHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }
}
