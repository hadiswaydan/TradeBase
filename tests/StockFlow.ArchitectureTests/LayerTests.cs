using static StockFlow.ArchitectureTests.StockFlowAssemblies;

namespace StockFlow.ArchitectureTests;

/// <summary>
/// The dependency rule inside a module: Infrastructure → Application → Domain, and Domain and
/// Contracts stay plain C# (README, sections 2 and 4).
/// </summary>
public class LayerTests
{
    public static TheoryData<string> AllModules => new(Modules);

    /// <summary>Every Application assembly: each module's, and the shared one.</summary>
    public static TheoryData<string> ApplicationAssemblies
    {
        get
        {
            var assemblies = new TheoryData<string> { BuildingBlocksApplication };
            foreach (var module in Modules)
            {
                assemblies.Add(Application(module));
            }

            return assemblies;
        }
    }

    /// <summary>Rule 1: business rules don't depend on EF Core, ASP.NET or any other library.</summary>
    [Theory]
    [MemberData(nameof(AllModules))]
    public void Domain_UsesOnlySharedKernel(string module)
    {
        Violations.AssertNone(UsesSomethingOtherThan(Domain(module), SharedKernelAssembly));
    }

    /// <summary>
    /// Rule 4 (C9): other modules see a module only through its Contracts, so Contracts must not
    /// bring anything else with it.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllModules))]
    public void Contracts_UseOnlySharedKernel(string module)
    {
        Violations.AssertNone(UsesSomethingOtherThan(Contracts(module), SharedKernelAssembly));
    }

    /// <summary>
    /// Every Domain and Contracts project uses SharedKernel, so anything SharedKernel used would
    /// reach them too.
    /// </summary>
    [Fact]
    public void SharedKernel_UsesOnlyDotNet()
    {
        Violations.AssertNone(UsesSomethingOtherThan(SharedKernelAssembly));
    }

    /// <summary>
    /// Rule 2: use cases depend on interfaces (ports), and Infrastructure implements them. So
    /// Application uses no Infrastructure project, and neither the database nor the web
    /// framework those projects wrap.
    /// </summary>
    [Theory]
    [MemberData(nameof(ApplicationAssemblies))]
    public void Application_DoesNotUseInfrastructure(string assembly)
    {
        var violations = new List<string>();
        foreach (var used in UsedBy(assembly))
        {
            var isInfrastructure = used.EndsWith(".Infrastructure", StringComparison.Ordinal)
                || used.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                || used.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal);

            if (isInfrastructure)
            {
                violations.Add($"{assembly} uses {used}");
            }
        }

        Violations.AssertNone(violations);
    }

    /// <summary>
    /// Lists every assembly <paramref name="assembly"/> uses besides .NET's base library and the
    /// <paramref name="allowed"/> ones, as "X uses Y".
    /// </summary>
    private static List<string> UsesSomethingOtherThan(string assembly, params string[] allowed)
    {
        var violations = new List<string>();
        foreach (var used in UsedBy(assembly))
        {
            if (IsDotNet(used) || allowed.Contains(used))
            {
                continue;
            }

            violations.Add($"{assembly} uses {used}");
        }

        return violations;
    }
}
