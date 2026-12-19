// Module boundary gate: the Application layer is a modular monolith. Each
// DentalLab.Application.<Module> namespace may reference only the modules in
// the curated matrix below (plus the shared kernel). New cross-module edges
// must be added here deliberately, with a port or contract behind them.

using System.Reflection;
using System.Text.RegularExpressions;
using NetArchTest.Rules;

namespace DentalLab.ArchitectureTests;

public sealed class ModuleBoundaryTests
{
    private static readonly Assembly ApplicationAssembly = typeof(Application.Events.IIntegrationEvent).Assembly;

    // Cross-cutting Application namespaces every module may use. Identity is the
    // authenticated tenant/membership context; Audit/Events/Outbox/Persistence/
    // Tenancy/Queue are platform plumbing; Common is the shared primitive area.
    private static readonly HashSet<string> SharedModules = new(StringComparer.Ordinal)
    {
        "Audit", "Common", "Events", "Identity", "Outbox", "Persistence", "Queue", "Tenancy"
    };

    // Curated edges observed in the codebase (2026-11-23). This is a lock-in,
    // not an aspiration: adding an edge requires a deliberate edit here.
    private static readonly Dictionary<string, string[]> AllowedModuleEdges = new(StringComparer.Ordinal)
    {
        ["AI"] = ["Cases", "Documents", "Equipment", "Files", "Forecasting", "Inventory", "KnowledgeAssistant", "Ops", "Quality", "QualityIntelligence", "Workflows"],
        ["Analytics"] = ["Cases", "Crm", "Dispatch", "Enterprise", "Equipment", "Feedback", "Finance", "Inventory", "Notifications", "Procurement", "Quality"],
        ["Automation"] = ["Cases", "Notifications"],
        ["Branding"] = ["Files"],
        ["Capa"] = ["Collaboration", "Files", "Notifications", "Quality"],
        ["Costing"] = ["Notifications"],
        ["Cases"] = ["Catalog", "Collaboration", "Crm", "Dispatch", "Enterprise", "Equipment", "Files", "Finance", "Integration", "Inventory", "Notifications", "Portal", "Prescriptions", "Quality", "Studio"],
        ["Catalog"] = ["Crm"],
        ["Collaboration"] = ["Cases", "Crm", "Files", "Notifications", "Portal"],
        ["Commercial"] = ["Cases", "Catalog", "Crm"],
        ["Comparison"] = ["Cases", "Files", "Mesh", "Reviews", "Studio"],
        ["Crm"] = ["Cases", "Catalog", "Dispatch", "Enterprise", "Feedback", "Files", "Finance"],
        ["Delivery"] = ["Notifications", "Saas"],
        ["Dispatch"] = ["Cases", "Crm", "Integration", "Portal", "Quality"],
        ["Documents"] = ["Cases", "Catalog", "Equipment", "Files", "Inventory", "Knowledge"],
        ["Enterprise"] = ["Cases", "Crm", "Dispatch", "Equipment", "Files", "Finance", "Integration", "Inventory", "Knowledge", "Procurement", "Quality", "Scheduling"],
        ["Equipment"] = ["Enterprise", "Files", "Inventory", "Scheduling", "Workforce"],
        ["Exceptions"] = ["Cases", "Dispatch", "Feedback", "Finance", "Inventory"],
        ["Feedback"] = ["Cases", "Crm", "Dispatch"],
        ["Files"] = ["Cases"],
        ["Finance"] = ["Cases", "Commercial", "Crm", "Enterprise", "Integration"],
        ["Governance"] = ["Cases", "Dispatch", "Equipment", "Finance", "Knowledge", "Procurement", "Quality", "Workforce"],
        ["Identity"] = ["Branding", "Crm", "Delivery", "Notifications", "Saas"],
        ["Import"] = ["Catalog"],
        ["Intake"] = ["AI", "Cases", "Crm", "Files"],
        ["Integration"] = ["Cases", "Catalog", "Crm", "Dispatch", "Equipment", "Files", "Finance", "Quality", "Saas"],
        ["Inventory"] = ["Cases", "Enterprise", "Notifications", "Procurement", "Quality"],
        ["Knowledge"] = ["Catalog", "Equipment", "Files", "Inventory"],
        ["KnowledgeAssistant"] = ["Documents", "Files", "Knowledge"],
        ["Licensing"] = ["Saas"],
        ["Mesh"] = ["Files"],
        ["Onboarding"] = ["Cases", "Crm", "OrgStructure", "Workflows"],
        ["Portal"] = ["Cases", "Catalog", "Collaboration", "Crm", "Dispatch", "Enterprise", "Files", "Finance", "Intake", "Notifications", "Quality", "Reviews", "Scheduling"],
        ["Prescriptions"] = ["Cases", "Catalog", "Collaboration", "Crm", "Files", "Inventory", "Notifications"],
        ["Procurement"] = ["Cases", "Catalog", "Enterprise", "Inventory", "Knowledge"],
        ["ProductionExecution"] = ["Cases", "Enterprise", "Equipment", "Inventory", "Quality", "Scheduling"],
        ["Quality"] = ["Cases", "Catalog", "Crm", "Dispatch", "Enterprise", "Equipment", "Files", "Integration", "Inventory", "Notifications", "Studio"],
        ["QualityIntelligence"] = ["Quality"],
        ["Reviews"] = ["Cases", "Comparison", "Crm", "Files", "Mesh", "Notifications", "Portal", "Studio"],
        ["Saas"] = ["Notifications", "Ops"],
        ["Scheduling"] = ["Cases", "Enterprise", "Equipment", "Inventory", "Notifications", "Workforce"],
        ["Search"] = ["Cases", "Crm", "Enterprise"],
        ["Studio"] = ["Cases", "Files", "Mesh"],
        ["Workbench"] = ["Cases", "Notifications"],
        ["Workflows"] = ["AI", "Notifications"],
        ["Workforce"] = ["Cases", "Enterprise", "Equipment", "Files", "Knowledge", "Notifications"],
    };

