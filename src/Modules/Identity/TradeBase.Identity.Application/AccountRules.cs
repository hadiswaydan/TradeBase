using FluentValidation;

namespace TradeBase.Identity.Application;

/// <summary>
/// Input checks shared by several commands. Only the shape is checked here; the password policy
/// itself (ID7) is ASP.NET Core Identity's, applied when the user is created.
/// </summary>
public static class AccountRules
{
    /// <summary>Identity's email and user name columns are 256 characters.</summary>
    public const int EmailMaxLength = 256;

    /// <summary>An upper bound so nobody can make the server hash a megabyte of text.</summary>
    public const int PasswordMaxLength = 128;

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(EmailMaxLength).EmailAddress();

    public static IRuleBuilderOptions<T, string> ValidPasswordInput<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(PasswordMaxLength);
}
