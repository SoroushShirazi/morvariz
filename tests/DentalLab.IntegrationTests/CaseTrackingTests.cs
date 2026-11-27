// Feature 37: interactive case tracking integration/security evidence.
// Real API host, real SQL test database, real source rows. No mocked tracking
// projection and no fabricated milestone/ETA values.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Notifications;
using DentalLab.Domain.Scheduling;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CaseTrackingTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public CaseTrackingTests(ApiFactory factory, TestDatabase database)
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

    private async Task<Guid> CreateClinicAsync(HttpClient owner, Guid orgId, string name)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new
            {
                name, contactName = (string?)null, email = (string?)null, phone = (string?)null,
                address = (string?)null, preferences = (string?)null, contactConsent = true,
                preferredChannel = (string?)null
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private static async Task<(Guid CaseId, string CaseNumber)> CreateAcceptedCaseAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string patientRef, DateOnly? dueDate = null)
    {
        var item = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new
            {
                code = $"TRK{patientRef}", name = "Tracking Crown", category = "Crown",
                unit = "unit", basePrice = 120m, currency = "USD", description = (string?)null
            });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new
            {
                clinicId, dentistId = (string?)null, patientRef, priority = "Normal",
                dueDate = dueDate?.ToString("yyyy-MM-dd"), notes = (string?)null,
                lines = new[]
                {
                    new { catalogItemId = itemId, tooth = "21", shade = "B1", material = (string?)null, quantity = 1, notes = (string?)null }
                }
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        var detail = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}");
        return (caseId, detail.GetProperty("caseNumber").GetString()!);
    }

    private async Task<Guid> InvitePortalAsync(HttpClient owner, Guid orgId, Guid clinicId, string email, string user)
    {
        await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Tracking Dentist", email, phone = (string?)null, specialty = (string?)null });
        var roles = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var roleId = roles.EnumerateArray().Single(r => r.GetProperty("name").GetString() == "Dentist")
            .GetProperty("roleId").GetGuid();
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var dbScope = _factory.Services.CreateScope();
        var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var scope = await db.DentistPortalScopes.IgnoreQueryFilters()
            .FirstAsync(s => s.OrgId == orgId && s.ClinicId == clinicId);
        dbScope.Dispose();
        return scope.MembershipId;
    }

    private sealed record Setup(
        HttpClient Owner, HttpClient Dentist, Guid OrgId, Guid ClinicA, Guid ClinicB,
        Guid CaseA, string CaseANumber, Guid CaseB, Guid PortalMembershipId);

    private async Task<Setup> SetupAsync(string tag, DateOnly? dueDate = null)
    {
        await TestDatabaseSetup.ResetAsync();
        await RegisterConfirmAsync(Anonymous, $"trkowner{tag}", $"trkowner{tag}@lab.test");
        var memberless = await LoginAsync($"trkowner{tag}");
        var orgId = await CreateOrgAsync(memberless, $"Tracking Lab {tag}");
        var owner = await LoginAsync($"trkowner{tag}", orgId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"Tracking Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"Tracking Clinic B {tag}");
        var (caseA, caseANumber) = await CreateAcceptedCaseAsync(owner, orgId, clinicA, $"TA-{tag}", dueDate);
        var (caseB, _) = await CreateAcceptedCaseAsync(owner, orgId, clinicB, $"TB-{tag}");
        var membershipId = await InvitePortalAsync(owner, orgId, clinicA,
            $"trkdent{tag}@lab.test", $"trkdent{tag}");
        var dentist = await LoginAsync($"trkdent{tag}", orgId);
        return new Setup(owner, dentist, orgId, clinicA, clinicB, caseA, caseANumber, caseB, membershipId);
    }

    private static async Task SeedTaskAsync(Guid orgId, Guid caseId, string status,
        DateTimeOffset? started = null, DateTimeOffset? completed = null, string kind = "Standard")
    {
        using var root = TestServices.Build();
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        db.ProductionTasks.Add(new ProductionTask
        {
            TaskId = Guid.NewGuid(),
            OrgId = orgId,
            CaseId = caseId,
            Kind = Enum.Parse<ProductionTaskKind>(kind),
            Title = "Internal laboratory step title",
            Status = Enum.Parse<ProductionTaskStatus>(status),
            CreatedByMembershipId = Guid.NewGuid(),
            CreatedAtUtc = DateTimeOffset.UtcNow.AddHours(-2),
            StartedAtUtc = started,
            CompletedAtUtc = completed,
            RowVersion = []
        });
        await db.SaveChangesAsync();
    }

    private static async Task<Guid> SeedPublishedScheduleAsync(
        Guid orgId, Guid caseId, DateTimeOffset start, DateTimeOffset end)
    {
        using var root = TestServices.Build();
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var task = await db.ProductionTasks.IgnoreQueryFilters()
            .FirstAsync(t => t.OrgId == orgId && t.CaseId == caseId);
        var planId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        db.SchedulePlans.Add(new SchedulePlan
        {
            PlanId = planId,
            OrgId = orgId,
            Name = "Published tracking plan",
            Status = "Published",
            CurrentVersionId = versionId,
            CreatedByMembershipId = Guid.NewGuid(),
            CreatedAtUtc = DateTimeOffset.UtcNow.AddHours(-1),
            UpdatedAtUtc = DateTimeOffset.UtcNow,
            RowVersion = []
        });
        db.ScheduleVersions.Add(new ScheduleVersion
        {
            VersionId = versionId,
            OrgId = orgId,
            PlanId = planId,
            VersionNumber = 1,
            Status = "Published",
            AssumptionMinutes = 60,
            WindowStartMinute = 480,
            WindowEndMinute = 1020,
            Workdays = "1,2,3,4,5",
            HorizonDays = 14,
            SolverStatus = "feasible",
            AlgorithmVersion = "test",
            ScheduledCount = 1,
            PublishedAtUtc = DateTimeOffset.UtcNow.AddHours(-1),
            CreatedByMembershipId = Guid.NewGuid(),
            CreatedAtUtc = DateTimeOffset.UtcNow.AddHours(-1),
            RowVersion = []
        });
        db.ScheduleAllocations.Add(new ScheduleAllocation
        {
            AllocationId = Guid.NewGuid(),
            OrgId = orgId,
            VersionId = versionId,
            TaskId = task.TaskId,
            CaseId = caseId,
            WorkcellId = Guid.NewGuid(),
            WorkcellName = "Test workcell",
            StartUtc = start,
            EndUtc = end,
            Minutes = (int)(end - start).TotalMinutes,
            DurationSource = "plan-assumption",
            RowVersion = []
        });
        await db.SaveChangesAsync();
        return versionId;
    }

    [Fact]
    public async Task Tracking_Returns_Real_Production_State_Milestones_Timeline_And_Planned_Completion()
    {
        var s = await SetupAsync("p1");
        var started = DateTimeOffset.UtcNow.AddHours(-1);
        await SeedTaskAsync(s.OrgId, s.CaseA, "InProgress", started);
        var plannedEnd = DateTimeOffset.UtcNow.AddDays(1);
        await SeedPublishedScheduleAsync(s.OrgId, s.CaseA, DateTimeOffset.UtcNow, plannedEnd);

        var view = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/tracking");
        var summary = view.GetProperty("summary");
        Assert.Equal("InProduction", summary.GetProperty("customerStatus").GetString());
        Assert.Equal("Accepted", summary.GetProperty("sourceStatus").GetString());
        Assert.True(summary.GetProperty("completedProductionTaskCount").GetInt32() == 0);
        Assert.True(summary.GetProperty("productionTaskCount").GetInt32() == 1);

        var estimate = summary.GetProperty("estimate");
        Assert.Equal("planned", estimate.GetProperty("kind").GetString());
        Assert.True(estimate.GetProperty("plannedCompletionUtc").GetDateTimeOffset()
            .ToUnixTimeSeconds() == plannedEnd.ToUnixTimeSeconds());
        Assert.Equal(1, estimate.GetProperty("coveredTaskCount").GetInt32());

        var milestones = view.GetProperty("milestones").EnumerateArray().ToList();
        Assert.Equal("Completed", milestones.Single(m => m.GetProperty("code").GetString() == "submitted")
            .GetProperty("state").GetString());
        Assert.Equal("Current", milestones.Single(m => m.GetProperty("code").GetString() == "production")
            .GetProperty("state").GetString());
        Assert.NotEqual("Completed", milestones.Single(m => m.GetProperty("code").GetString() == "quality")
            .GetProperty("state").GetString());

        var timeline = view.GetProperty("timeline").GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(timeline, i => i.GetProperty("titleKey").GetString() == "trkEvtProductionStarted");
        Assert.DoesNotContain(timeline, i =>
            (i.GetProperty("detail").GetString() ?? string.Empty).Contains("Internal laboratory step title"));
        Assert.DoesNotContain(timeline, i => i.GetProperty("titleKey").GetString() == "task-created");

        var history = view.GetProperty("statusHistory").EnumerateArray().ToList();
        Assert.Equal("InProduction", history[^1].GetProperty("toCode").GetString());
        Assert.Equal("Available", view.GetProperty("sourceHealth").GetProperty("production").GetString());
        Assert.Equal("Available", view.GetProperty("sourceHealth").GetProperty("schedule").GetString());
    }

    [Fact]
    public async Task Tracking_Without_A_Complete_Schedule_Shows_Unavailable_Not_An_Invented_Date()
    {
        var s = await SetupAsync("p2");
        await SeedTaskAsync(s.OrgId, s.CaseA, "Open");

        var view = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/tracking");
        var summary = view.GetProperty("summary");
        Assert.Equal("Preparing", summary.GetProperty("customerStatus").GetString());
        var estimate = summary.GetProperty("estimate");
        Assert.Equal("unavailable", estimate.GetProperty("kind").GetString());
        Assert.Equal("schedule-incomplete", estimate.GetProperty("unavailableReason").GetString());
        Assert.Equal(JsonValueKind.Null, estimate.GetProperty("plannedCompletionUtc").ValueKind);
        Assert.Equal(JsonValueKind.Null, summary.GetProperty("delay").ValueKind);
    }

    [Fact]
    public async Task Tracking_Blinds_Other_Clinics_Staff_And_Anonymous_Callers()
    {
        var s = await SetupAsync("p3");
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.Dentist.GetAsync($"/api/v1/portal/cases/{s.CaseB}/tracking")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"/api/v1/portal/cases/{s.CaseA}/tracking")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Owner.GetAsync($"/api/v1/portal/cases/{s.CaseA}/tracking")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Dentist.GetAsync($"/api/v1/portal/cases/{s.CaseA}/tracking")).StatusCode);
    }

    [Fact]
    public async Task Delay_Notification_Is_Idempotent_Per_Recipient_And_Resolves_Only_After_Source_Change()
    {
        var due = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var s = await SetupAsync("p4");
        await SeedTaskAsync(s.OrgId, s.CaseA, "Open");
        using (var root = TestServices.Build())
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var kase = await db.Cases.IgnoreQueryFilters().FirstAsync(c => c.CaseId == s.CaseA);
            kase.DueDate = due;
            await db.SaveChangesAsync();
        }

        using (var root = TestServices.Build())
        using (var scope = root.CreateScope())
        {
            var tracking = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Portal.CaseTrackingService>();
            await tracking.EvaluateDelayNotificationsAsync(s.OrgId, s.CaseA);
            await tracking.EvaluateDelayNotificationsAsync(s.OrgId, s.CaseA);
        }

        using (var root = TestServices.Build())
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var delayRows = await db.Notifications.IgnoreQueryFilters()
                .Where(n => n.OrgId == s.OrgId && n.CaseId == s.CaseA && n.EventType == "tracking-delay")
                .ToListAsync();
            Assert.Single(delayRows);
            Assert.Equal(1, delayRows.Count(n => n.RecipientUserId != Guid.Empty));
        }

        var view = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/tracking");
        Assert.Equal("target-date-exceeded",
            view.GetProperty("summary").GetProperty("delay").GetProperty("category").GetString());

        using (var root = TestServices.Build())
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var kase = await db.Cases.IgnoreQueryFilters().FirstAsync(c => c.CaseId == s.CaseA);
            kase.DueDate = null;
            await db.SaveChangesAsync();
            var tracking = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Portal.CaseTrackingService>();
            await tracking.EvaluateDelayNotificationsAsync(s.OrgId, s.CaseA);
        }

        using (var root = TestServices.Build())
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var resolved = await db.Notifications.IgnoreQueryFilters()
                .CountAsync(n => n.OrgId == s.OrgId && n.CaseId == s.CaseA
                    && n.EventType == "tracking-delay-resolved");
            Assert.Equal(1, resolved);
        }
    }

    [Fact]
    public async Task Internal_Lab_File_Is_Hidden_Until_Explicitly_Shared_And_Revoked()
    {
        var s = await SetupAsync("p5");
        using var form = new MultipartFormDataContent();
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=");
        var bytes = new ByteArrayContent(png);
        bytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(bytes, "file", "internal-scan.png");
        var upload = await s.Owner.PostAsync($"/api/v1/orgs/{s.OrgId}/files?caseId={s.CaseA}", form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var assetId = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("assetId").GetGuid();

        var hidden = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/files");
        Assert.Empty(hidden.EnumerateArray());

        var share = await s.Owner.PutAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/cases/{s.CaseA}/assets/{assetId}/portal-visibility",
            new { visible = true });
        Assert.Equal(HttpStatusCode.OK, share.StatusCode);
        var visible = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/files");
        Assert.Single(visible.EnumerateArray());
        Assert.Equal(HttpStatusCode.OK,
            (await s.Dentist.GetAsync($"/api/v1/portal/cases/{s.CaseA}/files/{assetId}/content")).StatusCode);

        var revoke = await s.Owner.PutAsJsonAsync(
            $"/api/v1/orgs/{s.OrgId}/cases/{s.CaseA}/assets/{assetId}/portal-visibility",
            new { visible = false });
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        var hiddenAgain = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/files");
        Assert.Empty(hiddenAgain.EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.Dentist.GetAsync($"/api/v1/portal/cases/{s.CaseA}/files/{assetId}/content")).StatusCode);
    }

    [Fact]
    public async Task Realtime_Stream_Delivers_Committed_Change_And_Reauthorizes_Before_Delivery()
    {
        var s = await SetupAsync("p6");
        using var streamClient = _factory.CreateClient();
        streamClient.DefaultRequestHeaders.Authorization = s.Dentist.DefaultRequestHeaders.Authorization;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var response = await streamClient.GetAsync(
            $"/api/v1/portal/cases/{s.CaseA}/tracking/stream",
            HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/event-stream",
            response.Content.Headers.ContentType?.MediaType ?? string.Empty);
        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(stream);

        // A committed laboratory message publishes a signal; the stream must
        // forward it only after revalidating the current portal scope.
        var note = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseA}/notes",
            new { body = "Tracking live note", kind = "Message" });
        Assert.Equal(HttpStatusCode.Created, note.StatusCode);

        var trackingEvent = await ReadUntilAsync(reader, "event: tracking", cts.Token);
        Assert.True(trackingEvent, "The authorized stream did not receive a tracking event.");

        // Revoke the clinic scope while the stream is open, then publish another
        // committed change. Delivery must stop with access-revoked.
        using (var root = TestServices.Build())
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var portalScope = await db.DentistPortalScopes.IgnoreQueryFilters()
                .FirstAsync(x => x.MembershipId == s.PortalMembershipId);
            db.DentistPortalScopes.Remove(portalScope);
            await db.SaveChangesAsync();
        }
        var secondNote = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseA}/notes",
            new { body = "Tracking revocation probe", kind = "Message" });
        Assert.Equal(HttpStatusCode.Created, secondNote.StatusCode);
        var revoked = await ReadUntilAsync(reader, "event: access-revoked", cts.Token);
        Assert.True(revoked, "The stream did not stop after portal access was revoked.");
    }

    [Fact]
    public async Task Internal_Preview_Shows_Source_Visibility_And_Portal_Timeline_Excludes_Internal_Notes()
    {
        var s = await SetupAsync("p7");
        var message = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseA}/notes",
            new { body = "Clinic-visible update", kind = "Message" });
        Assert.Equal(HttpStatusCode.Created, message.StatusCode);
        var decision = await s.Owner.PostAsJsonAsync($"/api/v1/cases/{s.CaseA}/notes",
            new { body = "Internal decision only", kind = "Decision" });
        Assert.Equal(HttpStatusCode.Created, decision.StatusCode);

        var internalView = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/cases/{s.CaseA}/tracking?pageSize=10");
        Assert.Equal("Accepted", internalView.GetProperty("sourceStatus").GetString());
        Assert.Equal("Preparing", internalView.GetProperty("customerStatus").GetString());
        var diagnostics = internalView.GetProperty("diagnostics").EnumerateArray().ToList();
        Assert.Contains(diagnostics, d => d.GetProperty("eventType").GetString() == "Message"
            && d.GetProperty("customerVisible").GetBoolean());
        Assert.Contains(diagnostics, d => d.GetProperty("eventType").GetString() == "Decision"
            && !d.GetProperty("customerVisible").GetBoolean());

        var portalView = await s.Dentist.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseA}/tracking?pageSize=10");
        var comments = portalView.GetProperty("timeline").GetProperty("items").EnumerateArray()
            .Where(i => i.GetProperty("titleKey").GetString() == "trkEvtComment").ToList();
        Assert.Single(comments);
    }

    [Fact]
    public async Task Clinic_Cannot_Mutate_Production_Or_Case_State_Through_Tracking()
    {
        var s = await SetupAsync("p8");
        await SeedTaskAsync(s.OrgId, s.CaseA, "InProgress", DateTimeOffset.UtcNow.AddHours(-1));
        var tasks = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{s.OrgId}/tasks?caseId={s.CaseA}");
        var taskId = tasks.GetProperty("items").EnumerateArray().First()
            .GetProperty("taskId").GetGuid();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Dentist.PostAsJsonAsync($"/api/v1/tasks/{taskId}/complete",
                new { reason = "customer cannot complete" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Dentist.PostAsync($"/api/v1/cases/{s.CaseA}/complete", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Dentist.PostAsJsonAsync($"/api/v1/cases/{s.CaseA}/cancel",
                new { reason = "customer cannot cancel" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.Dentist.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/tracking/status",
                new { status = "Completed" })).StatusCode);
    }

    private static async Task<bool> ReadUntilAsync(StreamReader reader, string marker,
        CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line is null) return false;
            if (line == marker) return true;
        }
        return false;
    }
}
