using static TradeBase.ArchitectureTests.TradeBaseAssemblies;

namespace TradeBase.ArchitectureTests;

/// <summary>
/// The rules between modules: a module asks another through its Contracts and never touches its
/// entities, use cases or tables (README, sections 3 and 4).
/// </summary>
public class ModuleBoundaryTests
{
    public static TheoryData<string> AllModules => new(Modules);

    /// <summary>
    /// Rule 3: Orders may ask Inventory to reserve stock (<c>IInventoryService</c>), but can't
    /// load an <c>InventoryBalance</c> and change it.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllModules))]
    public void Module_UsesOtherModulesOnlyThroughTheirContracts(string module)
    {
        var violations = new List<string>();
        foreach (var assembly in AssembliesOf(module))
        {
            foreach (var used in UsedBy(assembly))
            {
                var usedModule = ModuleOf(used);
                if (usedModule is null || usedModule == module)
                {
                    continue;
                }

                if (used != Contracts(usedModule))
                {
                    violations.Add($"{assembly} uses {used}");
                }
            }
        }

        Violations.AssertNone(violations);
    }

    /// <summary>
    /// Rule 5: only the hosts wire Infrastructure in. Nothing else may depend on how a module
    /// stores its data.
    /// </summary>
    [Fact]
    public void OnlyHosts_UseAModulesInfrastructure()
    {
        var violations = new List<string>();
        foreach (var assembly in All())
        {
            if (Hosts.Contains(assembly))
            {
                continue;
            }

            foreach (var used in UsedBy(assembly))
            {
                var usedModule = ModuleOf(used);
                if (usedModule is not null && used == Infrastructure(usedModule))
                {
                    violations.Add($"{assembly} uses {used}");
                }
            }
        }

        Violations.AssertNone(violations);
    }

    /// <summary>
    /// The cross-module references are exactly the ones README section 3 lists. A new one fails
    /// this test on purpose: add it here and to the README, with the use case that needs it. A
    /// removed one fails it too, so the list never goes stale. Only references to Contracts are
    /// compared: any other cross-module reference already fails
    /// <see cref="Module_UsesOtherModulesOnlyThroughTheirContracts"/>.
    /// </summary>
    [Fact]
    public void CrossModuleReferences_AreTheOnesTheReadmeLists()
    {
        var expected = new List<string>
        {
            // The product must exist to receive stock.
            "TradeBase.Inventory.Application -> TradeBase.Catalog.Contracts",
            // Price and name snapshots at checkout.
            "TradeBase.Orders.Application -> TradeBase.Catalog.Contracts",
            // Availability, reserve and release.
            "TradeBase.Orders.Application -> TradeBase.Inventory.Contracts",
            // Confirm the order when the payment succeeds.
            "TradeBase.Payments.Application -> TradeBase.Orders.Contracts",
            // The work queue and the order's status changes.
            "TradeBase.Fulfillment.Application -> TradeBase.Orders.Contracts",
            // Consume the reservation when the shipment ships.
            "TradeBase.Fulfillment.Application -> TradeBase.Inventory.Contracts",
            // Notifications reacts to these modules' integration events...
            "TradeBase.Notifications.Application -> TradeBase.Orders.Contracts",
            "TradeBase.Notifications.Application -> TradeBase.Payments.Contracts",
            "TradeBase.Notifications.Application -> TradeBase.Fulfillment.Contracts",
            // ...and asks Identity who to email.
            "TradeBase.Notifications.Application -> TradeBase.Identity.Contracts",
        };

        var actual = new List<string>();
        foreach (var module in Modules)
        {
            foreach (var assembly in AssembliesOf(module))
            {
                foreach (var used in UsedBy(assembly))
                {
                    var usedModule = ModuleOf(used);
                    if (usedModule is null || usedModule == module)
                    {
                        continue;
                    }

                    if (used == Contracts(usedModule))
                    {
                        actual.Add($"{assembly} -> {used}");
                    }
                }
            }
        }

        Violations.AssertSame(
            expected,
            actual,
            onlyInActual: "Not in README section 3 (add it there and here)",
            onlyInExpected: "No longer used (remove it here and from README section 3)");
    }

    /// <summary>
    /// The rules above check only the assemblies <see cref="TradeBaseAssemblies"/> names. A new
    /// module or project left out of that list would never be checked, so this test fails until
    /// it's added.
    /// </summary>
    [Fact]
    public void EveryTradeBaseAssembly_IsChecked()
    {
        var built = new List<string>();
        foreach (var file in Directory.GetFiles(AppContext.BaseDirectory, "TradeBase.*.dll"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (name != typeof(ModuleBoundaryTests).Assembly.GetName().Name)
            {
                built.Add(name);
            }
        }

        Violations.AssertSame(
            All(),
            built,
            onlyInActual: "Built but not named in TradeBaseAssemblies",
            onlyInExpected: "Named in TradeBaseAssemblies but not built");
    }
}
