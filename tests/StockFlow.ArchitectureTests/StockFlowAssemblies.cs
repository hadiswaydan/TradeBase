using System.Reflection;

namespace StockFlow.ArchitectureTests;

/// <summary>
/// Names StockFlow's own assemblies and reads which assemblies each one uses.
/// </summary>
/// <remarks>
/// The tests read the compiled assemblies, not the .csproj files. The compiler lists another
/// assembly as a reference only when code uses one of its types. So a rule fails as soon as code
/// crosses a boundary, even through a project it only reaches indirectly. A project reference
/// that no code uses isn't seen, but it does no harm until code uses it, and then the test fails.
/// </remarks>
internal static class StockFlowAssemblies
{
    /// <summary>Every module. Each one has the same four projects (README, section 2).</summary>
    public static readonly string[] Modules =
        ["Catalog", "Inventory", "Orders", "Payments", "Fulfillment", "Identity", "Notifications"];

    // Not just "SharedKernel": inside namespace StockFlow, that name means the namespace.
    public const string SharedKernelAssembly = "StockFlow.SharedKernel";
    public const string BuildingBlocksApplication = "StockFlow.BuildingBlocks.Application";
    public const string BuildingBlocksInfrastructure = "StockFlow.BuildingBlocks.Infrastructure";

    /// <summary>The composition roots: the only place every module is wired together.</summary>
    public static readonly string[] Hosts = ["StockFlow.Api", "StockFlow.Worker"];

    public static string Domain(string module) => $"StockFlow.{module}.Domain";

    public static string Application(string module) => $"StockFlow.{module}.Application";

    public static string Infrastructure(string module) => $"StockFlow.{module}.Infrastructure";

    public static string Contracts(string module) => $"StockFlow.{module}.Contracts";

    /// <summary>The four assemblies of one module.</summary>
    public static List<string> AssembliesOf(string module)
    {
        return [Domain(module), Application(module), Infrastructure(module), Contracts(module)];
    }

    /// <summary>Every StockFlow assembly under src.</summary>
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
    /// The module an assembly belongs to (<c>StockFlow.Orders.Domain</c> → <c>Orders</c>), or
    /// null for SharedKernel, BuildingBlocks, the hosts and anything not StockFlow's.
    /// </summary>
    public static string? ModuleOf(string assemblyName)
    {
        var parts = assemblyName.Split('.');
        if (parts.Length != 3 || parts[0] != "StockFlow")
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
