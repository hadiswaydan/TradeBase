namespace TradeBase.Identity.Application;

/// <summary>
/// Names of the database constraints use cases react to (D6). This one is ASP.NET Core
/// Identity's own name for the unique index on the normalized user name. TradeBase sets the
/// user name to the email (ID5), so it is also what keeps emails unique.
/// </summary>
public static class IdentityConstraints
{
    public const string UniqueUserNameIndex = "UserNameIndex";
}
