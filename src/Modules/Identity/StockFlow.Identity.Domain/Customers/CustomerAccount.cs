using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.Ids;

namespace StockFlow.Identity.Domain.Customers;

/// <summary>
/// A business that buys from StockFlow (spec 3.6). Its ID is the <see cref="CustomerId"/> that
/// Orders and Payments store on quotes, orders and payments.
/// </summary>
/// <remarks>
/// <para>
/// It holds no login data: email, password and lockout belong to the user that signs in for it,
/// which ASP.NET Core Identity manages (ID1, ID2). That way this class stays plain C#.
/// </para>
/// <para>
/// Today each account has exactly one user, created with it at registration. The link is stored
/// on the user, so more users per account later needs no change here.
/// </para>
/// </remarks>
public sealed class CustomerAccount : AggregateRoot<CustomerId>
{
    public const int CompanyNameMaxLength = 200;

    private CustomerAccount(CustomerId id, string companyName, DateTimeOffset registeredAt)
        : base(id)
    {
        CompanyName = companyName;
        Status = CustomerAccountStatus.Active;
        RegisteredAt = registeredAt;
    }

    // For EF Core only: it creates the object, then fills the properties from the row.
#pragma warning disable CS8618
    private CustomerAccount()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    public string CompanyName { get; private set; }

    public CustomerAccountStatus Status { get; private set; }

    public DateTimeOffset RegisteredAt { get; private set; }

    /// <summary>When it was last suspended; null while active.</summary>
    public DateTimeOffset? SuspendedAt { get; private set; }

    public bool IsActive => Status == CustomerAccountStatus.Active;

    /// <summary>A new account is active straight away: there is no approval step (ID6).</summary>
    public static CustomerAccount Register(string companyName, DateTimeOffset now) =>
        new(CustomerId.New(), ValidCompanyName(companyName), now);

    public void Rename(string companyName) => CompanyName = ValidCompanyName(companyName);

    /// <summary>Idempotent: suspending a suspended account keeps the first suspension time.</summary>
    public void Suspend(DateTimeOffset now)
    {
        if (Status == CustomerAccountStatus.Suspended)
        {
            return;
        }

        Status = CustomerAccountStatus.Suspended;
        SuspendedAt = now;
    }

    /// <summary>Idempotent.</summary>
    public void Reactivate()
    {
        Status = CustomerAccountStatus.Active;
        SuspendedAt = null;
    }

    private static string ValidCompanyName(string companyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(companyName);

        var trimmed = companyName.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, CompanyNameMaxLength, nameof(companyName));
        return trimmed;
    }
}
