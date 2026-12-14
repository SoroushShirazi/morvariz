// M03 foundation: handler registry. Scans assemblies for IIntegrationEventHandler<T> / IJobHandler
// implementations so slices add handlers without touching the relay/runner (open for extension).

using System.Reflection;
using DentalLab.Application.Events;

namespace DentalLab.Infrastructure.Processing;

public sealed record EventRegistration(Type EventType, Type HandlerInterface);

public sealed class IntegrationEventRegistry
{
    private readonly Dictionary<string, List<EventRegistration>> _byClrType = new(StringComparer.Ordinal);

    public void Scan(params Assembly[] assemblies)
    {
        foreach (var type in assemblies.SelectMany(SafeTypes))
        {
            if (type.IsAbstract || type.IsInterface) continue;
            foreach (var iface in type.GetInterfaces())
            {
                if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
                {
                    var eventType = iface.GetGenericArguments()[0];
                    var key = eventType.AssemblyQualifiedName ?? eventType.FullName ?? eventType.Name;
                    if (!_byClrType.TryGetValue(key, out var list)) _byClrType[key] = list = [];
                    // Store the INTERFACE: the relay resolves all registered implementations from DI,
                    // so multiple handlers per event work and nothing depends on concrete types.
                    if (!list.Any(r => r.HandlerInterface == iface)) list.Add(new EventRegistration(eventType, iface));
                }
            }
        }
    }

    public IReadOnlyList<EventRegistration> Resolve(string clrType) =>
        _byClrType.TryGetValue(clrType, out var list) ? list : [];

    private static IEnumerable<Type> SafeTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t is not null)!; }
    }
}
