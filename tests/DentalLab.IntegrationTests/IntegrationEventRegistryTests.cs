// The outbox stores an assembly-qualified event type. An upgrade changes the
// assembly version, so an exact key match dead-letters every pending message.
// The registry must resolve by type + assembly name only.
using System.Reflection;
using DentalLab.Application.Audit;
using DentalLab.Infrastructure.Processing;
using Xunit;

namespace DentalLab.IntegrationTests;

public sealed class IntegrationEventRegistryTests
{
    [Fact]
    public void Resolves_an_event_stored_by_an_older_assembly_version()
    {
        var registry = new IntegrationEventRegistry();
        registry.Scan(Assembly.GetAssembly(typeof(IntegrationEventRegistry))!);

        var current = registry.Resolve(typeof(AuditRecorded).AssemblyQualifiedName!);
        Assert.NotEmpty(current);

        var fromPreviousRelease =
            $"{typeof(AuditRecorded).FullName}, {typeof(AuditRecorded).Assembly.GetName().Name}, Version=1.1.8.0, Culture=neutral, PublicKeyToken=null";
        var resolved = registry.Resolve(fromPreviousRelease);

        Assert.Equal(current.Count, resolved.Count);
        Assert.Equal(current[0].EventType, resolved[0].EventType);
    }

    [Fact]
    public void Unknown_event_stays_unresolved()
    {
        var registry = new IntegrationEventRegistry();
        registry.Scan(Assembly.GetAssembly(typeof(IntegrationEventRegistry))!);
        Assert.Empty(registry.Resolve("DentalLab.Application.Nope.Missing, DentalLab.Application, Version=1.0.0.0"));
    }
}
