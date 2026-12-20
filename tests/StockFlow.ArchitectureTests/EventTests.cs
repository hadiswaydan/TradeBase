using System.Reflection;
using StockFlow.SharedKernel.Domain;
using StockFlow.SharedKernel.IntegrationEvents;
using static StockFlow.ArchitectureTests.StockFlowAssemblies;

namespace StockFlow.ArchitectureTests;

/// <summary>
/// Where events live, and what an integration event may hold (F4, OB2, OB5).
/// </summary>
public class EventTests
{
    /// <summary>The types an integration event's properties may have: what JSON reads back as is.</summary>
    private static readonly Type[] PlainValueTypes =
    [
        typeof(Guid), typeof(string), typeof(decimal), typeof(int), typeof(long), typeof(bool),
        typeof(DateTimeOffset), typeof(Guid?), typeof(decimal?), typeof(int?), typeof(long?),
        typeof(bool?), typeof(DateTimeOffset?),
    ];

    /// <summary>Domain events never leave their module, so they belong to its Domain.</summary>
    [Fact]
    public void DomainEvents_LiveInADomainProject()
    {
        var violations = new List<string>();
        foreach (var type in EventTypes(typeof(IDomainEvent)))
        {
            if (!type.Assembly.GetName().Name!.EndsWith(".Domain", StringComparison.Ordinal))
            {
                violations.Add($"{type.FullName} is in {type.Assembly.GetName().Name}");
            }
        }

        Violations.AssertNone(violations);
    }

    /// <summary>Other modules see a module only through its Contracts (rule 3), events included.</summary>
    [Fact]
    public void IntegrationEvents_LiveInAContractsProject()
    {
        var violations = new List<string>();
        foreach (var type in EventTypes(typeof(IIntegrationEvent)))
        {
            if (!type.Assembly.GetName().Name!.EndsWith(".Contracts", StringComparison.Ordinal))
            {
                violations.Add($"{type.FullName} is in {type.Assembly.GetName().Name}");
            }
        }

        Violations.AssertNone(violations);
    }

    /// <summary>
    /// Integration events are stored as JSON and read by other modules, so they hold plain values,
    /// not domain types like <c>OrderId</c> or <c>Money</c> that would need converters (OB5).
    /// </summary>
    [Fact]
    public void IntegrationEvents_HoldOnlyPlainValues()
    {
        var violations = new List<string>();
        foreach (var type in EventTypes(typeof(IIntegrationEvent)))
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!PlainValueTypes.Contains(property.PropertyType))
                {
                    violations.Add($"{type.FullName}.{property.Name} is a {property.PropertyType.Name}");
                }
            }
        }

        Violations.AssertNone(violations);
    }

    /// <summary>Guards the tests above against passing because they found nothing.</summary>
    [Fact]
    public void EventsExist_SoTheRulesAboveCheckSomething()
    {
        Assert.NotEmpty(EventTypes(typeof(IDomainEvent)));
        Assert.NotEmpty(EventTypes(typeof(IIntegrationEvent)));
    }

    /// <summary>Every class or record in StockFlow's assemblies that implements <paramref name="eventInterface"/>.</summary>
    private static List<Type> EventTypes(Type eventInterface)
    {
        var types = new List<Type>();
        foreach (var assemblyName in All())
        {
            foreach (var type in Assembly.Load(assemblyName).GetTypes())
            {
                if (type.IsClass && eventInterface.IsAssignableFrom(type))
                {
                    types.Add(type);
                }
            }
        }

        return types;
    }
}
