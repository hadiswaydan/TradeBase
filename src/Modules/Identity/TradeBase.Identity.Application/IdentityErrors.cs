using TradeBase.SharedKernel.Results;

namespace TradeBase.Identity.Application;

/// <summary>
/// Every expected failure Identity's use cases can report (F1). Like Catalog, the domain itself
/// never fails: every rule here needs a user, a password check or another aggregate.
/// </summary>
public static class IdentityErrors
{
    public static Error EmailTaken(string email) =>
        Error.Conflict("Identity.EmailTaken", $"An account with email '{email}' already exists.");

    public static Error InvalidEmail(string email) =>
        Error.Validation("Identity.InvalidEmail", $"'{email}' is not a valid email address.");

    /// <summary>The password policy (ID7) refused it. The message lists every rule it broke.</summary>
    public static Error PasswordRejected(string reasons) =>
        Error.Validation("Identity.PasswordRejected", reasons);

    public static readonly Error CurrentPasswordIncorrect =
        Error.Validation("Identity.CurrentPasswordIncorrect", "The current password is incorrect.");

    /// <summary>
    /// Wrong email or wrong password; deliberately the same error for both, so the response
    /// doesn't tell an attacker which emails have accounts (ID8).
    /// </summary>
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Identity.InvalidCredentials", "The email or password is incorrect.");

    public static readonly Error LockedOut =
        Error.Unauthorized("Identity.LockedOut", "Too many failed sign-in attempts. Try again later.");

    public static readonly Error CustomerAccountSuspended =
        Error.Unauthorized("Identity.CustomerAccountSuspended", "This customer account is suspended.");

    public static readonly Error EmployeeDeactivated =
        Error.Unauthorized("Identity.EmployeeDeactivated", "This employee account is deactivated.");

    public static Error UserNotFound(Guid userId) =>
        Error.NotFound("Identity.UserNotFound", $"User {userId} does not exist.");

    public static Error CustomerAccountNotFound(Guid customerId) =>
        Error.NotFound("Identity.CustomerAccountNotFound", $"Customer account {customerId} does not exist.");

    public static Error EmployeeNotFound(Guid userId) =>
        Error.NotFound("Identity.EmployeeNotFound", $"Employee {userId} does not exist.");

    /// <summary>So an administrator can't lock everyone, including themselves, out by accident.</summary>
    public static readonly Error CannotDeactivateYourself =
        Error.BusinessRule("Identity.CannotDeactivateYourself", "You can't deactivate your own account.");
}
