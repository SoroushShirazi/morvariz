// KNOWN VIOLATIONS — intentionally red until the production code is fixed.
//
// These are real invariants, not aspirational style: each test below fails on
// the current branch, and every failure is recorded in
// docs/architecture/dependency-rules.md under "Known violations". Do not weaken
// a rule or add an exception to make this class green; fix the call site.

using System.Reflection;

namespace DentalLab.ArchitectureTests;

public sealed class KnownBoundaryViolationTests
{
    private static readonly Assembly ApplicationAssembly = typeof(Application.Events.IIntegrationEvent).Assembly;
    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;

    [Fact]
    public void Ports_must_live_in_a_Ports_namespace()
    {
        // Convention: a module-local port is `DentalLab.Application.<Module>.Ports`.
        // The Application root is reserved for shared ports; an implementation
        // sub-namespace (e.g. Workflows.Engine) is never a port home.
        var offenders = ApplicationAssembly.GetTypes()
            .Where(t => t.IsInterface
                        && (t.Name.EndsWith("Store", StringComparison.Ordinal)
                            || t.Name.EndsWith("Port", StringComparison.Ordinal)))
            .Where(t => !IsPortsNamespace(t.Namespace))
            .Select(t => $"{t.FullName} (namespace {t.Namespace})")
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        Assert.True(offenders.Count == 0,
            "Ports outside a Ports namespace (move the file and update the namespace):\n"
            + string.Join("\n", offenders));
    }

    [Fact]
    public void Api_endpoints_must_not_expose_Domain_entities()
    {
        // The API contract is an Application DTO. Domain.Common primitives,
        // enums and static constant holders are allowed; Domain classes/records
        // are not transport types.
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        var offenders = new HashSet<string>(StringComparer.Ordinal);
        foreach (var endpoint in ApiAssembly.GetTypes()
                     .Where(t => t.IsPublic && !t.IsNested
                                 && t.Namespace == "DentalLab.Api.Endpoints"
                                 && t.Name.EndsWith("Endpoints", StringComparison.Ordinal)))
        {
            foreach (var member in endpoint.GetMembers(flags))
            {
                var types = member switch
                {
                    MethodInfo method => new[] { method.ReturnType }
                        .Concat(method.GetParameters().Select(p => p.ParameterType)),
                    FieldInfo field => [field.FieldType],
                    PropertyInfo property => [property.PropertyType],
                    _ => []
                };

                foreach (var type in types.SelectMany(UnwrapGeneric)
                             .Where(IsDomainEntity)
                             .Distinct())
                {
                    offenders.Add($"{endpoint.Name}.{member.Name} -> {type.FullName}");
                }
            }
        }

        Assert.True(offenders.Count == 0,
            "Api endpoints expose Domain entities instead of Application contracts:\n"
            + string.Join("\n", offenders.OrderBy(x => x, StringComparer.Ordinal)));
    }

    [Fact]
    public void Api_endpoints_must_not_resolve_services_from_HttpContext()
    {
        // Endpoint dependencies are constructor/parameter injected. Resolving
        // from HttpContext.RequestServices hides the dependency graph and makes
        // it possible to reach a DbContext from an endpoint without a signature.
        var hits = SourceTree.FindLines("DentalLab.Api", "Endpoints",
            "RequestServices", "GetRequiredService").ToList();

        Assert.True(hits.Count == 0,
            "Api endpoints use the request service locator:\n"
            + string.Join("\n", hits.Select(h => $"{h.File}:{h.Line}: {h.Text}")));
    }

    [Fact]
    public void Application_must_not_create_DI_scopes()
    {
        // Scope creation is a composition-root concern. Application code that
        // calls CreateScope/GetRequiredService hides dependencies and can escape
        // the tenant/unit-of-work boundary of the current use case.
        var hits = SourceTree.FindLines("DentalLab.Application", null,
            "CreateScope(", "GetRequiredService<").ToList();

        Assert.True(hits.Count == 0,
            "Application creates DI scopes or resolves services manually:\n"
            + string.Join("\n", hits.Select(h => $"{h.File}:{h.Line}: {h.Text}")));
    }

    private static bool IsPortsNamespace(string? ns) =>
        ns == "DentalLab.Application"
        || (ns is not null && ns.Split('.').Contains("Ports", StringComparer.Ordinal));

    private static bool IsDomainEntity(Type type) =>
        type.Namespace is not null
        && type.Namespace.StartsWith("DentalLab.Domain.", StringComparison.Ordinal)
        && type.Namespace != "DentalLab.Domain.Common"
        && type.IsClass
        && !type.IsAbstract;

    private static IEnumerable<Type> UnwrapGeneric(Type type)
    {
        yield return type;

        if (type.IsArray)
        {
            foreach (var inner in UnwrapGeneric(type.GetElementType()!)) yield return inner;
        }

        if (!type.IsGenericType) yield break;
        foreach (var argument in type.GetGenericArguments())
            foreach (var inner in UnwrapGeneric(argument))
                yield return inner;
    }
}
