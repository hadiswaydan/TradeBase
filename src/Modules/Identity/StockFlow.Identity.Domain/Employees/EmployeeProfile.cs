using StockFlow.Identity.Domain.Users;
using StockFlow.SharedKernel.Domain;

namespace StockFlow.Identity.Domain.Employees;

/// <summary>
/// A StockFlow employee: warehouse staff or an administrator (spec 3.6). It shares its ID with
/// the employee's user, because there is exactly one profile per employee login.
/// </summary>
/// <remarks>
/// <para>
/// What an employee may <em>do</em> is decided by their role, which lives on the user (ID3). The
/// profile holds what Identity's user doesn't: a name to show, and whether the person still
/// works here.
/// </para>
/// <para>
/// Deactivating keeps the row, so past records that name the employee stay meaningful.
/// </para>
/// </remarks>
public sealed class EmployeeProfile : AggregateRoot<UserId>
{
    public const int FullNameMaxLength = 200;

    private EmployeeProfile(UserId id, string fullName, DateTimeOffset createdAt)
        : base(id)
    {
        FullName = fullName;
        IsActive = true;
        CreatedAt = createdAt;
    }

    // For EF Core only.
#pragma warning disable CS8618
    private EmployeeProfile()
        : base(default!)
    {
    }
#pragma warning restore CS8618

    public string FullName { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When it was last deactivated; null while active.</summary>
    public DateTimeOffset? DeactivatedAt { get; private set; }

    public static EmployeeProfile Create(UserId userId, string fullName, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(userId);
        return new EmployeeProfile(userId, ValidFullName(fullName), now);
    }

    public void Rename(string fullName) => FullName = ValidFullName(fullName);

    /// <summary>Idempotent: keeps the first deactivation time.</summary>
    public void Deactivate(DateTimeOffset now)
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        DeactivatedAt = now;
    }

    /// <summary>Idempotent.</summary>
    public void Reactivate()
    {
        IsActive = true;
        DeactivatedAt = null;
    }

    private static string ValidFullName(string fullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);

        var trimmed = fullName.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, FullNameMaxLength, nameof(fullName));
        return trimmed;
    }
}
