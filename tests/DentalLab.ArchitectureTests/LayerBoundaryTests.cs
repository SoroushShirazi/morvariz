// Layer gate: dependencies point inward. These tests fail on a single
// forbidden type reference or project reference; the message names the type
// (or file:line for source-level rules) that broke the rule.

using NetArchTest.Rules;

namespace DentalLab.ArchitectureTests;

public sealed class LayerBoundaryTests
{
    private static readonly System.Reflection.Assembly DomainAssembly = typeof(Domain.Common.Error).Assembly;
    private static readonly System.Reflection.Assembly ApplicationAssembly = typeof(Application.Events.IIntegrationEvent).Assembly;
    private static readonly System.Reflection.Assembly InfrastructureAssembly = typeof(DentalLab.Infrastructure.InfrastructureServices).Assembly;
    private static readonly System.Reflection.Assembly ApiAssembly = typeof(Program).Assembly;

    private static readonly string[] DomainForbiddenDependencies =
    [
        "DentalLab.Application", "DentalLab.Infrastructure", "DentalLab.Api",
        "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore",
        "Microsoft.Extensions.Hosting", "Microsoft.Extensions.DependencyInjection",
        "Microsoft.Extensions.Configuration", "Microsoft.Extensions.Logging",
        "Microsoft.Extensions.Options", "Microsoft.Extensions.Caching",
        "Microsoft.Extensions.Identity", "Microsoft.Extensions.Diagnostics",
        "System.Data.SqlClient", "Microsoft.Data.SqlClient",
        "Serilog", "FluentValidation", "OpenTelemetry"
    ];

    private static readonly string[] ApplicationForbiddenDependencies =
    [
        "DentalLab.Infrastructure", "DentalLab.Api",
        "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore",
        "Microsoft.Data.SqlClient", "System.Data.SqlClient",
        "Microsoft.Extensions.Hosting", "Serilog"
    ];

