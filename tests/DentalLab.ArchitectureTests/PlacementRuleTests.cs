// Placement gate: types must be where their role says they are. These rules
// keep the folder/namespace map predictable for both humans and tooling.

using System.Reflection;

namespace DentalLab.ArchitectureTests;

public sealed class PlacementRuleTests
{
    private static readonly Assembly DomainAssembly = typeof(Domain.Common.Error).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Application.Events.IIntegrationEvent).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(DentalLab.Infrastructure.InfrastructureServices).Assembly;
    private static readonly Assembly ApiAssembly = typeof(Program).Assembly;

    [Fact]
    public void Public_Endpoints_types_must_live_in_DentalLab_Api_Endpoints()
    {
        var endpointTypes = ApiAssembly.GetTypes()
            .Where(t => t.IsPublic && t.Name.EndsWith("Endpoints", StringComparison.Ordinal))
            .ToList();

        var offenders = endpointTypes
            .Where(t => t.Namespace != "DentalLab.Api.Endpoints")
            .Select(t => $"{t.FullName} (namespace {t.Namespace})")
            .ToList();

        Assert.True(offenders.Count == 0,
            "Public *Endpoints types outside DentalLab.Api.Endpoints:\n" + string.Join("\n", offenders));
        Assert.True(endpointTypes.Count > 50,
            "Endpoint scan produced too few types; the architecture test itself may be broken.");
    }

    [Fact]
    public void Ports_must_live_in_the_Application_layer()
    {
        var portTypes = new[] { DomainAssembly, ApplicationAssembly, InfrastructureAssembly, ApiAssembly }
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsInterface
                        && (t.Name.EndsWith("Store", StringComparison.Ordinal)
                            || t.Name.EndsWith("Port", StringComparison.Ordinal)))
            .ToList();

        var offenders = portTypes
            .Where(t => t.Namespace is null
                        || !(t.Namespace == "DentalLab.Application"
                             || t.Namespace.StartsWith("DentalLab.Application.", StringComparison.Ordinal)))
            .Select(t => $"{t.FullName} (namespace {t.Namespace})")
            .ToList();

        Assert.True(offenders.Count == 0,
            "I*Store/I*Port interfaces outside the Application layer:\n" + string.Join("\n", offenders));
        Assert.True(portTypes.Count > 100,
            "Port scan produced too few types; the architecture test itself may be broken.");
    }

    [Fact]
    public void Domain_must_not_contain_dto_types()
    {
        var dtoTypes = DomainAssembly.GetTypes()
            .Where(t => t.Name.EndsWith("Dto", StringComparison.Ordinal)
                        || t.Name.EndsWith("DTO", StringComparison.Ordinal)
                        || t.Name.EndsWith("ViewModel", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(dtoTypes.Count == 0,
            "DTO/ViewModel types found in Domain (use Application contracts instead):\n"
            + string.Join("\n", dtoTypes));
        Assert.True(DomainAssembly.GetTypes().Length > 50,
            "Domain scan produced too few types; the architecture test itself may be broken.");
    }
}
