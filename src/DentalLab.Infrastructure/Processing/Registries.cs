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
                    var key = Normalize(eventType.AssemblyQualifiedName ?? eventType.FullName ?? eventType.Name);
                    if (!_byClrType.TryGetValue(key, out var list)) _byClrType[key] = list = [];
                    // Store the INTERFACE: the relay resolves all registered implementations from DI,
                    // so multiple handlers per event work and nothing depends on concrete types.
                    if (!list.Any(r => r.HandlerInterface == iface)) list.Add(new EventRegistration(eventType, iface));
                }
            }
        }
    }

    public IReadOnlyList<EventRegistration> Resolve(string clrType) =>
        _byClrType.TryGetValue(Normalize(clrType), out var list) ? list : [];

    /// <summary>
    /// Keys are matched on "Namespace.Type, Assembly" only. Assembly-qualified names
    /// stored by an older build carry its version, so an exact match dead-lettered
    /// every pending message after an upgrade (audit.recorded from 1.1.8 -> 1.1.9).
    /// </summary>
    private static string Normalize(string key)
    {
        var parts = key.Split(',');
        return parts.Length >= 2 ? $"{parts[0].Trim()}, {parts[1].Trim()}" : key.Trim();
    }

    private static IEnumerable<Type> SafeTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t is not null)!; }
    }
}

/// <summary>Batch fairness for the job runner (INITIATIVE 4): the due query
/// is priority-ordered, so a flood of one job type would otherwise starve
/// every other handler for whole batches. Interleaving round-robins the
/// already-ordered ids by job type — within-type order (priority, age) is
/// preserved, and every represented type gets an early slot.</summary>
public static class JobDispatchPlanner
{
    public static IReadOnlyList<Guid> InterleaveByJobType(IEnumerable<(Guid Id, string JobType)> orderedDue)
    {
        var groups = new List<(string JobType, Queue<Guid> Ids)>();
        var byType = new Dictionary<string, Queue<Guid>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, jobType) in orderedDue)
        {
            var key = jobType ?? string.Empty;
            if (!byType.TryGetValue(key, out var queue))
            {
                queue = new Queue<Guid>();
                byType[key] = queue;
                groups.Add((key, queue));
            }
            queue.Enqueue(id);
        }

        var plan = new List<Guid>();
        bool drained;
        do
        {
            drained = true;
            foreach (var (_, ids) in groups)
            {
                if (ids.Count > 0) { plan.Add(ids.Dequeue()); drained = false; }
            }
        } while (!drained);
        return plan;
    }
}
