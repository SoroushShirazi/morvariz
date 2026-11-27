// Hygiene gate: async/DI/nullability conventions that are cheap to enforce
// and expensive to discover in production.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace DentalLab.ArchitectureTests;

public sealed class HygieneRuleTests
{
    private static readonly Assembly ApplicationAssembly = typeof(Application.Events.IIntegrationEvent).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(DentalLab.Infrastructure.InfrastructureServices).Assembly;

    [Fact]
    public void Application_and_Infrastructure_must_not_have_public_async_void_methods()
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        var offenders = new List<string>();
        foreach (var assembly in new[] { ApplicationAssembly, InfrastructureAssembly })
        {
            foreach (var type in assembly.GetTypes())
            {
                foreach (var method in type.GetMethods(flags))
                {
                    if (method.ReturnType != typeof(void)) continue;
                    if (method.GetCustomAttribute<AsyncStateMachineAttribute>() is null) continue;
                    offenders.Add($"{type.FullName}.{method.Name} (public async void)");
                }
            }
        }

        Assert.True(offenders.Count == 0,
            "Public async void methods fire-and-forget exceptions and cannot be awaited:\n"
            + string.Join("\n", offenders));
    }

    [Fact]
    public void Every_layer_project_must_enable_nullable_reference_types()
    {
        var offenders = new List<string>();
        foreach (var project in new[] { "DentalLab.Domain", "DentalLab.Application", "DentalLab.Infrastructure", "DentalLab.Api" })
        {
            var text = SourceTree.ReadProjectFile(project);
            if (!Regex.IsMatch(text, @"<Nullable>\s*enable\s*</Nullable>", RegexOptions.IgnoreCase))
                offenders.Add($"{project}.csproj is missing <Nullable>enable</Nullable>");
        }

        Assert.True(offenders.Count == 0, "Nullable reference types are disabled:\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void Hand_written_code_must_not_disable_nullable_reference_types()
    {
        // EF migrations and designer files are generated with #nullable disable;
        // they are excluded by SourceTree. Hand-written layer code is not.
        var hits = new List<(string File, int Line, string Text)>();
        foreach (var project in new[] { "DentalLab.Domain", "DentalLab.Application", "DentalLab.Infrastructure", "DentalLab.Api" })
            hits.AddRange(SourceTree.FindLines(project, null, "#nullable disable"));

        Assert.True(hits.Count == 0,
            "Hand-written code disables nullable reference types:\n"
            + string.Join("\n", hits.Select(h => $"{h.File}:{h.Line}: {h.Text}")));
    }

    [Fact]
    public void Application_and_Infrastructure_must_not_use_async_void_lambdas_as_event_handlers()
    {
        // Source-level companion to the reflection rule: catches `async void`
        // lambda syntax that the compiler turns into a generated method.
        var offenders = new List<(string File, int Line, string Text)>();
        foreach (var project in new[] { "DentalLab.Application", "DentalLab.Infrastructure" })
            offenders.AddRange(SourceTree.FindLines(project, null, "async void"));

        Assert.True(offenders.Count == 0,
            "async void found in Application/Infrastructure:\n"
            + string.Join("\n", offenders.Select(h => $"{h.File}:{h.Line}: {h.Text}")));
    }
}