    private static IReadOnlyList<string> DiscoverModules() =>
        ApplicationAssembly.GetTypes()
            .Select(t => t.Namespace)
            .Where(ns => ns is not null
                         && ns.StartsWith("DentalLab.Application.", StringComparison.Ordinal)
                         && ns.Count(c => c == '.') >= 2)
            .Select(ns => ns!.Split('.')[2])
            .Distinct(StringComparer.Ordinal)
            .OrderBy(m => m, StringComparer.Ordinal)
            .ToList();

    private static string ModulePattern(string module) =>
        "^DentalLab\\.Application\\." + Regex.Escape(module) + "(\\.|$)";

    private sealed record ModuleReference(string From, string To, string File, int Line);

    private static List<ModuleReference> ScanModuleReferences()
    {
        var modules = DiscoverModules();
        var relativePattern = new Regex(
            @"\b(" + string.Join("|", modules.Select(Regex.Escape)) + @")\.[A-Z]",
            RegexOptions.Compiled);
        var fullyQualifiedPattern = new Regex(
            @"DentalLab\.Application\.([A-Z][A-Za-z0-9]*)",
            RegexOptions.Compiled);
        var namespacePattern = new Regex(@"^namespace\s+([\w.]+)", RegexOptions.Multiline);
        var references = new List<ModuleReference>();

        foreach (var file in SourceTree.EnumerateCs("DentalLab.Application", null))
        {
            var text = SourceTree.ReadStripped(file);
            var ns = namespacePattern.Match(text).Groups[1].Value;
            if (string.IsNullOrEmpty(ns)) continue;

            var source = ns.Split('.')[2];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var relative = Path.GetRelativePath(SourceTree.Root, file).Replace('\\', '/');

            foreach (var match in fullyQualifiedPattern.Matches(text).Cast<Match>()
                         .Concat(relativePattern.Matches(text).Cast<Match>()))
            {
                var target = match.Groups[1].Value;
                if (target == source || SharedModules.Contains(target) || !seen.Add(target)) continue;

                var line = text.AsSpan(0, match.Index).Count('\n') + 1;
                references.Add(new ModuleReference(source, target, relative, line));
            }
        }

        return references;
    }

