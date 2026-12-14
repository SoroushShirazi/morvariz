// Feature 41: customer-success intelligence integration/security evidence.
// Real API host, real SQL test database. Verifies the twelve components over
// seeded source rows: activity, order trends, interactions, satisfaction,
// complaints, quality, delays, retention, segments, data accuracy and access
// control — plus portal feedback submission and cross-org isolation.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CustomerSuccessTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public CustomerSuccessTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    private async Task<HttpClient> LoginAsync(string userOrEmail, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString());
        return client;
    }

    private async Task RegisterConfirmAsync(HttpClient client, string user, string email)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
    }

    private async Task<Guid> CreateOrgAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = name, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
    }

    private sealed record Setup(
        HttpClient Owner, HttpClient DentistA, HttpClient DentistB,
        Guid OrgId, Guid ClinicA, Guid ClinicB, Guid CaseA, Guid CaseOverdue, Guid CaseDone);

    private async Task<Guid> CreateClinicAsync(HttpClient owner, Guid orgId, string name)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name, contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private async Task<Guid> CreateCaseAsync(HttpClient owner, Guid orgId, Guid clinicId, string patientRef)
    {
        var item = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = $"CS{patientRef}", name = "CS Crown", category = "Crown", unit = "unit", basePrice = 90m, currency = "USD", description = (string?)null });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (string?)null, patientRef, priority = "Normal", dueDate = (string?)null, notes = (string?)null,
                lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
    }

    private async Task<(HttpClient Client, Guid MembershipId)> InvitePortalAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string email, string user)
    {
        await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "CS Dentist", email, phone = (string?)null, specialty = (string?)null });
        var roles = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var roleId = roles.EnumerateArray().Single(r => r.GetProperty("name").GetString() == "Dentist").GetProperty("roleId").GetGuid();
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var client = await LoginAsync(user, orgId);
        using var dbScope = _factory.Services.CreateScope();
        var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var membershipId = await db.DentistPortalScopes.IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.ClinicId == clinicId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .Select(s => s.MembershipId).FirstAsync();
        return (client, membershipId);
    }

    private async Task<Setup> SetupAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        return await CreateOwnerAsync(tag);
    }

    private async Task<Setup> CreateOwnerAsync(string tag)
    {
        await RegisterConfirmAsync(Anonymous, $"csowner{tag}", $"csowner{tag}@lab.test");
        var memberless = await LoginAsync($"csowner{tag}");
        var orgId = await CreateOrgAsync(memberless, $"CS Lab {tag}");
        var owner = await LoginAsync($"csowner{tag}", orgId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"CS Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"CS Clinic B {tag}");
        var caseA = await CreateCaseAsync(owner, orgId, clinicA, $"CSA-{tag}");
        await owner.PostAsync($"/api/v1/cases/{caseA}/submit", null);
        await owner.PostAsync($"/api/v1/cases/{caseA}/accept", null);
        var caseOverdue = await CreateCaseAsync(owner, orgId, clinicA, $"CSO-{tag}");
        await owner.PostAsync($"/api/v1/cases/{caseOverdue}/submit", null);
        await owner.PostAsync($"/api/v1/cases/{caseOverdue}/accept", null);
        var caseDone = await CreateCaseAsync(owner, orgId, clinicA, $"CSD-{tag}");
        await owner.PostAsync($"/api/v1/cases/{caseDone}/submit", null);
        await owner.PostAsync($"/api/v1/cases/{caseDone}/accept", null);
        await owner.PostAsync($"/api/v1/cases/{caseDone}/complete", null);
        var (dentistA, _) = await InvitePortalAsync(owner, orgId, clinicA, $"csa{tag}@clinic.test", $"csa{tag}");
        var (dentistB, _) = await InvitePortalAsync(owner, orgId, clinicB, $"csb{tag}@clinic.test", $"csb{tag}");

        // Backdate the overdue case's due date + a completed late case's stamps
        // directly on the test DB (deterministic delay fixtures).
        using (var dbScope = _factory.Services.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
            var overdue = await db.Cases.IgnoreQueryFilters().FirstAsync(c => c.CaseId == caseOverdue);
            overdue.DueDate = today.AddDays(-2);
            var done = await db.Cases.IgnoreQueryFilters().FirstAsync(c => c.CaseId == caseDone);
            done.DueDate = today.AddDays(-10);
            done.DecidedAtUtc = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(-1).AddHours(12), TimeSpan.Zero);
            await db.SaveChangesAsync();
        }

        return new Setup(owner, dentistA, dentistB, orgId, clinicA, clinicB, caseA, caseOverdue, caseDone);
    }

    [Fact]
    public async Task Overview_And_Clinic_Surfaces_Reflect_Seeded_Sources()
    {
        var s = await SetupAsync("o1");
        // Complaint (category Complaint) open on clinic A's accepted case.
        var ticket = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseA}/tickets",
            new { category = "Complaint", priority = "Normal", title = "Shade complaint", description = "Too dark.", shipmentId = (Guid?)null, dueDate = (string?)null });
        Assert.Equal(HttpStatusCode.Created, ticket.StatusCode);
        // Low feedback on the completed case.
        var feedback = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseDone}/feedback",
            new { score = 1, comment = "Very late.", shipmentId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, feedback.StatusCode);

        var overview = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview");
        Assert.True(overview.GetProperty("orders").GetProperty("submitted").GetInt32() >= 3);
        Assert.True(overview.GetProperty("orders").GetProperty("completed").GetInt32() >= 1);
        Assert.True(overview.GetProperty("complaints").GetProperty("open").GetInt32() >= 1);
        Assert.True(overview.GetProperty("satisfaction").GetProperty("lowScoreCount").GetInt32() >= 1);
        Assert.True(overview.GetProperty("delays").GetProperty("currentlyOverdue").GetInt32() >= 1);
        Assert.True(overview.GetProperty("delays").GetProperty("completedLate").GetInt32() >= 1);
        Assert.True(overview.GetProperty("dataQuality").GetProperty("metricVersion").GetInt32() == 2);
        Assert.NotEmpty(overview.GetProperty("trend").EnumerateArray());

        var clinics = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/analytics/customer-success/clinics?page=1&pageSize=50");
        var rows = clinics.EnumerateArray().ToList();
        Assert.Contains(rows, r => r.GetProperty("clinicId").GetGuid() == s.ClinicA
            && r.GetProperty("submittedInWindow").GetInt32() >= 3);
        var rowA = rows.Single(r => r.GetProperty("clinicId").GetGuid() == s.ClinicA);
        Assert.Contains("open-complaint", rowA.GetProperty("reasons").EnumerateArray()
            .Select(x => x.GetString()).ToList());
        var rowB = rows.Single(r => r.GetProperty("clinicId").GetGuid() == s.ClinicB);
        Assert.Equal("insufficient-data", rowB.GetProperty("segment").GetString());

        var detail = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/analytics/customer-success/clinics/{s.ClinicA}");
        Assert.Contains("open-complaint", detail.GetProperty("contributingRecords").EnumerateArray()
            .Select(x => x.GetString()).ToList());

        var segments = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/analytics/customer-success/segments");
        Assert.NotEmpty(segments.EnumerateArray());

        var quality = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/analytics/customer-success/data-quality");
        Assert.NotNull(quality.GetProperty("computedAtUtc").GetString());
        Assert.Contains("UTC", quality.GetProperty("clockNote").GetString());
    }

    [Fact]
    public async Task Portal_Feedback_Is_Own_Clinic_Only_And_Rejects_Open_Cases()
    {
        var s = await SetupAsync("f1");
        // Completed case accepts clinic feedback.
        var ok = await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseDone}/feedback",
            new { score = 4, comment = (string?)null, shipmentId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        // Open case is refused.
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/feedback",
                new { score = 4, comment = (string?)null, shipmentId = (Guid?)null })).StatusCode);
        // Other clinic's case is a blind 404.
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseDone}/feedback",
                new { score = 1, comment = (string?)null, shipmentId = (Guid?)null })).StatusCode);
        // Out-of-range score rejected.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseDone}/feedback",
                new { score = 9, comment = (string?)null, shipmentId = (Guid?)null })).StatusCode);
    }

    [Fact]
    public async Task Access_Control_Matrix_And_Cross_Org_Isolation()
    {
        var s = await SetupAsync("a1");
        var t = tag();
        // Anonymous → 401; clinic user → 403; other org owner → 403.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/clinics/{s.ClinicB}")).StatusCode);

        // Cross-org owner in the same database (no reset — resets invalidate
        // the first org's tokens).
        var otherOwner = await CreateOwnerAsync("a2");
        Assert.Equal(HttpStatusCode.Forbidden,
            (await otherOwner.Owner.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Owner.GetAsync($"/api/v1/orgs/{otherOwner.OrgId}/analytics/customer-success/overview")).StatusCode);

        // Staff without the permission → 403 even in their own org.
        using (var root = TestServices.Build())
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Identity.RoleService>();
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var ownerRow = await db.Memberships.IgnoreQueryFilters()
                .Where(m => m.OrgId == s.OrgId && m.Status == DentalLab.Domain.Identity.MembershipStatus.Active)
                .OrderBy(m => m.CreatedAtUtc).FirstAsync();
            var ownerCtx = new DentalLab.Application.Identity.MembershipContext(
                ownerRow.UserId, ownerRow.MembershipId, s.OrgId, null, true, ["roles.manage"], ownerRow.TokenVersion);
            _ = await svc.CreateAsync(ownerCtx, $"CSViewer{t}", ["customer-success.read"]);
        }
        // A member with the read permission can see the overview.
        var viewerEmail = $"csv{t}@lab.test";
        var roles = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{s.OrgId}/roles");
        var viewerRoleId = roles.EnumerateArray()
            .Single(r => r.GetProperty("name").GetString() == $"CSViewer{t}").GetProperty("roleId").GetGuid();
        var invite = await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/invitations",
            new { email = viewerEmail, roleIds = new[] { viewerRoleId } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", viewerEmail), userName = $"csv{t}", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var viewer = await LoginAsync($"csv{t}", s.OrgId);
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview")).StatusCode);
    }

    private static string tag() => Guid.NewGuid().ToString("N")[..6];

    [Fact]
    public async Task Date_Range_Validation_And_Segment_History_Idempotence()
    {
        var s = await SetupAsync("d1");
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.Owner.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview?from=2026-02-01&to=2026-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.Owner.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview?from=2020-01-01&to=2026-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.Owner.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/clinics?segment=not-a-segment")).StatusCode);

        // Two overview reads append exactly one segment row per clinic per day.
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.GetAsync($"/api/v1/orgs/{s.OrgId}/analytics/customer-success/overview")).StatusCode);
        using (var dbScope = _factory.Services.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
            var countA = await db.CustomerSegmentAssignments.IgnoreQueryFilters()
                .Where(a => a.OrgId == s.OrgId && a.ClinicId == s.ClinicA && a.EvaluationDateUtc == today)
                .CountAsync();
            Assert.Equal(1, countA);
        }
    }
}
