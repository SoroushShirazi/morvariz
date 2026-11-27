// W1-3: authorization correctness + endpoint coverage.
//
// The matrix is built from the REAL host: WebApplicationFactory boots Program, and the
// assertions enumerate EndpointDataSource exactly as Kestrel would route requests. That
// makes accidental anonymity, typo'd policies, dead scopes and endpoint/policy drift fail
// the build instead of waiting for a pen test.
//
// What is asserted:
//  1. Every endpoint carries authorization metadata OR is a reviewed allowlist entry
//     (AuthorizationMatrixAllowlist) — no endpoint is anonymous by accident.
//  2. The anonymous set equals the allowlist exactly, in both directions: new anonymous
//     endpoints and stale allowlist entries both fail.
//  3. Every policy string is `perm:<catalog-permission>` and the permission exists in
//     PermissionCatalog.All; role/scheme policies and unknown policies fail.
//  4. AllowAnonymous and [Authorize] never coexist on one endpoint (the anonymous flag wins
//     at runtime — that combination is always a bug).
//  5. No two endpoints claim the same method+route (ambiguous match at runtime).
//  6. HTTP proof: a live token that holds only `cases.read` gets 403 from sampled endpoints
//     in cases/quality/finance/inventory/saas/governance/etc., while the cases.read control
//     returns 200 (proves the token itself is valid).
//  7. HTTP proof: every non-allowlisted endpoint answers 401 to an anonymous caller, and every
//     custom-authentication endpoint refuses anonymous callers — nothing 2xx outside the
//     reviewed public surface.
//
// Regeneration: tools/authz-matrix.ps1 sets AUTHZ_MATRIX_OUT and runs GenerateMatrixArtifacts.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DentalLab.Api.Authorization;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AuthorizationMatrixTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private const string MatrixOutVariable = "AUTHZ_MATRIX_OUT";

    private readonly ApiFactory _factory;

    // TestDatabase is intentionally unused: constructing it migrates + resets the shared DB.
    public AuthorizationMatrixTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    // ------------------------------------------------------------------ model

    private sealed record AuthorizeRule(string? Policy, string? Roles, string? Schemes);

    private sealed record EndpointRow(
        string Method,
        string Route,
        string? Name,
        string Module,
        IReadOnlyList<AuthorizeRule> Rules,
        bool AllowAnonymous,
        bool AllowMemberless,
        IReadOnlyList<string> Accepts)
    {
        public string Key => $"{Method} {Route}";

        public IReadOnlyList<string> Policies =>
            Rules.Select(r => r.Policy).Where(p => !string.IsNullOrEmpty(p)).Select(p => p!).ToList();

        public IReadOnlyList<string> Permissions =>
            Policies.Where(p => p.StartsWith("perm:", StringComparison.Ordinal))
                .Select(p => p["perm:".Length..]).ToList();
    }

    private static IReadOnlyList<EndpointRow> BuildMatrix(IServiceProvider services)
    {
        var source = services.GetRequiredService<EndpointDataSource>();
        var rows = new List<EndpointRow>();
        foreach (var endpoint in source.Endpoints.OfType<RouteEndpoint>())
        {
            var route = "/" + (endpoint.RoutePattern.RawText ?? string.Empty).TrimStart('/');
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"];
            var rules = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Select(d => new AuthorizeRule(
                    NullIfEmpty(d.Policy), NullIfEmpty(d.Roles), NullIfEmpty(d.AuthenticationSchemes)))
                .ToList();
            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var memberless = endpoint.Metadata.GetMetadata<AllowMemberlessAttribute>() is not null;
            var tags = endpoint.Metadata.GetOrderedMetadata<ITagsMetadata>()
                .SelectMany(t => t.Tags).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            var module = tags.Count > 0 ? tags[0] : ModuleFromRoute(route);
            var name = endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName;
            var accepts = endpoint.Metadata.GetMetadata<IAcceptsMetadata>()?.ContentTypes?.ToList() ?? [];
            foreach (var method in methods)
                rows.Add(new EndpointRow(method.ToUpperInvariant(), route, name, module, rules, anonymous, memberless, accepts));
        }
        return rows
            .OrderBy(r => r.Route, StringComparer.Ordinal)
            .ThenBy(r => r.Method, StringComparer.Ordinal)
            .ToList();
    }

    private static string ModuleFromRoute(string route)
    {
        if (route.StartsWith("/health", StringComparison.Ordinal)) return "Health";
        if (route.StartsWith("/openapi", StringComparison.Ordinal)) return "OpenAPI";
        if (route.StartsWith("/api/v1/saas", StringComparison.Ordinal)) return "SaaS";
        if (route.StartsWith("/api/v1/partner", StringComparison.Ordinal)) return "PartnerV1";
        if (route.StartsWith("/api/v1/deliveries", StringComparison.Ordinal)) return "Deliveries";
        return "Unclassified";
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>Machine name for the endpoint's authorization posture, shared by the CSV and
    /// the generated Markdown so the document never conflates custom authentication with
    /// public-by-omission anonymity.</summary>
    private static string PostureOf(EndpointRow row, AllowlistedEndpoint? entry) =>
        row.AllowAnonymous
            ? "explicit-anonymous"
            : row.Rules.Count == 0
                ? entry?.Posture == AuthPosture.CustomAuthentication ? "custom-authentication" : "implicit-anonymous"
                : "protected";

    private static string Describe(IReadOnlyList<AuthorizeRule> rules) =>
        rules.Count == 0
            ? "(no authorization metadata)"
            : string.Join(" + ", rules.Select(r =>
                r.Policy is not null ? r.Policy
                : r.Roles is not null ? "roles:" + r.Roles
                : "authenticated-only"));

    private static void DumpIfRequested(IReadOnlyList<EndpointRow> matrix)
    {
        var target = Environment.GetEnvironmentVariable(MatrixOutVariable);
        if (string.IsNullOrWhiteSpace(target)) return;
        Directory.CreateDirectory(target);

        var allowlist = AuthorizationMatrixAllowlist.Index();

        var csv = new StringBuilder();
        csv.AppendLine("module,endpoint_name,method,route,posture,authorization,permissions,allowlisted,justification");
        foreach (var row in matrix)
        {
            allowlist.TryGetValue(row.Key, out var entry);
            csv.AppendLine(string.Join(",",
                Q(row.Module), Q(row.Name ?? ""), row.Method, Q(row.Route), PostureOf(row, entry),
                Q(Describe(row.Rules)), Q(string.Join(";", row.Permissions)),
                entry is null ? "no" : "yes", Q(entry?.Justification ?? "")));
        }
        File.WriteAllText(Path.Combine(target, "authorization-matrix.csv"), csv.ToString());

        var markdown = new StringBuilder();
        markdown.AppendLine("| Module | Endpoint | Method | Route | Posture | Authorization | Permissions |");
        markdown.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var row in matrix)
        {
            allowlist.TryGetValue(row.Key, out var entry);
            markdown.AppendLine(
                $"| {row.Module} | {Escape(row.Name ?? "")} | {row.Method} | `{row.Route}` | {PostureOf(row, entry)} | " +
                $"{Escape(Describe(row.Rules))} | {Escape(string.Join(", ", row.Permissions))} |");
        }
        File.WriteAllText(Path.Combine(target, "authorization-matrix-table.md"), markdown.ToString());

        var summary = new StringBuilder();
        summary.AppendLine("## Counts");
        summary.AppendLine();
        summary.AppendLine("| Measure | Count |");
        summary.AppendLine("|---|---|");
        summary.AppendLine($"| Endpoints (method x route) | {matrix.Count} |");
        summary.AppendLine($"| Protected by ASP.NET Core authorization | {matrix.Count(r => r.Rules.Count > 0)} |");
        summary.AppendLine($"| Authenticated-only (no permission scope) | {matrix.Count(r => r.Rules.Count > 0 && r.Permissions.Count == 0)} |");
        summary.AppendLine($"| Permission-scoped | {matrix.Count(r => r.Rules.Count > 0 && r.Permissions.Count > 0)} |");
        summary.AppendLine($"| No authorization metadata | {matrix.Count(r => r.Rules.Count == 0)} |");
        summary.AppendLine($"| Explicitly anonymous (AllowAnonymous) | {matrix.Count(r => r.Rules.Count == 0 && r.AllowAnonymous)} |");
        summary.AppendLine($"| Implicitly anonymous (public by omission) | {matrix.Count(r => r.Rules.Count == 0 && !r.AllowAnonymous && allowlist.ContainsKey(r.Key) && allowlist[r.Key].Posture == AuthPosture.ImplicitAnonymous)} |");
        summary.AppendLine($"| Custom authentication (partner key / webhook HMAC) | {matrix.Count(r => r.Rules.Count == 0 && !r.AllowAnonymous && allowlist.ContainsKey(r.Key) && allowlist[r.Key].Posture == AuthPosture.CustomAuthentication)} |");
        summary.AppendLine($"| Distinct permission scopes enforced | {matrix.SelectMany(r => r.Permissions).Distinct(StringComparer.Ordinal).Count()} |");
        summary.AppendLine($"| Distinct policies enforced | {matrix.SelectMany(r => r.Policies).Distinct(StringComparer.Ordinal).Count()} |");
        summary.AppendLine($"| Catalog scopes never referenced by an endpoint | {PermissionCatalog.All.Except(matrix.SelectMany(r => r.Permissions), StringComparer.Ordinal).Count()} |");
        summary.AppendLine();

        summary.AppendLine("## Allowlisted anonymous surface");
        summary.AppendLine();
        summary.AppendLine("| Method | Route | Module | Posture | Justification |");
        summary.AppendLine("|---|---|---|---|---|");
        foreach (var entry in AuthorizationMatrixAllowlist.Entries.OrderBy(e => e.Module, StringComparer.Ordinal).ThenBy(e => e.Key, StringComparer.Ordinal))
            summary.AppendLine($"| {entry.Method} | `{entry.Route}` | {entry.Module} | {entry.Posture} | {Escape(entry.Justification)} |");
        summary.AppendLine();

        summary.AppendLine("## Coverage by module");
        summary.AppendLine();
        summary.AppendLine("| Module | Endpoints | Protected | Permission-scoped | Anonymous | Catalog scopes used |");
        summary.AppendLine("|---|---|---|---|---|---|");
        foreach (var group in matrix.GroupBy(r => r.Module).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var anonymous = group.Count(r => r.Rules.Count == 0);
            var scoped = group.Count(r => r.Rules.Count > 0 && r.Permissions.Count > 0);
            var scopes = group.SelectMany(r => r.Permissions).Distinct(StringComparer.Ordinal).Count();
            summary.AppendLine($"| {group.Key} | {group.Count()} | {group.Count() - anonymous} | {scoped} | {anonymous} | {scopes} |");
        }
        summary.AppendLine();

        summary.AppendLine("## Permission usage");
        summary.AppendLine();
        summary.AppendLine("| Permission | Endpoints |");
        summary.AppendLine("|---|---|");
        foreach (var group in matrix.SelectMany(r => r.Permissions)
                     .GroupBy(p => p, StringComparer.Ordinal)
                     .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
            summary.AppendLine($"| {group.Key} | {group.Count()} |");
        summary.AppendLine();

        var dead = PermissionCatalog.All.Except(matrix.SelectMany(r => r.Permissions), StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal).ToList();
        summary.AppendLine("## Catalog scopes not referenced by any endpoint policy");
        summary.AppendLine();
        summary.AppendLine("These are either service-layer checks or dead catalog entries; see the findings in the doc.");
        summary.AppendLine();
        foreach (var scope in dead) summary.AppendLine($"- `{scope}`");
        summary.AppendLine();

        File.WriteAllText(Path.Combine(target, "authorization-matrix-summary.md"), summary.ToString());

        static string Q(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        static string Escape(string value) => value.Replace("|", "\\|");
    }

    // ------------------------------------------------------------------ metadata matrix

    [Fact]
    public void Every_Endpoint_Is_Authorization_Protected_Or_Allowlisted()
    {
        var matrix = BuildMatrix(_factory.Services);
        var allowlist = AuthorizationMatrixAllowlist.Index();
        var problems = new List<string>();

        foreach (var row in matrix)
        {
            allowlist.TryGetValue(row.Key, out var entry);
            if (row.Rules.Count == 0 && entry is null)
                problems.Add($"{row.Key} [{row.Name ?? "unnamed"}] carries no authorization metadata and is not allowlisted → accidental anonymous access.");
            if (row.Rules.Count > 0 && entry is not null)
                problems.Add($"{row.Key} [{row.Name ?? "unnamed"}] is allowlisted but also carries {Describe(row.Rules)} → allowlist entry is stale or the policy was added without review.");
        }
        foreach (var key in allowlist.Keys.Except(matrix.Select(r => r.Key), StringComparer.Ordinal))
            problems.Add($"{key} is allowlisted but no such endpoint exists → stale allowlist entry (route renamed?).");

        Assert.True(problems.Count == 0,
            $"Authorization matrix failures ({problems.Count}):\n- " + string.Join("\n- ", problems));
    }

    [Fact]
    public void Anonymous_Endpoint_Set_Equals_Reviewed_Allowlist()
    {
        var matrix = BuildMatrix(_factory.Services);
        var actual = matrix.Where(r => r.Rules.Count == 0).Select(r => r.Key)
            .ToHashSet(StringComparer.Ordinal);
        var expected = AuthorizationMatrixAllowlist.Entries.Select(e => e.Key)
            .ToHashSet(StringComparer.Ordinal);

        var added = actual.Except(expected).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var missing = expected.Except(actual).OrderBy(k => k, StringComparer.Ordinal).ToList();

        Assert.True(added.Count == 0 && missing.Count == 0,
            "The anonymous endpoint surface changed. New anonymous endpoints must be reviewed and justified " +
            "in AuthorizationMatrixAllowlist.cs; removed ones must be deleted from it.\n" +
            (added.Count == 0 ? "" : "Unreviewed anonymous endpoints:\n- " + string.Join("\n- ", added) + "\n") +
            (missing.Count == 0 ? "" : "Stale allowlist entries:\n- " + string.Join("\n- ", missing)));
    }

    [Fact]
    public void Allowlisted_Postures_Match_Runtime_Metadata()
    {
        var matrix = BuildMatrix(_factory.Services);
        var allowlist = AuthorizationMatrixAllowlist.Index();
        var problems = new List<string>();

        foreach (var entry in AuthorizationMatrixAllowlist.Entries)
        {
            if (entry.Justification.Length < 40)
                problems.Add($"{entry.Key} justification is too short to review ('{entry.Justification}').");
            if (!matrix.Any(r => r.Key == entry.Key)) continue; // covered by the stale-entry test

            var explicitFlag = matrix.Where(r => r.Key == entry.Key).All(r => r.AllowAnonymous);
            var hasAuth = matrix.Where(r => r.Key == entry.Key).Any(r => r.Rules.Count > 0);
            switch (entry.Posture)
            {
                case AuthPosture.ExplicitAnonymous when !explicitFlag:
                    problems.Add($"{entry.Key} is declared ExplicitAnonymous but does not call AllowAnonymous() at runtime.");
                    break;
                case AuthPosture.ImplicitAnonymous when explicitFlag:
                    problems.Add($"{entry.Key} is declared ImplicitAnonymous but carries AllowAnonymous(); update the posture to ExplicitAnonymous.");
                    break;
                case AuthPosture.CustomAuthentication when explicitFlag:
                    problems.Add($"{entry.Key} is declared CustomAuthentication but carries AllowAnonymous(); the handler credential check would be bypassed by intent ambiguity — review it.");
                    break;
            }
            if (hasAuth)
                problems.Add($"{entry.Key} is allowlisted but carries authorization metadata ({Describe(matrix.First(r => r.Key == entry.Key).Rules)}).");
        }

        Assert.True(problems.Count == 0,
            $"Allowlist posture mismatches ({problems.Count}):\n- " + string.Join("\n- ", problems));
    }

    [Fact]
    public void Every_Policy_Is_A_Known_Permission_From_The_Catalog()
    {
        var matrix = BuildMatrix(_factory.Services);
        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var row in matrix)
        {
            foreach (var rule in row.Rules)
            {
                if (rule.Roles is not null)
                    problems.Add($"{row.Key} [{row.Name ?? "unnamed"}] uses role-based authorization ('{rule.Roles}'); roles are mutable data here — use a perm: policy.");
                if (rule.Schemes is not null)
                    problems.Add($"{row.Key} [{row.Name ?? "unnamed"}] pins authentication schemes ('{rule.Schemes}'); the host has one bearer scheme.");
                if (rule.Policy is null) continue; // authenticated-only policy is valid

                seen.Add(rule.Policy);
                if (!rule.Policy.StartsWith("perm:", StringComparison.Ordinal))
                {
                    problems.Add($"{row.Key} [{row.Name ?? "unnamed"}] uses unknown policy '{rule.Policy}' (only perm:<catalog-scope> policies are registered).");
                    continue;
                }
                var permission = rule.Policy["perm:".Length..];
                if (!PermissionCatalog.IsKnown(permission))
                    problems.Add($"{row.Key} [{row.Name ?? "unnamed"}] references '{permission}' which is not in PermissionCatalog.All → the policy can never succeed for a non-owner (typo or dead scope).");
            }
        }

        Assert.True(problems.Count == 0,
            $"Policy/catalog mismatches ({problems.Count}) across {seen.Count} distinct policies:\n- " + string.Join("\n- ", problems));
    }

    [Fact]
    public void No_Endpoint_Mixes_AllowAnonymous_With_A_Policy_Or_Duplicates_A_Route()
    {
        var matrix = BuildMatrix(_factory.Services);
        var problems = new List<string>();

        foreach (var row in matrix.Where(r => r.AllowAnonymous && r.Rules.Count > 0))
            problems.Add($"{row.Key} [{row.Name ?? "unnamed"}] carries BOTH AllowAnonymous and {Describe(row.Rules)}; anonymous wins at runtime.");

        foreach (var group in matrix.GroupBy(r => r.Key, StringComparer.Ordinal).Where(g => g.Count() > 1))
            problems.Add($"{group.Key} is mapped {group.Count()} times ({string.Join(", ", group.Select(r => r.Name ?? "unnamed"))}) → ambiguous match at runtime.");

        Assert.True(problems.Count == 0,
            $"Endpoint metadata conflicts ({problems.Count}):\n- " + string.Join("\n- ", problems));
    }

    [Fact]
    public void Memberless_Endpoints_Still_Require_Authentication()
    {
        var matrix = BuildMatrix(_factory.Services);
        var memberless = matrix.Where(r => r.AllowMemberless).ToList();
        Assert.NotEmpty(memberless);
        Assert.All(memberless, row =>
            Assert.True(row.Rules.Count > 0 && !row.AllowAnonymous,
                $"{row.Key} allows a memberless (authenticated, no-membership) token but has no authorization requirement."));
    }

    // ------------------------------------------------------------------ HTTP proof

    [Fact]
    public async Task Token_With_A_Different_Permission_Is_Forbidden_On_Sampled_Endpoints()
    {
        await TestDatabaseSetup.ResetAsync();
        var (orgId, ownerMembershipId, member) = await ArrangeLeastPrivilegeMemberAsync("authzsample");
        var matrix = BuildMatrix(_factory.Services);

        // 21 endpoints across 8 modules. Every row is checked against the runtime matrix first,
        // so a route rename or a policy change cannot silently turn this test into a no-op.
        var samples = new (string Module, string Method, string Route, string Permission)[]
        {
            // cases (control + writes)
            ("Cases", "GET", "/api/v1/orgs/{orgId:guid}/cases", "cases.read"),
            ("Cases", "POST", "/api/v1/orgs/{orgId:guid}/cases", "cases.create"),
            ("Cases", "POST", "/api/v1/cases/{id:guid}/cancel", "cases.cancel"),
            // quality
            ("Quality", "GET", "/api/v1/orgs/{orgId:guid}/quality/templates", "quality.read"),
            ("Quality", "POST", "/api/v1/quality/templates/{id:guid}/approve", "quality.override"),
            ("Quality", "POST", "/api/v1/orgs/{orgId:guid}/quality/holds", "quality.inspect"),
            // finance
            ("Finance", "GET", "/api/v1/orgs/{orgId:guid}/invoices", "finance.read"),
            ("Finance", "POST", "/api/v1/invoices/{id:guid}/payments", "finance.payment.record"),
            ("Finance", "POST", "/api/v1/orgs/{orgId:guid}/invoices", "finance.invoice.issue"),
            // inventory
            ("Inventory", "GET", "/api/v1/orgs/{orgId:guid}/inventory/items", "inventory.read"),
            ("Inventory", "POST", "/api/v1/orgs/{orgId:guid}/inventory/receipts", "inventory.receive"),
            ("Inventory", "POST", "/api/v1/orgs/{orgId:guid}/inventory/adjustments", "inventory.adjust"),
            // saas
            ("SaaS", "GET", "/api/v1/orgs/{orgId:guid}/saas/tenant", "saas.read"),
            ("SaaS", "POST", "/api/v1/orgs/{orgId:guid}/saas/suspend", "saas.manage"),
            ("SaaS", "GET", "/api/v1/platform/saas/tenants", "platform.admin"),
            // governance
            ("Governance", "GET", "/api/v1/orgs/{orgId:guid}/audit", "audit.read"),
            ("Governance", "GET", "/api/v1/orgs/{orgId:guid}/audit/export", "audit.export"),
            ("Governance", "GET", "/api/v1/orgs/{orgId:guid}/governance/risks", "users.read"),
            ("Governance", "GET", "/api/v1/orgs/{orgId:guid}/members", "users.read"),
            // breadth
            ("Equipment", "GET", "/api/v1/orgs/{orgId:guid}/equipment", "equipment.read"),
            ("Procurement", "GET", "/api/v1/orgs/{orgId:guid}/suppliers", "procurement.request")
        };

        Assert.True(samples.Length >= 15);
        var problems = new List<string>();
        var control = 0;
        foreach (var (module, method, route, permission) in samples)
        {
            var row = matrix.SingleOrDefault(r => r.Method == method && r.Route == route);
            if (row is null)
            {
                problems.Add($"{module}: sample {method} {route} does not exist in the runtime matrix.");
                continue;
            }
            if (!row.Permissions.Contains(permission, StringComparer.Ordinal))
            {
                problems.Add($"{module}: {method} {route} expects {permission} but the matrix says " +
                    $"[{string.Join(", ", row.Permissions)}].");
                continue;
            }
            if (permission != "cases.read" && member.Grants.Contains(permission))
            {
                problems.Add($"{module}: sample {method} {route} requires {permission}, but the probe token holds it.");
                continue;
            }

            using var request = Request(method, Concrete(route, orgId));
            using var response = await member.Client.SendAsync(request);
            if (permission == "cases.read")
            {
                // Positive control: the same token CAN read cases, so 403s below are policy
                // denials, not a broken/expired token.
                control++;
                if (response.StatusCode != HttpStatusCode.OK)
                    problems.Add($"control GET {route} expected 200 for a cases.read token, got {(int)response.StatusCode}.");
            }
            else if (response.StatusCode != HttpStatusCode.Forbidden)
            {
                problems.Add($"{module}: {method} {route} requires {permission}; a token with only cases.read got " +
                    $"{(int)response.StatusCode} instead of 403.");
            }
        }

        Assert.True(control == 1, "The cases.read positive control did not run.");

        // Authenticated-only routes delegate the decision to the service layer. Prove the
        // documented self-service guard on another member's row: cases.read is not enough.
        foreach (var (method, route) in new[]
                 {
                     ("GET", $"/api/v1/orgs/{orgId}/members/{ownerMembershipId}/role-context"),
                     ("PUT", $"/api/v1/orgs/{orgId}/members/{ownerMembershipId}/role-context"),
                     ("GET", $"/api/v1/memberships/{ownerMembershipId}/home")
                 })
        {
            using var request = Request(method, route);
            using var response = await member.Client.SendAsync(request);
            if (response.StatusCode != HttpStatusCode.Forbidden)
                problems.Add($"service-layer guard: {method} {route} on another member's row expected 403 for a " +
                    $"cases.read-only token, got {(int)response.StatusCode} {response.StatusCode}.");
        }

        Assert.True(problems.Count == 0,
            $"Cross-permission denial failures ({problems.Count}):\n- " + string.Join("\n- ", problems));
    }

    [Fact]
    public async Task No_Endpoint_Returns_Success_Without_Authentication_Outside_The_Allowlist()
    {
        await TestDatabaseSetup.ResetAsync();
        var matrix = BuildMatrix(_factory.Services);
        var allowlist = AuthorizationMatrixAllowlist.Index();
        using var anonymous = _factory.CreateClient();

        var problems = new List<string>();
        var checkedEndpoints = 0;
        foreach (var row in matrix)
        {
            allowlist.TryGetValue(row.Key, out var entry);
            if (entry is not null) continue; // public/custom surface: reviewed separately

            checkedEndpoints++;
            using var request = RequestFor(row, Concrete(row.Route, Guid.NewGuid()));
            HttpResponseMessage response;
            try
            {
                response = await anonymous.SendAsync(request);
            }
            catch (Exception ex)
            {
                problems.Add($"{row.Key} threw {ex.GetType().Name}: {ex.Message}");
                continue;
            }
            using (response)
            {
                if (response.StatusCode != HttpStatusCode.Unauthorized)
                    problems.Add($"{row.Key} [{row.Name ?? "unnamed"}] expected 401 for an anonymous caller, got " +
                        $"{(int)response.StatusCode} {response.StatusCode}.");
            }
        }

        var expectedSweep = matrix.Count(r => !allowlist.ContainsKey(r.Key));
        Assert.True(expectedSweep > 800,
            $"Expected the full API surface (800+ protected endpoints), swept {expectedSweep}.");
        Assert.Equal(expectedSweep, checkedEndpoints);
        Assert.True(problems.Count == 0,
            $"Anonymous access failures ({problems.Count} of {checkedEndpoints}):\n- " + string.Join("\n- ", problems));
    }

    [Fact]
    public async Task Custom_Authentication_Endpoints_Reject_Anonymous_Callers()
    {
        await TestDatabaseSetup.ResetAsync();
        var matrix = BuildMatrix(_factory.Services);
        var allowlist = AuthorizationMatrixAllowlist.Index();
        using var anonymous = _factory.CreateClient();
        var problems = new List<string>();
        var checkedEndpoints = 0;

        foreach (var entry in AuthorizationMatrixAllowlist.Entries
                     .Where(e => e.Posture == AuthPosture.CustomAuthentication))
        {
            var rows = matrix.Where(r => r.Key == entry.Key).ToList();
            if (rows.Count == 0)
            {
                problems.Add($"{entry.Key} is allowlisted but missing from the runtime matrix.");
                continue;
            }
            foreach (var row in rows)
            {
                checkedEndpoints++;
                using var request = RequestFor(row, Concrete(row.Route, Guid.NewGuid()));
                using var response = await anonymous.SendAsync(request);
                if ((int)response.StatusCode is >= 200 and < 300)
                    problems.Add($"{row.Key} returned {(int)response.StatusCode} without the handler credential " +
                        "→ the custom authentication path is not enforcing.");
            }
        }

        Assert.True(checkedEndpoints > 0);
        Assert.True(problems.Count == 0,
            $"Custom-authentication failures ({problems.Count}):\n- " + string.Join("\n- ", problems));
    }

    // ------------------------------------------------------------------ artifacts

    [Fact]
    public void GenerateMatrixArtifacts()
    {
        var matrix = BuildMatrix(_factory.Services);
        DumpIfRequested(matrix);
        // The generator must never pass vacuously: prove the matrix is populated even when the
        // artifact directory is not requested (e.g. a bare filtered `dotnet test` run).
        Assert.True(matrix.Count > 800, $"Endpoint matrix looks empty ({matrix.Count}).");
    }

    // ------------------------------------------------------------------ helpers

    private sealed record ProbeMember(HttpClient Client, IReadOnlySet<string> Grants);

    private async Task<(Guid OrgId, Guid OwnerMembershipId, ProbeMember Member)> ArrangeLeastPrivilegeMemberAsync(string suffix)
    {
        var owner = _factory.CreateClient();
        var ownerUser = "authzowner" + suffix;
        var ownerEmail = ownerUser + "@lab.test";
        var reg = await owner.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = ownerUser, email = ownerEmail, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var ownerId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await owner.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = ownerId.ToString(), token = _factory.MailBox.GetToken("confirm", ownerEmail) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        var memberless = await owner.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = ownerUser, password = Pw });
        Assert.Equal(HttpStatusCode.OK, memberless.StatusCode);
        owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await memberless.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await owner.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = "Authz Lab " + suffix, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();

        // The creation token is memberless. Re-login scoped to the new org so the owner can
        // exercise membership-gated routes (invites, roles) like the real UI does. The login
        // call itself is anonymous, so the old bearer must be removed first.
        owner.DefaultRequestHeaders.Authorization = null;
        var orgLogin = await owner.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = ownerUser, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, orgLogin.StatusCode);
        owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await orgLogin.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!);

        // A custom role with ONE permission: cases.read. Every other module must 403.
        Guid ownerMembershipId;
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<IMembershipStore>();
            var ownerMembership = await ms.FindActiveAsync(ownerId, orgId);
            Assert.NotNull(ownerMembership);
            ownerMembershipId = ownerMembership!.MembershipId;
            var ownerCtx = new MembershipContext(ownerMembership!.UserId, ownerMembership.MembershipId,
                ownerMembership.OrgId, ownerMembership.BranchId, await ms.IsOwnerAsync(ownerMembership.MembershipId),
                await ms.GetPermissionsAsync(ownerMembership.MembershipId), ownerMembership.TokenVersion);

            var role = await sp.GetRequiredService<RoleService>()
                .CreateAsync(ownerCtx, "Authz Probe Reader", ["cases.read"]);
            Assert.True(role.IsSuccess);

            var email = $"authzmember{suffix}@lab.test";
            var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
                new { email, roleIds = new[] { role.Value } });
            Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
            var accept = await owner.PostAsJsonAsync("/api/v1/invitations/accept",
                new { token = _factory.MailBox.GetToken("invite", email), userName = "authzmember" + suffix, password = Pw });
            Assert.Equal(HttpStatusCode.Created, accept.StatusCode);

            var user = await sp.GetRequiredService<IUserAccounts>().FindByEmailAsync(email);
            Assert.NotNull(user);
            var memberMembership = await ms.FindActiveAsync(user!.UserId, orgId);
            Assert.NotNull(memberMembership);
            var grants = await ms.GetPermissionsAsync(memberMembership!.MembershipId);
            Assert.DoesNotContain("users.read", grants);
            Assert.Contains("cases.read", grants);
        }

        var memberClient = _factory.CreateClient();
        var login = await memberClient.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "authzmember" + suffix, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return (orgId, ownerMembershipId, new ProbeMember(memberClient,
            new HashSet<string>(["cases.read"], StringComparer.Ordinal)));
    }

    private static HttpRequestMessage Request(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT" or "PATCH")
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        return request;
    }

    /// <summary>Anonymous probe shaped by the endpoint's own inferred content types. ASP.NET
    /// Core rejects a JSON body on a form endpoint with 415 during endpoint setup — before the
    /// authorization middleware can challenge — so a multipart body is required to observe
    /// the 401 that real callers would get.</summary>
    private static HttpRequestMessage RequestFor(EndpointRow row, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(row.Method), url);
        if (row.Method is not ("POST" or "PUT" or "PATCH")) return request;
        if (row.Accepts.Any(t => t.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase)))
            request.Content = new MultipartFormDataContent();
        else
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        return request;
    }

    private static string Concrete(string routeTemplate, Guid orgId) =>
        Regex.Replace(routeTemplate, "\\{([^}]+)\\}", match =>
        {
            var spec = match.Groups[1].Value;
            if (spec.Contains("orgId", StringComparison.OrdinalIgnoreCase) && spec.Contains("guid", StringComparison.Ordinal))
                return orgId.ToString();
            return spec.Contains("guid", StringComparison.Ordinal) ? Guid.NewGuid().ToString() : "authz-probe";
        });
}
