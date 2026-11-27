// W1/Engineer 4: enterprise tenant-isolation assurance.
//
// Every probe below is a real HTTP request through the real ApiFactory pipeline
// (correlation, authentication, MembershipScopeMiddleware, authorization,
// endpoint, service, EF Core query filter) against real SQL rows. Arrange uses
// the same DI graph as the API (TestServices) and the same isolated database.
//
// The suite is deliberately adversarial: guessed ids, crafted list filters,
// forged org headers/query parameters, memberless tokens, cross-org members,
// and background workers with no ambient tenant.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static DentalLab.IntegrationTests.TenantIsolationFixture;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TenantIsolationAssuranceTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private readonly ApiFactory _factory;

    public TenantIsolationAssuranceTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        // Construction migrates + resets the shared isolated database (side effect).
        _ = database;
    }

    // ---------------------------------------------------------------------
    // 1. IDOR by guessed id, across every tenant-scoped area.
    // ---------------------------------------------------------------------
    [Fact]
    public async Task Guessed_Ids_From_Foreign_Tenant_Are_Blind_404s()
    {
        using var world = await BuildAsync();
        var tokenA = await LoginTokenAsync(_factory, world.A.Email, world.A.OrgId);
        using var clientA = AuthenticatedClient(_factory, tokenA);
        var a = world.AreaA;
        var b = world.AreaB;

        var probes = new List<(string Name, HttpMethod Method, string Url, object? Body, string[] Markers)>
        {
            ("case detail", HttpMethod.Get, $"/api/v1/cases/{b.CaseId}", null,
                [b.CaseMarker]),
            ("case lines", HttpMethod.Get, $"/api/v1/cases/{b.CaseId}/lines", null,
                [b.CaseMarker]),
            ("case attachments", HttpMethod.Get, $"/api/v1/cases/{b.CaseId}/attachments", null,
                [b.AssetMarker]),
            ("asset metadata", HttpMethod.Get, $"/api/v1/files/{b.AssetId}", null,
                [b.AssetMarker]),
            ("asset bytes", HttpMethod.Get, $"/api/v1/files/{b.AssetId}/content", null,
                [b.AssetMarker]),
            ("attach foreign asset", HttpMethod.Post,
                $"/api/v1/cases/{a.CaseId}/attachments",
                new { assetId = b.AssetId, role = "reference" }, [b.AssetMarker]),
            ("invoice detail", HttpMethod.Get, $"/api/v1/invoices/{b.InvoiceId}", null,
                [b.CaseMarker]),
            ("invoice pdf", HttpMethod.Get, $"/api/v1/invoices/{b.InvoiceId}/pdf", null,
                [b.CaseMarker]),
            ("invoice payment", HttpMethod.Post, $"/api/v1/invoices/{b.InvoiceId}/payments",
                new { amount = 1m, method = "Cash", reference = "hostile", idempotencyKey = (string?)null },
                [b.CaseMarker]),
            ("inventory item", HttpMethod.Get, $"/api/v1/inventory/items/{b.InventoryItemId}", null,
                [b.InventorySku]),
            ("inventory lot trace", HttpMethod.Get,
                $"/api/v1/orgs/{world.A.OrgId}/inventory/lots/usage?itemId={b.InventoryItemId}&lot={Uri.EscapeDataString(b.LotNumber)}",
                null, [b.InventorySku, b.LotNumber]),
            ("production task start", HttpMethod.Post, $"/api/v1/tasks/{b.TaskId}/start", null,
                [b.TaskMarker]),
            ("quality inspection workspace", HttpMethod.Get,
                $"/api/v1/cases/{b.CaseId}/inspections/{b.InspectionId}/workspace", null,
                [b.InspectionMarker, b.CaseMarker]),
            ("notification mark-read", HttpMethod.Patch,
                $"/api/v1/notifications/{b.NotificationId}/read", new { read = true },
                []),
            ("report runs", HttpMethod.Get,
                $"/api/v1/orgs/{world.A.OrgId}/analytics/reports/{b.ReportId}/runs", null,
                [b.ReportMarker]),
            ("report execute", HttpMethod.Post,
                $"/api/v1/orgs/{world.A.OrgId}/analytics/reports/{b.ReportId}/execute", new { },
                [b.ReportMarker]),
            ("report delete", HttpMethod.Delete,
                $"/api/v1/orgs/{world.A.OrgId}/analytics/reports/{b.ReportId}", null,
                [b.ReportMarker]),
            ("integration connector", HttpMethod.Get,
                $"/api/v1/integration/connectors/{b.ConnectorId}", null, [b.ConnectorMarker]),
            ("integration connector status", HttpMethod.Get,
                $"/api/v1/integration/connectors/{b.ConnectorId}/status", null,
                [b.ConnectorMarker]),
            ("partner credentials", HttpMethod.Get,
                $"/api/v1/orgs/{world.A.OrgId}/partners/{b.PartnerId}/credentials", null,
                [b.PartnerMarker]),
            ("membership effective permissions", HttpMethod.Get,
                $"/api/v1/memberships/{b.MembershipId}/effective-permissions", null,
                [world.B.Email]),
            ("membership suspend", HttpMethod.Patch,
                $"/api/v1/memberships/{b.MembershipId}/suspend",
                new { reason = "hostile cross-tenant attempt" }, [world.B.Email]),
            ("clinic detail", HttpMethod.Get, $"/api/v1/clinics/{b.ClinicId}", null,
                [b.ClinicMarker]),
            ("clinic statement", HttpMethod.Get,
                $"/api/v1/orgs/{world.A.OrgId}/clinics/{b.ClinicId}/statement", null,
                [b.ClinicMarker]),
            ("case under foreign clinic", HttpMethod.Post,
                $"/api/v1/orgs/{world.A.OrgId}/cases",
                new
                {
                    clinicId = b.ClinicId,
                    dentistId = (Guid?)null,
                    patientRef = "CROSS-TENANT-CREATE",
                    priority = "Normal",
                    dueDate = (string?)null,
                    notes = (string?)null,
                    lines = new[]
                    {
                        new
                        {
                            catalogItemId = Guid.NewGuid(), tooth = "11", shade = "A2",
                            material = "Zirconia", quantity = 1, notes = (string?)null
                        }
                    }
                },
                [b.ClinicMarker])
        };

        foreach (var probe in probes)
        {
            var (status, body) = await SendAsync(clientA, probe.Method, probe.Url, probe.Body);
            AssertBlindDenial(probe.Name, status, body, probe.Markers);
        }

        // The foreign tenant's data is still intact after the hostile writes.
        using var scope = world.Root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        using (scope.ServiceProvider.GetRequiredService<ITenantScope>().BeginScope(world.B.OrgId))
        {
            var bCase = await db.Cases.SingleAsync(c => c.CaseId == b.CaseId);
            Assert.Equal(b.CaseMarker, bCase.PatientRef);
            Assert.Single(await db.Invoices.Where(i => i.InvoiceId == b.InvoiceId).ToListAsync());
            Assert.Single(await db.DigitalAssets.Where(x => x.AssetId == b.AssetId).ToListAsync());
        }
    }

    // ---------------------------------------------------------------------
    // 2. Lists never include foreign rows, even under crafted filters/sorts/
    //    search/pagination.
    // ---------------------------------------------------------------------
    [Fact]
    public async Task List_Endpoints_Never_Include_Foreign_Rows()
    {
        using var world = await BuildAsync();
        var tokenA = await LoginTokenAsync(_factory, world.A.Email, world.A.OrgId);
        using var clientA = AuthenticatedClient(_factory, tokenA);
        var a = world.AreaA;
        var b = world.AreaB;
        var org = world.A.OrgId;

        var lists = new List<(string Name, string Url, string[] Markers)>
        {
            ("cases", $"/api/v1/orgs/{org}/cases?q={Uri.EscapeDataString(b.CaseMarker)}&includeClosed=true&sort=created&page=1&pageSize=200",
                [b.CaseId.ToString("D"), b.CaseMarker]),
            ("cases deep page", $"/api/v1/orgs/{org}/cases?includeClosed=true&sort=number&page=97&pageSize=200",
                [b.CaseId.ToString("D"), b.CaseMarker]),
            ("clinics", $"/api/v1/orgs/{org}/clinics?q={Uri.EscapeDataString(b.ClinicMarker)}&includeInactive=true&page=1&pageSize=200",
                [b.ClinicId.ToString("D"), b.ClinicMarker]),
            ("invoices", $"/api/v1/orgs/{org}/invoices?page=1&pageSize=200",
                [b.InvoiceId.ToString("D"), b.CaseMarker]),
            ("assets", $"/api/v1/orgs/{org}/assets?q={Uri.EscapeDataString(b.AssetMarker)}&sort=fileName&desc=true&page=1&pageSize=200",
                [b.AssetId.ToString("D"), b.AssetMarker]),
            ("inventory items", $"/api/v1/orgs/{org}/inventory/items?q={Uri.EscapeDataString(b.InventorySku)}&sort=sku&page=1&pageSize=200",
                [b.InventoryItemId.ToString("D"), b.InventorySku]),
            ("case inspection list", $"/api/v1/cases/{a.CaseId}/inspections",
                [b.InspectionId.ToString("D"), b.InspectionMarker]),
            ("quality pending review", $"/api/v1/orgs/{org}/quality/inspections/pending-review?limit=200",
                [b.CaseId.ToString("D"), b.InspectionId.ToString("D"), b.InspectionMarker]),
            ("notifications", "/api/v1/notifications?page=1&pageSize=200",
                [b.NotificationId.ToString("D")]),
            ("audit by foreign resource", $"/api/v1/orgs/{org}/audit?resourceId={b.CaseId}&page=1&pageSize=200",
                [b.CaseId.ToString("D"), b.CaseMarker]),
            ("audit by foreign actor", $"/api/v1/orgs/{org}/audit?actor={b.MembershipId}&page=1&pageSize=200",
                [b.MembershipId.ToString("D"), b.CaseMarker]),
            ("audit export by foreign resource", $"/api/v1/orgs/{org}/audit/export?resourceId={b.CaseId}",
                [b.CaseId.ToString("D"), b.CaseMarker]),
            ("saved reports", $"/api/v1/orgs/{org}/analytics/reports",
                [b.ReportId.ToString("D"), b.ReportMarker]),
            ("clinic analytics", $"/api/v1/orgs/{org}/analytics/clinics?windowDays=365",
                [b.ClinicId.ToString("D"), b.ClinicMarker]),
            ("executive analytics", $"/api/v1/orgs/{org}/analytics/executive",
                [b.ClinicMarker, b.CaseMarker]),
            ("integration connectors", $"/api/v1/orgs/{org}/integration/connectors?q={Uri.EscapeDataString(b.ConnectorMarker)}",
                [b.ConnectorId.ToString("D"), b.ConnectorMarker]),
            ("partners", $"/api/v1/orgs/{org}/partners",
                [b.PartnerId.ToString("D"), b.PartnerMarker]),
            ("members", $"/api/v1/orgs/{org}/members?q={Uri.EscapeDataString(world.B.Email)}&status=Active",
                [world.B.Email, b.MembershipId.ToString("D")])
        };

        foreach (var list in lists)
        {
            var (status, body) = await GetAsync(clientA, list.Url);
            AssertPageContainsNoForeign(list.Name, status, body, list.Markers);
        }

        // A foreign caseId/itemId filter is either an empty 200 page or a blind
        // 404; never a page containing B's rows.
        var (foreignInvoiceStatus, foreignInvoiceBody) = await GetAsync(clientA,
            $"/api/v1/orgs/{org}/invoices?caseId={b.CaseId}&page=1&pageSize=200");
        Assert.True(foreignInvoiceStatus is 200 or 404,
            $"invoices by foreign case: expected 200/404, observed {foreignInvoiceStatus}. Body: {foreignInvoiceBody}");
        AssertNoForeign(foreignInvoiceBody, b.InvoiceId.ToString("D"), b.CaseMarker);

        var (foreignBalanceStatus, foreignBalanceBody) = await GetAsync(clientA,
            $"/api/v1/orgs/{org}/inventory/balances?itemId={b.InventoryItemId}");
        Assert.True(foreignBalanceStatus is 200 or 404,
            $"balances by foreign item: expected 200/404, observed {foreignBalanceStatus}. Body: {foreignBalanceBody}");
        AssertNoForeign(foreignBalanceBody, b.LotNumber);

        var (foreignTaskStatus, foreignTaskBody) = await GetAsync(clientA,
            $"/api/v1/orgs/{org}/tasks?caseId={b.CaseId}&page=1&pageSize=200");
        Assert.True(foreignTaskStatus is 200 or 404,
            $"tasks by foreign case: expected 200/404, observed {foreignTaskStatus}. Body: {foreignTaskBody}");
        AssertNoForeign(foreignTaskBody, b.TaskId.ToString("D"), b.TaskMarker);

        // Sanity: tenant A's own lists are not empty (so "no foreign rows" is
        // not a false positive from an accidentally empty database).
        var (ownStatus, ownBody) = await GetAsync(clientA,
            $"/api/v1/orgs/{org}/cases?includeClosed=true&sort=created&page=1&pageSize=200");
        Assert.Equal(200, ownStatus);
        Assert.Contains(a.CaseMarker, ownBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(b.CaseMarker, ownBody, StringComparison.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------------
    // 3. A forged org header, route org id, query parameter, or login body
    //    cannot switch tenant context.
    // ---------------------------------------------------------------------
    [Fact]
    public async Task Forged_Org_Context_Cannot_Switch_Tenant()
    {
        using var world = await BuildAsync();
        var tokenA = await LoginTokenAsync(_factory, world.A.Email, world.A.OrgId);
        using var clientA = AuthenticatedClient(_factory, tokenA);
        var b = world.AreaB;

        // Path orgId: every org-scoped route re-checks path vs token membership.
        var foreignPaths = new[]
        {
            $"/api/v1/orgs/{world.B.OrgId}/cases",
            $"/api/v1/orgs/{world.B.OrgId}/invoices",
            $"/api/v1/orgs/{world.B.OrgId}/inventory/items",
            $"/api/v1/orgs/{world.B.OrgId}/tasks",
            $"/api/v1/orgs/{world.B.OrgId}/audit?page=1&pageSize=10",
            $"/api/v1/orgs/{world.B.OrgId}/analytics/reports",
            $"/api/v1/orgs/{world.B.OrgId}/integration/connectors",
            $"/api/v1/orgs/{world.B.OrgId}/partners",
            $"/api/v1/orgs/{world.B.OrgId}/members",
            $"/api/v1/orgs/{world.B.OrgId}/clinics",
            $"/api/v1/orgs/{world.B.OrgId}/assets",
            $"/api/v1/orgs/{world.B.OrgId}/quality/inspections/pending-review"
        };
        foreach (var path in foreignPaths)
        {
            var (status, body) = await GetAsync(clientA, path);
            AssertBlindDenial($"path {path}", status, body, b.CaseMarker, b.ClinicMarker);
        }

        // Forged headers + query parameters while acting as A. The server must
        // keep A's context (no B case, no B clinic, no B report).
        using (var request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/v1/orgs/{world.A.OrgId}/cases?includeClosed=true&pageSize=200&orgId={world.B.OrgId}&tenantId={world.B.OrgId}&organizationId={world.B.OrgId}"))
        {
            request.Headers.Add("X-Org-Id", world.B.OrgId.ToString());
            request.Headers.Add("X-Organization-Id", world.B.OrgId.ToString());
            request.Headers.Add("X-Tenant-Id", world.B.OrgId.ToString());
            request.Headers.Add("X-Org", world.B.OrgId.ToString());
            using var response = await clientA.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            AssertPageContainsNoForeign("forged case headers", (int)response.StatusCode, body,
                b.CaseId.ToString("D"), b.CaseMarker);
        }

        using (var request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/v1/notifications?pageSize=200&orgId={world.B.OrgId}&tenantId={world.B.OrgId}"))
        {
            request.Headers.Add("X-Org-Id", world.B.OrgId.ToString());
            using var response = await clientA.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            AssertPageContainsNoForeign("forged notification headers", (int)response.StatusCode, body,
                b.NotificationId.ToString("D"));
        }

        // Header cannot turn a foreign guessed id into a readable one.
        using (var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/cases/{b.CaseId}?orgId={world.B.OrgId}&tenantId={world.B.OrgId}"))
        {
            request.Headers.Add("X-Org-Id", world.A.OrgId.ToString());
            using var response = await clientA.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            AssertBlindDenial("forged header on idor", (int)response.StatusCode, body,
                b.CaseMarker);
        }

        // Login selection is server-driven: a user who is not a member of B
        // cannot mint a B-bound token by asking for it.
        using (var anon = AnonymousClient(_factory))
        using (var response = await anon.PostAsJsonAsync("/api/v1/auth/login", new
               {
                   userOrEmail = world.A.Email,
                   password = Password,
                   organizationId = world.B.OrgId
               }))
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.DoesNotContain(tokenA, body, StringComparison.Ordinal);
        }

        // A memberless token plus a forged header is still challenged.
        var memberlessSuffix = Guid.NewGuid().ToString("N")[..8];
        var memberlessEmail = $"w1m-{memberlessSuffix}@lab.test";
        _ = await SignupAsync(world.Root, world.Mail, $"w1m{memberlessSuffix}", memberlessEmail);
        var memberlessToken = await LoginTokenAsync(_factory, memberlessEmail, null);
        using var memberlessClient = AuthenticatedClient(_factory, memberlessToken);
        using (var request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/v1/orgs/{world.A.OrgId}/cases"))
        {
            request.Headers.Add("X-Org-Id", world.A.OrgId.ToString());
            using var response = await memberlessClient.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains("authentication.failed", body, StringComparison.Ordinal);
        }
    }

    // ---------------------------------------------------------------------
    // 4. A memberless token cannot reach tenant resources.
    // ---------------------------------------------------------------------
    [Fact]
    public async Task Memberless_Token_Cannot_Reach_Any_Tenant_Surface()
    {
        using var world = await BuildAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"w1-less-{suffix}@lab.test";
        _ = await SignupAsync(world.Root, world.Mail, $"w1less{suffix}", email);

        using var anon = AnonymousClient(_factory);
        using var login = await anon.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = email, password = Password, organizationId = (Guid?)null });
        var loginBody = await login.Content.ReadAsStringAsync();
        Assert.True(login.IsSuccessStatusCode, loginBody);
        var loginJson = JsonDocument.Parse(loginBody).RootElement;
        Assert.True(loginJson.GetProperty("requiresSelection").GetBoolean());
        var token = loginJson.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(token));

        using var client = AuthenticatedClient(_factory, token);
        var a = world.AreaA;
        var org = world.A.OrgId;
        var urls = new[]
        {
            $"/api/v1/orgs/{org}/cases",
            $"/api/v1/cases/{a.CaseId}",
            $"/api/v1/files/{a.AssetId}",
            $"/api/v1/invoices/{a.InvoiceId}",
            $"/api/v1/inventory/items/{a.InventoryItemId}",
            $"/api/v1/orgs/{org}/tasks",
            $"/api/v1/cases/{a.CaseId}/inspections",
            "/api/v1/notifications",
            $"/api/v1/orgs/{org}/audit",
            $"/api/v1/orgs/{org}/analytics/reports",
            $"/api/v1/orgs/{org}/analytics/executive",
            $"/api/v1/integration/connectors/{a.ConnectorId}",
            $"/api/v1/orgs/{org}/partners",
            $"/api/v1/memberships/{a.MembershipId}/effective-permissions",
            $"/api/v1/clinics/{a.ClinicId}",
            $"/api/v1/orgs/{org}/assets"
        };

        foreach (var url in urls)
        {
            var (status, body) = await GetAsync(client, url);
            Assert.True(status is 401 or 403,
                $"memberless probe {url}: expected 401/403, observed {status}. Body: {body}");
            Assert.Contains("authentication.failed", body, StringComparison.Ordinal);
        }

        var (writeStatus, writeBody) = await PostAsync(client, $"/api/v1/orgs/{org}/cases",
            new
            {
                clinicId = a.ClinicId, dentistId = (Guid?)null, patientRef = "MEMBERLESS",
                priority = "Normal", dueDate = (string?)null, notes = (string?)null,
                lines = Array.Empty<object>()
            });
        Assert.True(writeStatus is 401 or 403,
            $"memberless write: expected 401/403, observed {writeStatus}. Body: {writeBody}");
    }

    // ---------------------------------------------------------------------
    // 5. Cross-org membership: per-org tokens see exactly that org, never a mix.
    // ---------------------------------------------------------------------
    [Fact]
    public async Task Cross_Org_Member_Gets_Per_Org_Data_Never_A_Mix()
    {
        using var world = await BuildAsync();
        using (var scope = world.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var memberships = await db.Memberships.IgnoreQueryFilters()
                .Where(m => m.UserId == world.CrossUserId)
                .ToListAsync();
            Assert.Equal(2, memberships.Count);
            Assert.Contains(memberships, m => m.OrgId == world.A.OrgId && m.MembershipId == world.CrossMembershipA);
            Assert.Contains(memberships, m => m.OrgId == world.B.OrgId && m.MembershipId == world.CrossMembershipB);
        }

        var tokenA = await LoginTokenAsync(_factory, world.CrossEmail, world.A.OrgId);
        var tokenB = await LoginTokenAsync(_factory, world.CrossEmail, world.B.OrgId);
        Assert.NotEqual(tokenA, tokenB);

        using var clientA = AuthenticatedClient(_factory, tokenA);
        using var clientB = AuthenticatedClient(_factory, tokenB);
        var a = world.AreaA;
        var b = world.AreaB;

        // Each token lists only its own org.
        var (aCasesStatus, aCasesBody) = await GetAsync(clientA,
            $"/api/v1/orgs/{world.A.OrgId}/cases?includeClosed=true&pageSize=200");
        AssertPageContainsNoForeign("cross member A cases", aCasesStatus, aCasesBody,
            b.CaseId.ToString("D"), b.CaseMarker);
        Assert.Contains(a.CaseMarker, aCasesBody, StringComparison.OrdinalIgnoreCase);

        var (bCasesStatus, bCasesBody) = await GetAsync(clientB,
            $"/api/v1/orgs/{world.B.OrgId}/cases?includeClosed=true&pageSize=200");
        AssertPageContainsNoForeign("cross member B cases", bCasesStatus, bCasesBody,
            a.CaseId.ToString("D"), a.CaseMarker);
        Assert.Contains(b.CaseMarker, bCasesBody, StringComparison.OrdinalIgnoreCase);

        // Direct details are scoped to the selected org.
        var (aOwn, _) = await GetAsync(clientA, $"/api/v1/cases/{a.CaseId}");
        Assert.Equal(200, aOwn);
        var (aForeign, aForeignBody) = await GetAsync(clientA, $"/api/v1/cases/{b.CaseId}");
        AssertBlindDenial("cross member A->B case", aForeign, aForeignBody,
            b.CaseMarker);
        var (bOwn, _) = await GetAsync(clientB, $"/api/v1/cases/{b.CaseId}");
        Assert.Equal(200, bOwn);
        var (bForeign, bForeignBody) = await GetAsync(clientB, $"/api/v1/cases/{a.CaseId}");
        AssertBlindDenial("cross member B->A case", bForeign, bForeignBody,
            a.CaseMarker);

        // Path org cannot be swapped even though the same human belongs to both.
        var (pathSwap, pathBody) = await GetAsync(clientA, $"/api/v1/orgs/{world.B.OrgId}/cases");
        AssertBlindDenial("cross member path swap", pathSwap, pathBody, b.CaseMarker);

        // Notifications are recipient + org scoped, never a union of both memberships.
        var (notifAStatus, notifABody) = await GetAsync(clientA, "/api/v1/notifications?pageSize=200");
        AssertPageContainsNoForeign("cross member A notifications", notifAStatus, notifABody,
            b.NotificationId.ToString("D"));
        var (notifBStatus, notifBBody) = await GetAsync(clientB, "/api/v1/notifications?pageSize=200");
        AssertPageContainsNoForeign("cross member B notifications", notifBStatus, notifBBody,
            a.NotificationId.ToString("D"));

        // Inventory lists follow the selected org too.
        var (invAStatus, invABody) = await GetAsync(clientA,
            $"/api/v1/orgs/{world.A.OrgId}/inventory/items?pageSize=200");
        AssertPageContainsNoForeign("cross member A inventory", invAStatus, invABody,
            b.InventoryItemId.ToString("D"), b.InventorySku);
        var (invBStatus, invBBody) = await GetAsync(clientB,
            $"/api/v1/orgs/{world.B.OrgId}/inventory/items?pageSize=200");
        AssertPageContainsNoForeign("cross member B inventory", invBStatus, invBBody,
            a.InventoryItemId.ToString("D"), a.InventorySku);

        // With two active memberships and no selection, login must not guess.
        using var anon = AnonymousClient(_factory);
        using var select = await anon.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = world.CrossEmail, password = Password, organizationId = (Guid?)null });
        var selectBody = await select.Content.ReadAsStringAsync();
        Assert.True(select.IsSuccessStatusCode, selectBody);
        var selectJson = JsonDocument.Parse(selectBody).RootElement;
        Assert.True(selectJson.GetProperty("requiresSelection").GetBoolean());
        Assert.Equal(JsonValueKind.Null, selectJson.GetProperty("tokens").ValueKind);
    }

    // ---------------------------------------------------------------------
    // 6. Background workers: no ambient tenant is fail-closed; explicit
    //    system access is opt-in and auditable in code.
    // ---------------------------------------------------------------------
    [Fact]
    public async Task Background_Workers_With_No_Ambient_Tenant_Do_Not_Read_Cross_Tenant_Silently()
    {
        using var world = await BuildAsync(full: false, includeCrossOrgMember: false);
        var probe = new TenantWorkerProbe();
        using var workers = BuildWorkerProvider(probe);

        // Two business jobs, one per tenant.
        using (var scope = workers.CreateScope())
        {
            var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
            var jobA = await queue.EnqueueAsync(new JobRequest(
                "w1.tenant-probe", "{}", world.A.OrgId, $"w1-job-a-{world.Suffix}"));
            var jobB = await queue.EnqueueAsync(new JobRequest(
                "w1.tenant-probe", "{}", world.B.OrgId, $"w1-job-b-{world.Suffix}"));
            Need(jobA);
            Need(jobB);
        }

        var runner = workers.GetRequiredService<JobRunner>();
        await runner.RunDueBatchAsync(CancellationToken.None);

        Assert.Equal(2, probe.JobTenants.Count);
        Assert.Equal(new[] { world.A.OrgId, world.B.OrgId }.OrderBy(x => x),
            probe.JobTenants.OrderBy(x => x));
        for (var i = 0; i < probe.JobTenants.Count; i++)
        {
            // Finding W1-4-F1: JobRunner does not open a tenant scope around the
            // handler (the handler is responsible for that, like the production
            // document/report handlers). The assertion pins the safe half:
            // with no ambient tenant, filtered reads see ZERO rows.
            Assert.Null(probe.JobAmbientTenants[i]);
            Assert.Equal(0, probe.JobScopedCaseCounts[i]);
            // Explicit tenant access is the legitimate system path and returns
            // ONLY that job's tenant rows.
            Assert.Equal(1, probe.JobExplicitCaseCounts[i]);
            // Ignoring filters without a tenant predicate is visibly cross-tenant
            // (2 rows), proving the bypass is real and must stay allowlisted.
            Assert.Equal(2, probe.JobUnfilteredCaseCounts[i]);
        }

        // Same contract for the outbox relay.
        using (var scope = workers.CreateScope())
        {
            var outbox = scope.ServiceProvider
                .GetRequiredService<DentalLab.Application.Outbox.IOutboxWriter>();
            Need(await outbox.EnqueueAsync(TenantProbeEvent.Create(
                world.A.OrgId, $"w1-outbox-a-{world.Suffix}")));
            Need(await outbox.EnqueueAsync(TenantProbeEvent.Create(
                world.B.OrgId, $"w1-outbox-b-{world.Suffix}")));
        }

        var relay = workers.GetRequiredService<OutboxRelay>();
        // DispatchDueBatchAsync may also process pre-existing audit events; our
        // probe only records its own event type.
        for (var pass = 0; pass < 3 && probe.OutboxTenants.Count < 2; pass++)
            await relay.DispatchDueBatchAsync(CancellationToken.None);

        Assert.Equal(2, probe.OutboxTenants.Count);
        Assert.Equal(new[] { world.A.OrgId, world.B.OrgId }.OrderBy(x => x),
            probe.OutboxTenants.OrderBy(x => x));
        for (var i = 0; i < probe.OutboxTenants.Count; i++)
        {
            Assert.Null(probe.OutboxAmbientTenants[i]);
            Assert.Equal(0, probe.OutboxScopedCaseCounts[i]);
            Assert.Equal(1, probe.OutboxExplicitCaseCounts[i]);
            Assert.Equal(2, probe.OutboxUnfilteredCaseCounts[i]);
        }

        // The durable rows retain their tenant and reach a terminal state.
        using (var scope = workers.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var jobs = await db.JobQueueItems.IgnoreQueryFilters()
                .Where(j => j.JobType == "w1.tenant-probe").ToListAsync();
            Assert.Equal(2, jobs.Count);
            Assert.All(jobs, j => Assert.Equal(DentalLab.Infrastructure.Persistence.Entities.JobState.Done, j.State));
            Assert.Contains(jobs, j => j.TenantId == world.A.OrgId);
            Assert.Contains(jobs, j => j.TenantId == world.B.OrgId);

            var messages = await db.OutboxMessages.IgnoreQueryFilters()
                .Where(m => m.EventName == "w1.tenant-probe").ToListAsync();
            Assert.Equal(2, messages.Count);
            Assert.All(messages, m => Assert.NotNull(m.DispatchedAtUtc));
            Assert.Contains(messages, m => m.TenantId == world.A.OrgId);
            Assert.Contains(messages, m => m.TenantId == world.B.OrgId);
        }
    }

    // ---------------------------------------------------------------------
    // 7. Identity Center is user-scoped, not org-scoped. The suite pins the
    //    documented exception so it cannot silently widen.
    // ---------------------------------------------------------------------
    [Fact]
    public async Task Identity_Activity_Is_Actor_Scoped_But_Cross_Tenant_By_Design()
    {
        using var world = await BuildAsync();
        var tokenA = await LoginTokenAsync(_factory, world.CrossEmail, world.A.OrgId);
        using var clientA = AuthenticatedClient(_factory, tokenA);

        // Materialize audit outbox rows before reading the audit-backed endpoint.
        for (var pass = 0; pass < 3; pass++)
            await world.Root.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);

        // The user's own security history includes their own acts in every org.
        // This is the documented Identity Center exception (see docs/security/
        // tenant-isolation-model.md, W1-4-F4); rows of OTHER actors must never
        // appear.
        var (status, body) = await GetAsync(clientA, "/api/v1/me/activity?page=1&pageSize=200");
        Assert.Equal(200, status);
        var json = JsonDocument.Parse(body).RootElement;
        var items = json.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.Equal(world.CrossUserId.ToString(),
            item.GetProperty("actorId").GetString()));
        Assert.Contains(items, item => item.GetProperty("tenantId").GetGuid() == world.B.OrgId);

        // Removing the B membership does not retroactively remove the user's own
        // B audit rows from this cross-tenant endpoint. Recorded as a residual
        // risk (W1-4-F4): scope this endpoint per selected org if that history
        // must not outlive the membership.
        using (var scope = world.Root.CreateScope())
        {
            var ownerB = await ContextAsync(world.Root, world.B.UserId, world.B.OrgId);
            var removed = await scope.ServiceProvider.GetRequiredService<
                    DentalLab.Application.Identity.MembershipService>()
                .RemoveAsync(ownerB, world.CrossMembershipB, "assurance removal");
            Need(removed);
        }

        var (afterStatus, afterBody) = await GetAsync(clientA, "/api/v1/me/activity?page=1&pageSize=200");
        Assert.Equal(200, afterStatus);
        var afterItems = JsonDocument.Parse(afterBody).RootElement.GetProperty("items").EnumerateArray().ToList();
        Assert.All(afterItems, item => Assert.Equal(world.CrossUserId.ToString(),
            item.GetProperty("actorId").GetString()));
        Assert.Contains(afterItems, item => item.GetProperty("tenantId").GetGuid() == world.B.OrgId);

        // The org-scoped surfaces stay closed even while the personal history
        // endpoint retains the rows: the B case is still a blind 404 for token A.
        var (caseStatus, caseBody) = await GetAsync(clientA, $"/api/v1/cases/{world.AreaB.CaseId}");
        AssertBlindDenial("identity exception stays out of org data", caseStatus, caseBody,
            world.AreaB.CaseMarker);
    }

    // ---------------------------------------------------------------------
    // 8. EF Core global filters are fail-closed with no scope and exact with
    //    a scope; the only way around them is a deliberate IgnoreQueryFilters.
    // ---------------------------------------------------------------------
    [Fact]
    public async Task Global_Query_Filters_Are_Fail_Closed_And_Scope_Exact()
    {
        using var world = await BuildAsync();

        // Materialize the audit outbox (the API relay does this in the live host;
        // TestServices exposes the same real OutboxRelay without starting a host loop).
        for (var pass = 0; pass < 3; pass++)
            await world.Root.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);

        using var scope = world.Root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var tenantScope = scope.ServiceProvider.GetRequiredService<ITenantScope>();

        // No ambient tenant: every tenant-bound set returns zero rows.
        Assert.Equal(0, await db.Cases.CountAsync());
        Assert.Equal(0, await db.Clinics.CountAsync());
        Assert.Equal(0, await db.DigitalAssets.CountAsync());
        Assert.Equal(0, await db.Invoices.CountAsync());
        Assert.Equal(0, await db.InventoryItems.CountAsync());
        Assert.Equal(0, await db.InventoryLots.CountAsync());
        Assert.Equal(0, await db.ProductionTasks.CountAsync());
        Assert.Equal(0, await db.QualityInspections.CountAsync());
        Assert.Equal(0, await db.Notifications.CountAsync());
        Assert.Equal(0, await db.AuditEvents.CountAsync());
        Assert.Equal(0, await db.SavedReports.CountAsync());
        Assert.Equal(0, await db.ExternalSystems.CountAsync());
        Assert.Equal(0, await db.PartnerApplications.CountAsync());
        Assert.Equal(0, await db.Memberships.CountAsync());

        using (tenantScope.BeginScope(world.A.OrgId))
        {
            Assert.Equal(1, await db.Cases.CountAsync());
            Assert.Equal(1, await db.Clinics.CountAsync());
            Assert.Equal(1, await db.DigitalAssets.CountAsync());
            Assert.Equal(1, await db.Invoices.CountAsync());
            Assert.Equal(1, await db.InventoryItems.CountAsync());
            Assert.Equal(1, await db.InventoryLots.CountAsync());
            Assert.Equal(1, await db.ProductionTasks.CountAsync());
            Assert.Equal(1, await db.QualityInspections.CountAsync());
            Assert.Equal(2, await db.Memberships.CountAsync());
            Assert.True(await db.AuditEvents.CountAsync() > 0);
            Assert.Single(await db.Cases.Where(c => c.CaseId == world.AreaA.CaseId).ToListAsync());

            // A scoped read can never see B's rows, even by exact id.
            Assert.Empty(await db.Cases.Where(c => c.CaseId == world.AreaB.CaseId).ToListAsync());
            Assert.Empty(await db.Invoices.Where(i => i.InvoiceId == world.AreaB.InvoiceId).ToListAsync());
            Assert.Empty(await db.DigitalAssets.Where(x => x.AssetId == world.AreaB.AssetId).ToListAsync());
        }

        using (tenantScope.BeginScope(world.B.OrgId))
        {
            Assert.Equal(1, await db.Cases.CountAsync());
            Assert.Equal(1, await db.Clinics.CountAsync());
            Assert.Equal(1, await db.DigitalAssets.CountAsync());
            Assert.Equal(1, await db.Invoices.CountAsync());
            Assert.Equal(1, await db.InventoryItems.CountAsync());
            Assert.Equal(1, await db.InventoryLots.CountAsync());
            Assert.Equal(1, await db.ProductionTasks.CountAsync());
            Assert.Equal(1, await db.QualityInspections.CountAsync());
            Assert.Equal(2, await db.Memberships.CountAsync());
            Assert.Single(await db.Cases.Where(c => c.CaseId == world.AreaB.CaseId).ToListAsync());
            Assert.Empty(await db.Cases.Where(c => c.CaseId == world.AreaA.CaseId).ToListAsync());
        }

        // Disposing the scope restores fail-closed.
        Assert.Equal(0, await db.Cases.CountAsync());

        // The allowlisted system path is opt-in and explicit: IgnoreQueryFilters
        // sees both tenants; adding the tenant predicate returns one.
        Assert.Equal(2, await db.Cases.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await db.Cases.IgnoreQueryFilters()
            .CountAsync(c => c.OrgId == world.A.OrgId));
        Assert.Equal(1, await db.Cases.IgnoreQueryFilters()
            .CountAsync(c => c.OrgId == world.B.OrgId));
    }
}
