namespace StockFlow.Identity.Contracts;

/// <summary>
/// The three roles StockFlow knows (ID3). The API's authorization policies check these names,
/// so they are public and must not change.
/// </summary>
/// <remarks>Each user has exactly one role. The roles are created by Identity's first migration.</remarks>
public static class IdentityRoles
{
    /// <summary>Signs in for a <c>CustomerAccount</c>: requests quotes, places and cancels orders.</summary>
    public const string Customer = "Customer";

    /// <summary>Picks, packs and ships (spec 1.6); receives and transfers stock.</summary>
    public const string WarehouseStaff = "WarehouseStaff";

    /// <summary>Manages the catalog, warehouses, employees and customer accounts.</summary>
    public const string Administrator = "Administrator";

    public static IReadOnlyList<string> All { get; } = [Customer, WarehouseStaff, Administrator];

    /// <summary>The roles an employee can be given (everything except <see cref="Customer"/>).</summary>
    public static IReadOnlyList<string> EmployeeRoles { get; } = [WarehouseStaff, Administrator];
}