    [Fact]
    public void Domain_must_not_depend_on_outer_layers_or_infrastructure_packages()
    {
        var result = Types.InAssembly(DomainAssembly)
            .Should().NotHaveDependencyOnAny(DomainForbiddenDependencies)
            .GetResult();

        Assert.True(result.IsSuccessful,
            "Domain depends on a forbidden layer/package:\n"
            + string.Join("\n", result.FailingTypeNames ?? []));

        var badReferences = DomainAssembly.GetReferencedAssemblies()
            .Where(a => a.Name is not null
                        && DomainForbiddenDependencies.Any(f => a.Name.StartsWith(f, StringComparison.OrdinalIgnoreCase)))
            .Select(a => a.Name!)
            .ToList();
        Assert.True(badReferences.Count == 0,
            "Domain assembly references forbidden assemblies: " + string.Join(", ", badReferences));

        // The strongest lock: Domain is a BCL-only project. Adding any package or
        // project reference requires an ADR, not a silent csproj edit.
        var project = SourceTree.ReadProjectFile("DentalLab.Domain");
        Assert.DoesNotContain("<PackageReference", project, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<ProjectReference", project, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Application_must_not_depend_on_infrastructure_ef_or_aspnetcore()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .Should().NotHaveDependencyOnAny(ApplicationForbiddenDependencies)
            .GetResult();

        Assert.True(result.IsSuccessful,
            "Application depends on Infrastructure/EF/AspNetCore:\n"
            + string.Join("\n", result.FailingTypeNames ?? []));

        var badReferences = ApplicationAssembly.GetReferencedAssemblies()
            .Where(a => a.Name is not null
                        && ApplicationForbiddenDependencies.Any(f =>
                            a.Name.StartsWith(f, StringComparison.OrdinalIgnoreCase)
                            && !a.Name.Equals("Microsoft.Extensions.Hosting", StringComparison.OrdinalIgnoreCase)))
            .Select(a => a.Name!)
            .ToList();
        Assert.True(badReferences.Count == 0,
            "Application assembly references forbidden assemblies: " + string.Join(", ", badReferences));

        var project = SourceTree.ReadProjectFile("DentalLab.Application");
        foreach (var forbidden in new[] { "DentalLab.Infrastructure", "DentalLab.Api", "EntityFrameworkCore", "AspNetCore" })
            Assert.DoesNotContain(forbidden, project, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Api_endpoints_must_not_open_a_DbContext_or_execute_raw_sql()
    {
        var result = Types.InAssembly(ApiAssembly)
            .That().ResideInNamespaceStartingWith("DentalLab.Api.Endpoints")
            .Should().NotHaveDependencyOnAny(
                "DentalLab.Infrastructure.Persistence.OperationsDbContext",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.Data.SqlClient",
                "System.Data.SqlClient",
                "System.Data.Common")
            .GetResult();

        Assert.True(result.IsSuccessful,
            "Endpoint types reference a DbContext / EF / SQL client:\n"
            + string.Join("\n", result.FailingTypeNames ?? []));

        // Source-level lock for the exact rule wording ("Endpoints/**"): a new
        // endpoint that opens a context or drops to raw SQL is caught even if the
        // dependency hides behind a helper signature.
        var hits = SourceTree.FindLines("DentalLab.Api", "Endpoints",
            "OperationsDbContext",
            "DbContext",
            "ExecuteSqlRaw",
            "ExecuteSqlInterpolated",
            "FromSqlRaw",
            "FromSqlInterpolated",
            "SqlQuery",
            "SqlCommand",
            "SqlConnection",
            "GetDbConnection",
            ".Database").ToList();

        Assert.True(hits.Count == 0,
            "Endpoint source opens a DbContext or executes SQL directly:\n"
            + string.Join("\n", hits.Select(h => $"{h.File}:{h.Line}: {h.Text}")));

        Assert.True(ApiAssembly.GetTypes().Count(t => t.IsPublic && t.Name.EndsWith("Endpoints", StringComparison.Ordinal)) > 50,
            "Endpoint scan produced too few types; the architecture test itself may be broken.");
    }

    [Fact]
    public void Domain_must_not_contain_service_orchestration_classes()
    {
        var offenders = DomainAssembly.GetTypes()
            .Where(t => t.IsClass && t.Name.EndsWith("Service", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "Domain contains orchestration/service classes (business rules belong in Application):\n"
            + string.Join("\n", offenders));

        Assert.True(DomainAssembly.GetTypes().Length > 50,
            "Domain scan produced too few types; the architecture test itself may be broken.");
    }

    [Fact]
    public void Infrastructure_must_not_contain_business_policy_classes_that_shadow_Application()
    {
        var offenders = InfrastructureAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && !t.IsNested)
            .Where(t => !t.Namespace?.Contains(".Migrations", StringComparison.Ordinal) == true)
            .Where(t => !t.Name.EndsWith("Configuration", StringComparison.Ordinal)
                        && !t.Name.EndsWith("Store", StringComparison.Ordinal)
                        && !t.Name.EndsWith("Options", StringComparison.Ordinal)
                        && !t.Name.EndsWith("Attribute", StringComparison.Ordinal))
            .Where(t => t.Name.EndsWith("Policy", StringComparison.Ordinal)
                        || t.Name.EndsWith("Rule", StringComparison.Ordinal)
                        || t.Name.EndsWith("Eligibility", StringComparison.Ordinal)
                        || t.Name.EndsWith("Pricing", StringComparison.Ordinal)
                        || t.Name.EndsWith("Discount", StringComparison.Ordinal)
                        || t.Name.EndsWith("Quota", StringComparison.Ordinal)
                        || t.Name.EndsWith("Decision", StringComparison.Ordinal))
            .Where(t => !t.GetInterfaces().Any(i =>
                i.IsGenericType && i.GetGenericTypeDefinition().FullName == "Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1"))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "Infrastructure contains business-rule classes that shadow Application policies:\n"
            + string.Join("\n", offenders));

        Assert.True(InfrastructureAssembly.GetTypes().Length > 100,
            "Infrastructure scan produced too few types; the architecture test itself may be broken.");
    }

    [Fact]
    public void Infrastructure_must_not_reference_the_Api_or_presentation_layer()
    {
        // Assembly and project references are the compile-time truth; scanning
        // every Infrastructure type with NetArchTest is needlessly expensive.
        var badReferences = InfrastructureAssembly.GetReferencedAssemblies()
            .Where(a => a.Name is not null
                        && a.Name.StartsWith("DentalLab.Api", StringComparison.OrdinalIgnoreCase))
            .Select(a => a.Name!)
            .ToList();

        Assert.True(badReferences.Count == 0,
            "Infrastructure assembly references Api: " + string.Join(", ", badReferences));

        var project = SourceTree.ReadProjectFile("DentalLab.Infrastructure");
        Assert.DoesNotContain("DentalLab.Api", project, StringComparison.OrdinalIgnoreCase);
    }
}
