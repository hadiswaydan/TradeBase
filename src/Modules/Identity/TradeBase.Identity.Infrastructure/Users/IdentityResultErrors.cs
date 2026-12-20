using Microsoft.AspNetCore.Identity;
using TradeBase.Identity.Application;
using TradeBase.SharedKernel.Results;

namespace TradeBase.Identity.Infrastructure.Users;

/// <summary>
/// Turns ASP.NET Core Identity's failure list into one of the application's errors (F1).
/// Identity's error codes are the names of <see cref="IdentityErrorDescriber"/>'s methods.
/// </summary>
internal static class IdentityResultErrors
{
    public static Error ToError(IdentityResult result, string email)
    {
        ArgumentNullException.ThrowIfNull(result);

        var codes = result.Errors.Select(error => error.Code).ToHashSet(StringComparer.Ordinal);

        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName))
            || codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail)))
        {
            return IdentityErrors.EmailTaken(email);
        }

        if (codes.Contains(nameof(IdentityErrorDescriber.InvalidEmail))
            || codes.Contains(nameof(IdentityErrorDescriber.InvalidUserName)))
        {
            return IdentityErrors.InvalidEmail(email);
        }

        // Checked before the policy errors below, whose codes also start with "Password".
        if (codes.Contains(nameof(IdentityErrorDescriber.PasswordMismatch)))
        {
            return IdentityErrors.CurrentPasswordIncorrect;
        }

        var policyErrors = result.Errors
            .Where(error => error.Code.StartsWith("Password", StringComparison.Ordinal))
            .Select(error => error.Description)
            .ToList();
        if (policyErrors.Count > 0)
        {
            return IdentityErrors.PasswordRejected(string.Join(" ", policyErrors));
        }

        throw new InvalidOperationException($"Unexpected ASP.NET Core Identity failure: {string.Join(", ", codes)}.");
    }
}
