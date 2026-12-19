namespace StockFlow.Identity.Domain.Customers;

public enum CustomerAccountStatus
{
    /// <summary>The business can sign in and order.</summary>
    Active,

    /// <summary>An administrator stopped the account. Its users can't sign in (ID6).</summary>
    Suspended,
}
