using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradeBase.Api.Authentication;
using TradeBase.Api.Http;
using TradeBase.BuildingBlocks.Infrastructure;
using TradeBase.Identity.Application.Abstractions;
using TradeBase.Identity.Application.Customers;
using TradeBase.Identity.Application.Passwords;
using TradeBase.Identity.Application.Queries;
using TradeBase.Identity.Application.SignIn;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Api.Controllers.Identity;

/// <summary>The caller's own account: register, sign in, and look after yourself.</summary>
[Route("api/account")]
public sealed class AccountController(UseCaseRunner runner) : ApiController(runner)
{
    /// <summary>A new business signs up. Creates the customer account and its first user.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<RegisterCustomerResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterCustomerCommand command, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<RegisterCustomerHandler, Result<RegisterCustomerResponse>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return CreatedAtAction(nameof(Me), null, result.Value);
    }

    /// <summary>Exchanges an email and password for an access token (ID4).</summary>
    [HttpPost("sign-in")]
    [AllowAnonymous]
    [ProducesResponseType<SignInResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SignInUser(SignInCommand command, CancellationToken cancellationToken)
    {
        var result = await Runner.RunAsync<SignInHandler, Result<SignInResponse>>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>Who am I? Works for every role.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<UserProfile>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        var result = await Runner.RunAsync<GetUserProfileHandler, Result<UserProfile>>(
            handler => handler.HandleAsync(userId, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return Ok(result.Value);
    }

    [HttpPut("password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var command = new ChangePasswordCommand(CurrentUserId(), request.CurrentPassword, request.NewPassword);
        var result = await Runner.RunAsync<ChangePasswordHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }

    /// <summary>A customer renames their own company. The account comes from the token.</summary>
    [HttpPut("company-name")]
    [Authorize(Policy = AuthorizationPolicies.Customer)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RenameCompany(RenameCompanyRequest request, CancellationToken cancellationToken)
    {
        var command = new RenameCustomerAccountCommand(CurrentCustomerId(), request.CompanyName);
        var result = await Runner.RunAsync<RenameCustomerAccountHandler, Result>(
            handler => handler.HandleAsync(command, cancellationToken));
        if (result.IsFailure)
        {
            return ErrorResponse(result.Error);
        }

        return NoContent();
    }
}

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record RenameCompanyRequest(string CompanyName);
