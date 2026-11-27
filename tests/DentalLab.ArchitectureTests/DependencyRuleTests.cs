// M03: layer dependency rules (ADR-0002/0003, dependency-rules.md). These tests ARE the gate:
// a forbidden reference fails the build pipeline, not just a review checklist.

using NetArchTest.Rules;

namespace DentalLab.ArchitectureTests;

public sealed class DependencyRuleTests
{
    private static readonly string ApplicationAssembly = "DentalLab.Application";
    private static readonly string InfrastructureAssembly = "DentalLab.Infrastructure";
    private static readonly string ApiAssembly = "DentalLab.Api";

    [Fact]
    public void Domain_depends_on_nothing_but_the_framework()
    {
        var result = Types.InAssembly(typeof(Domain.Common.Error).Assembly)
            .Should()
            .NotHaveDependencyOnAny(
                ApplicationAssembly, InfrastructureAssembly, ApiAssembly,
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "Microsoft.Extensions.Hosting",
                "Serilog",
                "FluentValidation",
                "OpenTelemetry")
            .GetResult();

        Assert.True(result.IsSuccessful, "Domain layer violation: " + string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Application_depends_only_on_Domain()
    {
        var result = Types.InAssembly(typeof(Application.Events.IIntegrationEvent).Assembly)
            .Should()
            .NotHaveDependencyOnAny(
                InfrastructureAssembly, ApiAssembly,
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "Microsoft.Extensions.Hosting",
                "Serilog")
            .GetResult();

        Assert.True(result.IsSuccessful, "Application layer violation: " + string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Api_must_not_reference_EntityFramework()
    {
        var result = Types.InAssembly(typeof(Program).Assembly)
            .Should()
            .NotHaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        Assert.True(result.IsSuccessful, "Api references EF Core: " + string.Join("; ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Neither_Domain_nor_Application_may_reference_Infrastructure()
    {
        var domain = Types.InAssembly(typeof(Domain.Common.Error).Assembly)
            .Should().NotHaveDependencyOn(InfrastructureAssembly).GetResult();
        var application = Types.InAssembly(typeof(Application.Events.IIntegrationEvent).Assembly)
            .Should().NotHaveDependencyOn(InfrastructureAssembly).GetResult();

        Assert.True(domain.IsSuccessful, "Domain -> Infrastructure: " + string.Join("; ", domain.FailingTypeNames ?? []));
        Assert.True(application.IsSuccessful, "Application -> Infrastructure: " + string.Join("; ", application.FailingTypeNames ?? []));
    }

    // Batch100: tenant filters must never be bypassed above Infrastructure.
    // All IgnoreQueryFilters call sites live in Infrastructure stores (each
    // re-pins OrgId explicitly); Application services only see filtered sets.
    [Fact]
    public void Application_must_not_bypass_tenant_filters()
    {
        var result = Types.InAssembly(typeof(Application.Events.IIntegrationEvent).Assembly)
            .Should()
            .NotHaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        Assert.True(result.IsSuccessful, "Application touches EF Core (filter bypass risk): " + string.Join("; ", result.FailingTypeNames ?? []));
    }

    // Batch100: controllers must go through Application services, never touch
    // the DbContext directly (verified: zero references; services own transactions).
    // Note: Api legitimately references Infrastructure for composition
    // (AddDentalLabInfrastructure) and the failure classifier — only the
    // context itself is banned here.
    [Fact]
    public void Api_must_not_reference_the_operations_context()
    {
        var result = Types.InAssembly(typeof(Program).Assembly)
            .Should()
            .NotHaveDependencyOn("DentalLab.Infrastructure.Persistence.OperationsDbContext")
            .GetResult();

        Assert.True(result.IsSuccessful, "Api references OperationsDbContext: " + string.Join("; ", result.FailingTypeNames ?? []));
    }
}