    [Fact]
    public void Application_modules_may_only_reference_the_curated_matrix()
    {
        var applicationTypes = Types.InAssembly(ApplicationAssembly);
        var modules = DiscoverModules();
        var known = modules.ToHashSet(StringComparer.Ordinal);

        // Guard the matrix itself: every key and target must be a real module,
        // otherwise a typo would silently open a hole.
        foreach (var (module, targets) in AllowedModuleEdges)
        {
            Assert.True(known.Contains(module), $"Matrix key '{module}' is not an Application module.");
            foreach (var target in targets)
                Assert.True(known.Contains(target), $"Matrix edge '{module} -> {target}' targets an unknown module.");
        }

        var failures = new List<string>();
        foreach (var module in modules)
        {
            string[] edges = AllowedModuleEdges.TryGetValue(module, out var found) ? found : [];
            var allowed = edges.ToHashSet(StringComparer.Ordinal);
            var disallowed = modules
                .Where(m => m != module && !SharedModules.Contains(m) && !allowed.Contains(m))
                .Select(m => "DentalLab.Application." + m)
                .ToArray();

            var result = applicationTypes
                .That().ResideInNamespaceMatching(ModulePattern(module))
                .Should().NotHaveDependencyOnAny(disallowed)
                .GetResult();

            if (result.IsSuccessful) continue;

            var offenders = new List<string>();
            foreach (var target in disallowed)
            {
                var dependency = applicationTypes
                    .That().ResideInNamespaceMatching(ModulePattern(module))
                    .ShouldNot().HaveDependencyOn(target)
                    .GetResult();
                if (!dependency.IsSuccessful)
                    offenders.Add($"{target}: {string.Join(", ", dependency.FailingTypeNames ?? [])}");
            }

            failures.Add($"{module}: {string.Join("; ", result.FailingTypeNames ?? [])}"
                         + (offenders.Count > 0 ? " | " + string.Join(" | ", offenders) : ""));
        }

        Assert.True(failures.Count == 0,
            "Application module boundary violations (add the edge to AllowedModuleEdges only if intentional):\n"
            + string.Join("\n", failures));
    }

    [Fact]
    public void Curated_matrix_edges_must_be_real()
    {
        // An allowlist that outlives the code it describes becomes a hole. The
        // graph is built from source references (using directives, fully
        // qualified names, and module-relative names such as Enterprise.BranchScope).
        var actual = ScanModuleReferences()
            .Select(r => (r.From, r.To))
            .ToHashSet();

        var unused = new List<string>();
        foreach (var (module, targets) in AllowedModuleEdges)
            foreach (var target in targets)
                if (!actual.Contains((module, target)))
                    unused.Add($"{module} -> {target}");

        Assert.True(unused.Count == 0,
            "Unused edges in AllowedModuleEdges (remove them; the matrix must reflect reality):\n"
            + string.Join("\n", unused));
    }

    [Fact]
    public void Application_must_not_reference_infrastructure_store_implementations()
    {
        // Store implementations live in Infrastructure.*.Stores. Application only
        // sees their I*Store ports; a concrete store reference here would be a
        // compile-time leak of the persistence model into a use case.
        var result = Types.InAssembly(ApplicationAssembly)
            .Should().NotHaveDependencyOnAny(
                "DentalLab.Infrastructure",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.Data.SqlClient",
                "System.Data.SqlClient")
            .GetResult();

        Assert.True(result.IsSuccessful,
            "Application references Infrastructure/EF store implementations:\n"
            + string.Join("\n", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Application_members_must_use_port_interfaces_not_store_classes()
    {
        // Constructor/field/property signatures are the DI contract. A concrete
        // *Store class (from any namespace) would mean the Application layer knows
        // the implementation; ports are interfaces.
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var violations = new List<string>();

        foreach (var type in ApplicationAssembly.GetTypes()
                     .Where(t => t.Namespace?.StartsWith("DentalLab.Application.") == true))
        {
            foreach (var field in type.GetFields(flags))
                if (IsConcreteStore(field.FieldType))
                    violations.Add($"{type.FullName}.{field.Name}: {field.FieldType.FullName}");
            foreach (var property in type.GetProperties(flags))
                if (IsConcreteStore(property.PropertyType))
                    violations.Add($"{type.FullName}.{property.Name}: {property.PropertyType.FullName}");
            foreach (var ctor in type.GetConstructors(flags))
                foreach (var parameter in ctor.GetParameters())
                    if (IsConcreteStore(parameter.ParameterType))
                        violations.Add($"{type.FullName} ctor param {parameter.Name}: {parameter.ParameterType.FullName}");
        }

        Assert.True(violations.Count == 0,
            "Application depends on concrete store classes instead of ports:\n" + string.Join("\n", violations));
    }

    private static bool IsConcreteStore(Type type) =>
        type is { IsClass: true, IsAbstract: false }
        && type.Name.EndsWith("Store", StringComparison.Ordinal)
        && !type.IsGenericTypeDefinition;
}

