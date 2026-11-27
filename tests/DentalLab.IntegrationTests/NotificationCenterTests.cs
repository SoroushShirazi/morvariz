// Notification Center acceptance: per-recipient isolated inbox, tenant isolation,
// policy fan-out from real business operations, idempotent creation, read transitions,
// suspended-org write gate, and HTTP auth/tenant rules. Synthetic fixtures only,
// isolated Test DB (Respawn per test).

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Organization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class NotificationCenterTests : IClassFixture<TestDatabase>, IClassFixture<ApiFactory>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public NotificationCenterTests(TestDatabase database, ApiFactory factory)
    {
        _ = database;
        _factory = factory;
    }

    private static readonly byte[] PngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static async Task<MembershipContext> InviteMemberAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var roleId = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx)).Value.Single(r => r.Name == "Member").RoleId;
        Assert.True((await sp.GetRequiredService<MembershipService>().InviteAsync(ownerCtx, email, [roleId])).IsSuccess);
        Assert.True((await sp.GetRequiredService<MembershipService>()
            .AcceptAsync(mail.GetToken("invite", email), user, Pw)).IsSuccess);
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user))!.UserId;
        return await CtxAsync(root, memberUser, ownerCtx.OrgId);
    }

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix, bool accept = false)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Notif Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"NOTIF-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        if (accept)
        {
            var cases = sp.GetRequiredService<CaseService>();
            Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
            Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        }
        return created.Value.CaseId;
    }

    private static async Task<Guid> CreateTicketAsync(ServiceProvider root, MembershipContext ctx, Guid caseId, string title)
    {
        using var scope = root.CreateScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<SupportDeskService>()
            .CreateAsync(ctx, caseId, new TicketInput("Request", "Normal", title, null, null, null, null));
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        return outcome.Value.TicketId;
    }

    private static async Task<Guid> CreateTaskAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, Guid? assigneeMembershipId, string title = "Grind coping")
    {
        using var scope = root.CreateScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, caseId, new TaskInput(title, null, assigneeMembershipId, null, null, null));
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        return outcome.Value.TaskId;
    }

    [Fact]
    public async Task Inbox_Is_Per_Recipient_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "notifown", "notifown@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Notif Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var memberCtx = await InviteMemberAsync(root, mail, ownerCtx, "notifmem", "notifmem@lab.test");
        var otherId = await SignupAsync(root, mail, "notifoth", "notifoth@lab.test");
        var otherOrg = await CreateOrgAsync(root, otherId, "Other Notif Lab");
        var otherCtx = await CtxAsync(root, otherId, otherOrg);

        var caseId = await CreateCaseAsync(root, ownerCtx, "iso");
        var ticketId = await CreateTicketAsync(root, ownerCtx, caseId, "Shade question");
        using (var scope = root.CreateScope())
        {
            var desk = scope.ServiceProvider.GetRequiredService<SupportDeskService>();
            Assert.True((await desk.AssignAsync(ownerCtx, ticketId, memberCtx.MembershipId)).IsSuccess);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<NotificationService>();
            var memberInbox = await svc.ListAsync(memberCtx, null, null, null, null, 1, 50);
            Assert.True(memberInbox.IsSuccess);
            Assert.Single(memberInbox.Value.Items);
            Assert.Equal(NotificationEvents.TicketAssigned, memberInbox.Value.Items[0].EventType);
            Assert.Equal("support", memberInbox.Value.Items[0].Category);
            Assert.Equal(ticketId, memberInbox.Value.Items[0].ResourceId);

            // The inviter is told exactly once that their invitation was
            // accepted (delivery-broker in-app fan-out, idempotent by
            // DedupeKey) — and nothing else leaks into their inbox.
            var ownerInbox = await svc.ListAsync(ownerCtx, null, null, null, null, 1, 50);
            Assert.True(ownerInbox.IsSuccess);
            var joined = Assert.Single(ownerInbox.Value.Items);
            Assert.Equal(NotificationEvents.MemberJoined, joined.EventType);
            Assert.Equal("workforce", joined.Category);

            var otherInbox = await svc.ListAsync(otherCtx, null, null, null, null, 1, 50);
            Assert.True(otherInbox.IsSuccess);
            Assert.Empty(otherInbox.Value.Items);

            // Guessing another user's notification id is a blind 404, never a leak.
            var foreign = await svc.SetReadAsync(otherCtx, memberInbox.Value.Items[0].NotificationId, true);
            Assert.True(foreign.IsFailure);
            Assert.Equal("not-found", foreign.Error!.Code);
        }
    }

    [Fact]
    public async Task Ticket_Assign_Is_Idempotent_Per_Key()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "notifown2", "notifown2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Notif Lab 2");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var memberCtx = await InviteMemberAsync(root, mail, ownerCtx, "notifmem2", "notifmem2@lab.test");

        var caseId = await CreateCaseAsync(root, ownerCtx, "idem");
        var ticketId = await CreateTicketAsync(root, ownerCtx, caseId, "Fit question");
        using (var scope = root.CreateScope())
        {
            var desk = scope.ServiceProvider.GetRequiredService<SupportDeskService>();
            var svc = scope.ServiceProvider.GetRequiredService<NotificationService>();
            Assert.True((await desk.AssignAsync(ownerCtx, ticketId, memberCtx.MembershipId)).IsSuccess);
            var first = await svc.ListAsync(memberCtx, null, null, null, null, 1, 50);
            Assert.Single(first.Value.Items);
            // Retry of the same assignment resolves to the existing row: still one row.
            Assert.True((await desk.AssignAsync(ownerCtx, ticketId, memberCtx.MembershipId)).IsSuccess);
            var second = await svc.ListAsync(memberCtx, null, null, null, null, 1, 50);
            Assert.True(second.IsSuccess);
            Assert.Single(second.Value.Items);
            Assert.Equal(first.Value.Items[0].NotificationId, second.Value.Items[0].NotificationId);
        }
    }

    [Fact]
    public async Task Task_Assign_QcFail_And_Rework_Notify_Right_Recipients()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "notifown3", "notifown3@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Notif Lab 3");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var techCtx = await InviteMemberAsync(root, mail, ownerCtx, "notiftech", "notiftech@lab.test");

        var caseId = await CreateCaseAsync(root, ownerCtx, "prod", accept: true);
        var taskId = await CreateTaskAsync(root, ownerCtx, caseId, techCtx.MembershipId);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<NotificationService>();
            var prod = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var inbox = await svc.ListAsync(techCtx, null, null, null, null, 1, 50);
            Assert.True(inbox.IsSuccess);
            Assert.Single(inbox.Value.Items);
            Assert.Equal(NotificationEvents.TaskAssigned, inbox.Value.Items[0].EventType);

            // QC fail on the assigned task notifies the assignee; one inspection = one row.
            var inspection = await prod.RecordInspectionAsync(ownerCtx, caseId, taskId, "Fail", "Porosity visible");
            Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
            var afterFail = await svc.ListAsync(techCtx, null, null, null, null, 1, 50);
            Assert.Equal(2, afterFail.Value.Total);
            Assert.Contains(afterFail.Value.Items, i => i.EventType == NotificationEvents.QcFailed);

            // Rework with the same assignee yields a rework row (not a second task-assigned row).
            var rework = await prod.CreateReworkAsync(ownerCtx, caseId, inspection.Value.InspectionId,
                new TaskInput("Rework coping", null, techCtx.MembershipId, null, null, null));
            Assert.True(rework.IsSuccess, rework.Error?.ToString());
            var afterRework = await svc.ListAsync(techCtx, "quality", null, null, null, 1, 50);
            Assert.Equal(2, afterRework.Value.Total);
            Assert.DoesNotContain(afterRework.Value.Items, i => i.EventType == NotificationEvents.TaskAssigned);
        }
    }

    [Fact]
    public async Task Review_Requested_And_Resolved_Notify_Right_Parties()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "notifown4", "notifown4@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Notif Lab 4");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var techCtx = await InviteMemberAsync(root, mail, ownerCtx, "notiftech4", "notiftech4@lab.test");

        var caseId = await CreateCaseAsync(root, ownerCtx, "rev", accept: true);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var cases = sp.GetRequiredService<CaseService>();
            var member = (await sp.GetRequiredService<IMembershipStore>().FindActiveAsync(techCtx.UserId, orgId))!;
            Assert.True((await cases.AssignAsync(ownerCtx, caseId, member.MembershipId)).IsSuccess);

            using var content = new MemoryStream(PngBytes);
            var uploaded = await sp.GetRequiredService<DigitalAssetService>()
                .UploadAsync(ownerCtx, "scan.png", "image/png", PngBytes.Length, content, null);
            Assert.True(uploaded.IsSuccess);
            Assert.True((await sp.GetRequiredService<DigitalAssetService>()
                .AttachAsync(ownerCtx, caseId, uploaded.Value.AssetId)).IsSuccess);

            var reviews = sp.GetRequiredService<DesignRevisionService>();
            var svc = sp.GetRequiredService<NotificationService>();
            var created = await reviews.CreateAsync(ownerCtx, caseId, uploaded.Value.AssetId, "Please recheck margins");
            Assert.True(created.IsSuccess, created.Error?.ToString());

            // Request notifies the case assignee (tech), not the requesting owner.
            var techInbox = await svc.ListAsync(techCtx, "design", null, null, null, 1, 50);
            Assert.True(techInbox.IsSuccess);
            Assert.Single(techInbox.Value.Items);
            Assert.Equal(NotificationEvents.ReviewRequested, techInbox.Value.Items[0].EventType);

            // Resolution notifies the request creator (owner); the owner is the actor here
            // for resolve, so only rows for other recipients may exist — assert creator row.
            Assert.True((await reviews.ResolveAsync(ownerCtx, caseId, created.Value.RequestId, "Margins corrected ok")).IsSuccess);
            var ownerInbox = await svc.ListAsync(ownerCtx, "design", null, null, null, 1, 50);
            Assert.True(ownerInbox.IsSuccess);
            // Owner is both creator and actor → skipped (no self-notify). Tech got nothing new.
            Assert.Empty(ownerInbox.Value.Items);
            var techAfter = await svc.ListAsync(techCtx, "design", null, null, null, 1, 50);
            Assert.Single(techAfter.Value.Items);
        }
    }

    [Fact]
    public async Task List_Filters_Paginates_And_Validates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "notifown5", "notifown5@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Notif Lab 5");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var memberCtx = await InviteMemberAsync(root, mail, ownerCtx, "notifmem5", "notifmem5@lab.test");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<NotificationService>();
            Assert.True((await svc.CreateAsync(orgId, memberCtx.UserId, NotificationEvents.TaskAssigned,
                "production", "task", Guid.NewGuid(), Guid.NewGuid(), ownerCtx.MembershipId)).IsSuccess);
            Assert.True((await svc.CreateAsync(orgId, memberCtx.UserId, NotificationEvents.TicketAssigned,
                "support", "ticket", Guid.NewGuid(), Guid.NewGuid(), ownerCtx.MembershipId)).IsSuccess);
            Assert.True((await svc.CreateAsync(orgId, memberCtx.UserId, NotificationEvents.QcFailed,
                "quality", "inspection", Guid.NewGuid(), Guid.NewGuid(), ownerCtx.MembershipId)).IsSuccess);

            // Direct staging commits like every other store: the caller owns SaveChanges.
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

            var all = await svc.ListAsync(memberCtx, null, null, null, null, 1, 50);
            Assert.Equal(3, all.Value.Total);

            var support = await svc.ListAsync(memberCtx, "support", null, null, null, 1, 50);
            Assert.Single(support.Value.Items);

            var unread = await svc.ListAsync(memberCtx, null, true, null, null, 1, 50);
            Assert.Equal(3, unread.Value.Total);
            var first = all.Value.Items[0];
            Assert.True((await svc.SetReadAsync(memberCtx, first.NotificationId, true)).IsSuccess);
            Assert.Equal(2, (await svc.ListAsync(memberCtx, null, true, null, null, 1, 50)).Value.Total);
            var read = await svc.ListAsync(memberCtx, null, false, null, null, 1, 50);
            Assert.Single(read.Value.Items);

            var future = await svc.ListAsync(memberCtx, null, null,
                DateTimeOffset.UtcNow.AddHours(1), null, 1, 50);
            Assert.Empty(future.Value.Items);

            var badCat = await svc.ListAsync(memberCtx, "hacker", null, null, null, 1, 50);
            Assert.Equal("validation", badCat.Error!.Code);
            var badRange = await svc.ListAsync(memberCtx, null, null,
                DateTimeOffset.UtcNow.AddHours(1), DateTimeOffset.UtcNow, 1, 50);
            Assert.Equal("validation", badRange.Error!.Code);

            var unreadCount = await svc.CountUnreadAsync(memberCtx);
            Assert.Equal(2, unreadCount.Value);
            var marked = await svc.MarkAllReadAsync(memberCtx);
            Assert.Equal(2, marked.Value);
            Assert.Equal(0, (await svc.CountUnreadAsync(memberCtx)).Value);
            // Atomic ExecuteUpdate returns the affected count: a second call marks nothing.
            var markedAgain = await svc.MarkAllReadAsync(memberCtx);
            Assert.Equal(0, markedAgain.Value);

            // Owner permission stripped → forbidden (recipient binding alone is not enough).
            var pleb = ownerCtx with { IsOwner = false, Permissions = new[] { "cases.read" } };
            Assert.Equal("forbidden", (await svc.ListAsync(pleb, null, null, null, null, 1, 50)).Error!.Code);
        }
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Mark_Read_But_Allows_List()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "notifown6", "notifown6@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Notif Lab 6");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        Guid notificationId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var svc = sp.GetRequiredService<NotificationService>();
            var created = await svc.CreateAsync(orgId, ownerId, NotificationEvents.CaseAssigned,
                "case", "case", Guid.NewGuid(), Guid.NewGuid(), ownerCtx.MembershipId);
            Assert.True(created.IsSuccess);
            notificationId = created.Value.NotificationId;

            var orgs = sp.GetRequiredService<IOrganizationStore>();
            var org = await orgs.GetAsync(orgId);
            Assert.NotNull(org);
            org!.Status = OrgStatus.Suspended;
            await orgs.UpdateAsync(org);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        var suspendedCtx = await CtxAsync(root, ownerId, orgId);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<NotificationService>();
            var list = await svc.ListAsync(suspendedCtx, null, null, null, null, 1, 50);
            Assert.True(list.IsSuccess);
            Assert.Single(list.Value.Items);
            var blocked = await svc.SetReadAsync(suspendedCtx, notificationId, true);
            Assert.True(blocked.IsFailure);
            Assert.Equal("forbidden", blocked.Error!.Code);
        }
    }

    [Fact]
    public async Task Endpoints_Enforce_Auth_And_Row_Ownership()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "notifown7a", "notifown7a@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Notif Http Lab");
        var ctxA = await CtxAsync(root, userA, orgA);
        var memberCtx = await InviteMemberAsync(root, mail, ctxA, "notifmem7", "notifmem7@lab.test");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<NotificationService>();
            Assert.True((await svc.CreateAsync(orgA, memberCtx.UserId, NotificationEvents.TaskAssigned,
                "production", "task", Guid.NewGuid(), Guid.NewGuid(), ctxA.MembershipId)).IsSuccess);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using var anon = _factory.CreateClient();
        using var anonRes = await anon.GetAsync("/api/v1/notifications?page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.Unauthorized, anonRes.StatusCode);

        var authed = _factory.CreateClient();
        var login = await authed.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "notifmem7@lab.test", password = Pw, organizationId = (Guid?)null });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var ok = await authed.GetAsync("/api/v1/notifications?unreadOnly=true&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var page = await ok.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal("task-assigned", page.GetProperty("items")[0].GetProperty("eventType").GetString());

        using var count = await authed.GetAsync("/api/v1/notifications/unread-count");
        Assert.Equal(HttpStatusCode.OK, count.StatusCode);
        Assert.Equal(1, (await count.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("unread").GetInt32());

        var notificationId = page.GetProperty("items")[0].GetProperty("notificationId").GetGuid();
        using var read = await authed.PatchAsJsonAsync($"/api/v1/notifications/{notificationId}/read", new { read = true });
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        // Unknown category is a 422 validation, not a silent empty page.
        using var bad = await authed.GetAsync("/api/v1/notifications?category=hacker&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
    }
}
