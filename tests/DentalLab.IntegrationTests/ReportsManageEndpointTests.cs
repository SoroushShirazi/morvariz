// H3 regression at the HTTP boundary: the four report-lifecycle mutations are
// gated by `reports.manage` on the endpoint AND in the service. `reports.view`
// keeps reads and history but must never authorize create/share/execute/delete,
// even when the UI is bypassed with a direct API call. Synthetic fixtures only;
// the shared test database is reset by the fixture.

using DentalLab.Application.Analytics;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ReportsManageEndpointTests : IClassFixture<TestDatabase>, IClassFixture<ApiFactory>
{
    private const string Pw = "Str0ngPassw0rd!";
    private const string ViewerEmail = "h3viewer@lab.test";
    private readonly ApiFactory _factory;

    public ReportsManageEndpointTests(TestDatabase database, ApiFactory factory)
    {
        _ = database;
        _factory = factory;
    }

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static T Ok<T>(Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Ok(Result r) => Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);

    private static async Task<(Guid UserId, Guid OrgId, MembershipContext Owner)> SeedOwnerAsync(
        ServiceProvider root, TestMailBox mail, string user, string email, string orgName)
    {
        Guid userId;
        using (var scope = root.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var created = await auth.RegisterAsync(user, email, Pw);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            userId = created.Value;
            await auth.RequestEmailConfirmationAsync(email,
                (id, token) => mail.SendEmailConfirmAsync(email, id, token));
            Assert.True((await auth.ConfirmEmailAsync(userId, mail.GetToken("confirm", email))).IsSuccess);
        }

        Guid orgId;
        using (var scope = root.CreateScope())
        {
            var org = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateAsync(userId, orgName, "UTC");
            orgId = Ok(org);
        }

        using var memberScope = root.CreateScope();
        var ms = memberScope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        var ctx = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        return (userId, orgId, ctx);
    }

    private async Task<HttpClient> LoginAsync(string email, Guid orgId)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = email, password = Pw, organizationId = (Guid?)orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return client;
    }

    [Fact]
    public async Task Report_Mutations_Reject_View_Only_Members_And_Accept_Reports_Manage()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var (_, orgId, ownerCtx) = await SeedOwnerAsync(root, mail, "h3owner", "h3owner@lab.test", "H3 Reports Lab");

        // A saved report owned by the organization owner exists before the viewer
        // arrives, so execute/share/delete all target a real row. It is shared to
        // the organization so the viewer's read/history access is tested against
        // the documented visibility rule (owner, shared, or users.manage) rather
        // than against a private report the API intentionally hides.
        SavedReportDetails owned;
        using (var scope = root.CreateScope())
        {
            var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
            owned = Ok(await reports.CreateAsync(
                ownerCtx, "Owner report", "executive", null, "{}", default));
            Ok(await reports.SetSharedAsync(ownerCtx, owned.ReportId, true, default));
        }

        Guid roleId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            roleId = Ok(await sp.GetRequiredService<RoleService>().CreateAsync(ownerCtx, "Report Viewer",
                ["reports.view"], default));
            Ok(await sp.GetRequiredService<MembershipService>()
                .InviteAsync(ownerCtx, ViewerEmail, [roleId], default));
            Assert.True((await sp.GetRequiredService<MembershipService>().AcceptAsync(
                mail.GetToken("invite", ViewerEmail), "h3viewer", Pw)).IsSuccess);
        }

        // reports.view only — direct API calls, no UI involved.
        var viewer = await LoginAsync(ViewerEmail, orgId);
        using (var create = await viewer.PostAsJsonAsync($"/api/v1/orgs/{orgId}/analytics/reports",
                   new { name = "Viewer report", reportType = "executive", dimension = (string?)null, filtersJson = "{}" }))
            Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        using (var share = await viewer.PostAsJsonAsync($"/api/v1/orgs/{orgId}/analytics/reports/{owned.ReportId}/share",
                   new { shared = true }))
            Assert.Equal(HttpStatusCode.Forbidden, share.StatusCode);
        using (var execute = await viewer.PostAsync(
                   $"/api/v1/orgs/{orgId}/analytics/reports/{owned.ReportId}/execute", null))
            Assert.Equal(HttpStatusCode.Forbidden, execute.StatusCode);
        using (var delete = await viewer.DeleteAsync(
                   $"/api/v1/orgs/{orgId}/analytics/reports/{owned.ReportId}"))
            Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);

        // Read and history stay available to the viewer.
        using (var list = await viewer.GetAsync($"/api/v1/orgs/{orgId}/analytics/reports"))
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using (var runs = await viewer.GetAsync($"/api/v1/orgs/{orgId}/analytics/reports/{owned.ReportId}/runs"))
            Assert.Equal(HttpStatusCode.OK, runs.StatusCode);

        // Grant the lifecycle authority; permissions are read from live
        // membership state, so the member signs in again (token version bump).
        using (var scope = root.CreateScope())
            Ok(await scope.ServiceProvider.GetRequiredService<RoleService>().SetPermissionsAsync(
                ownerCtx, roleId, ["reports.view", "reports.manage"], default));

        var manager = await LoginAsync(ViewerEmail, orgId);
        using (var create = await manager.PostAsJsonAsync($"/api/v1/orgs/{orgId}/analytics/reports",
                   new { name = "Manager report", reportType = "executive", dimension = (string?)null, filtersJson = "{}" }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            var created = await create.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            var createdId = created.GetProperty("reportId").GetGuid();

            using var share = await manager.PostAsJsonAsync(
                $"/api/v1/orgs/{orgId}/analytics/reports/{createdId}/share", new { shared = true });
            Assert.Equal(HttpStatusCode.OK, share.StatusCode);

            using var execute = await manager.PostAsync(
                $"/api/v1/orgs/{orgId}/analytics/reports/{createdId}/execute", null);
            Assert.Equal(HttpStatusCode.OK, execute.StatusCode);

            using var delete = await manager.DeleteAsync(
                $"/api/v1/orgs/{orgId}/analytics/reports/{createdId}");
            Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        }
    }
}
