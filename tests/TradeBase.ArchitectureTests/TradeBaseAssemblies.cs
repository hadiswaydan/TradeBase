using System.Reflection;

namespace TradeBase.ArchitectureTests;

/// <summary>
/// Names TradeBase's own assemblies and reads which assemblies each one uses.
/// </summary>
/// <remarks>
/// The tests read the compiled assemblies, not the .csproj files. The compiler lists another
/// assembly as a reference only when code uses one of its types. So a rule fails as soon as code
/// crosses a boundary, even through a project it only reaches indirectly. A project reference
/// that no code uses isn't seen, but it does no harm until code uses it, and then the test fails.
/// </remarks>
internal static class TradeBaseAssemblies
{
    /// <summary>Every module. Each one has the same four projects (README, section 2).</summary>
    public static readonly string[] Modules =
        ["Catalog", "Inventory", "Orders", "Payments", "Fulfillment", "Identity", "Notifications"];

    // Not just "SharedKernel": inside namespace TradeBase, that name means the namespace.
    public const string SharedKernelAssembly = "TradeBase.SharedKernel";
    public const string BuildingBlocksApplication = "TradeBase.BuildingBlocks.Application";
    public const string BuildingBlocksInfrastructure = "TradeBase.BuildingBlocks.Infrastructure";

    /// <summary>The composition roots: the only place every module is wired together.</summary>
    public static readonly string[] Hosts = ["TradeBase.Api", "TradeBase.Worker"];

    public static string Domain(string module) => $"TradeBase.{module}.Domain";

    public static string Application(string module) => $"TradeBase.{module}.Application";

    public static string Infrastructure(string module) => $"TradeBase.{module}.Infrastructure";

    public static string Contracts(string module) => $"TradeBase.{module}.Contracts";

    /// <summary>The four assemblies of one module.</summary>
    public static List<string> AssembliesOf(string module)
    {
        return [Domain(module), Application(module), Infrastructure(module), Contracts(module)];
    }

    /// <summary>Every TradeBase assembly under src.</summary>
    public static List<string> All()
    {
        var all = new List<string>
        {
            SharedKernelAssembly,
            BuildingBlocksApplication,
            BuildingBlocksInfrastructure,
        };

        foreach (var module in Modules)
        {
            all.AddRange(AssembliesOf(module));
        }

        all.AddRange(Hosts);
        return all;
    }

    /// <summary>The names of the assemblies whose types this assembly uses.</summary>
    public static List<string> UsedBy(string assemblyName)
    {
        var assembly = Assembly.Load(assemblyName);

        var names = new List<string>();
        foreach (var reference in assembly.GetReferencedAssemblies())
        {
            names.Add(reference.Name!);
        }

        return names;
    }

    /// <summary>
    /// The module an assembly belongs to (<c>TradeBase.Orders.Domain</c> → <c>Orders</c>), or
    /// null for SharedKernel, BuildingBlocks, the hosts and anything not TradeBase's.
    /// </summary>
    public static string? ModuleOf(string assemblyName)
    {
        var parts = assemblyName.Split('.');
        if (parts.Length != 3 || parts[0] != "TradeBase")
        {
            return null;
        }

        if (!Modules.Contains(parts[1]))
        {
            return null;
        }

        return parts[1];
    }

    /// <summary>The base library every .NET assembly uses: <c>System.Runtime</c>, <c>System.Linq</c>…</summary>
    public static bool IsDotNet(string assemblyName)
    {
        return assemblyName == "System"
            || assemblyName.StartsWith("System.", StringComparison.Ordinal)
            || assemblyName == "netstandard"
            || assemblyName == "mscorlib";
    }
}
