using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeBase.Api.Authentication;
using TradeBase.Api.Http;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Catalog.Application.Abstractions;
using TradeBase.Catalog.Application.Categories;
using TradeBase.Catalog.Application.Queries;
using TradeBase.Identity.Contracts;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Api.Controllers.Catalog;

/// <summary>Anyone may list the active categories (A3). Only administrators change them.</summary>
[Route("api/categories")]
[Authorize(Policy = AuthorizationPolicies.Administrator)]
public sealed class CategoriesController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>
    /// Active categories by name. Administrators may add <c>?includeInactive=true</c> to see the
    /// deactivated ones too.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<CategorySummary>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        if (includeInactive && !User.IsInRole(IdentityRoles.Administrator))
        {
            return Forbid();
        }

        var result = await Runner.RunAsync<ListCategoriesHandler, Result<IReadOnlyList<CategorySummary>>>(
            handler => handler.HandleAsync(includeInactive, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType<IdResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateCategoryCommand command, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<CreateCategoryHandler, Result<Guid>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        // There is no "get one category" endpoint, so the location is the list.
        return CreatedAtAction(nameof(List), null, new IdResponse(result.Value));
    }

    [HttpPut("{categoryId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid categoryId, UpdateCategoryRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateCategoryCommand(categoryId, request.Name, request.Description);
        var result = await Runner.RunAsync<UpdateCategoryHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    /// <summary>The category takes no new products; its existing products stay orderable (C5). Idempotent.</summary>
    [HttpPost("{categoryId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(Guid categoryId, CancellationToken cancellationToken)
    {
        var command = new DeactivateCategoryCommand(categoryId);
        var result = await Runner.RunAsync<DeactivateCategoryHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    [HttpPost("{categoryId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Activate(Guid categoryId, CancellationToken cancellationToken)
    {
        var command = new ActivateCategoryCommand(categoryId);
        var result = await Runner.RunAsync<ActivateCategoryHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }
}

public sealed record UpdateCategoryRequest(string Name, string Description);
