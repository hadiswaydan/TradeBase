using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Authentication;
using StockFlow.Api.Http;
using StockFlow.BuildingBlocks.Application.Queries;
using StockFlow.BuildingBlocks.Infrastructure;
using StockFlow.Catalog.Application.Abstractions;
using StockFlow.Catalog.Application.Products;
using StockFlow.Catalog.Application.Queries;
using StockFlow.SharedKernel.Results;

namespace StockFlow.Api.Controllers.Catalog;

/// <summary>
/// Anyone may browse the catalog, signed in or not (A3). Only administrators change it.
/// </summary>
[Route("api/products")]
[Authorize(Policy = AuthorizationPolicies.Administrator)]
public sealed class ProductsController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>Active products by name, optionally in one category.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PagedResult<ProductSummary>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Browse(
        [FromQuery] Guid? categoryId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new BrowseProductsQuery(categoryId, page, pageSize);
        var result = await Runner.RunAsync<BrowseProductsHandler, Result<PagedResult<ProductSummary>>>(
            handler => handler.HandleAsync(query, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    [HttpGet("{productId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<ProductDetails>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid productId, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<GetProductHandler, Result<ProductDetails>>(
            handler => handler.HandleAsync(productId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>Creates an active product. The price is in the store's currency, never one the client picks.</summary>
    [HttpPost]
    [ProducesResponseType<IdResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<CreateProductHandler, Result<Guid>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return CreatedAtAction(nameof(Get), new { productId = result.Value }, new IdResponse(result.Value));
    }

    [HttpPut("{productId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateDetails(Guid productId, UpdateProductDetailsRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateProductDetailsCommand(productId, request.Name, request.Description);
        var result = await Runner.RunAsync<UpdateProductDetailsHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    [HttpPut("{productId:guid}/price")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePrice(Guid productId, ChangePriceRequest request, CancellationToken cancellationToken)
    {
        var command = new ChangeProductPriceCommand(productId, request.Price);
        var result = await Runner.RunAsync<ChangeProductPriceHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    [HttpPut("{productId:guid}/category")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MoveToCategory(Guid productId, MoveToCategoryRequest request, CancellationToken cancellationToken)
    {
        var command = new MoveProductToCategoryCommand(productId, request.CategoryId);
        var result = await Runner.RunAsync<MoveProductToCategoryHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    /// <summary>The product can no longer be ordered. Idempotent.</summary>
    [HttpPost("{productId:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Archive(Guid productId, CancellationToken cancellationToken)
    {
        var command = new ArchiveProductCommand(productId);
        var result = await Runner.RunAsync<ArchiveProductHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    /// <summary>The product can be ordered again. Idempotent.</summary>
    [HttpPost("{productId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Activate(Guid productId, CancellationToken cancellationToken)
    {
        var command = new ActivateProductCommand(productId);
        var result = await Runner.RunAsync<ActivateProductHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }
}

public sealed record UpdateProductDetailsRequest(string Name, string Description);

public sealed record ChangePriceRequest(decimal Price);

public sealed record MoveToCategoryRequest(Guid CategoryId);
