// Workbench acceptance: per-user bounded aggregation over real records, tenant
// isolation, permission gating, no double counting, validation, HTTP rules.
// Synthetic fixtures only, isolated Test DB (Respawn per test).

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
using DentalLab.Application.Workbench;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class WorkbenchTests : IClassFixture<TestDatabase>, IClassFixture<ApiFactory>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public WorkbenchTests(TestDatabase database, ApiFactory factory)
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
        // Workbench tests exercise module tabs: the stock Member role gets module
        // permissions (real role setup does the same via the roles UI).
        Assert.True((await sp.GetRequiredService<RoleService>().SetPermissionsAsync(ownerCtx, roleId,
            ["users.read", "notifications.read", "tasks.read", "support.manage", "cases.read"])).IsSuccess);
        return await CtxAsync(root, memberUser, ownerCtx.OrgId);
    }

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix, bool accept = false)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"WB Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"WB-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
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

    [Fact]
    public async Task Overview_Reflects_Own_Assignments_Only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "wbown", "wbown@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "WB Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var memberCtx = await InviteMemberAsync(root, mail, ownerCtx, "wbmem", "wbmem@lab.test");

        var caseId = await CreateCaseAsync(root, ownerCtx, "ov", accept: true);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var cases = sp.GetRequiredService<CaseService>();
            var member = (await sp.GetRequiredService<IMembershipStore>().FindActiveAsync(memberCtx.UserId, orgId))!;
            Assert.True((await cases.AssignAsync(ownerCtx, caseId, member.MembershipId)).IsSuccess);
            var task = await sp.GetRequiredService<ProductionService>().CreateTaskAsync(
                ownerCtx, caseId, new TaskInput("Grind coping", null, member.MembershipId, null, null, null));
            Assert.True(task.IsSuccess, task.Error?.ToString());
            var ticket = await sp.GetRequiredService<SupportDeskService>().CreateAsync(
                ownerCtx, caseId, new TicketInput("Request", "Normal", "Shade?", null, member.MembershipId, null, null));
            Assert.True(ticket.IsSuccess, ticket.Error?.ToString());
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<WorkbenchService>();
            var mine = await svc.GetOverviewAsync(memberCtx);
            Assert.True(mine.IsSuccess);
            Assert.Equal(1, mine.Value.TasksOpen);
            Assert.Equal(0, mine.Value.TasksInProgress);
            Assert.Equal(1, mine.Value.TicketsOpen);
            Assert.Equal(1, mine.Value.CasesMine);
            Assert.Equal(0, mine.Value.ReviewsMine);
            Assert.Equal(0, mine.Value.ReworkMine);

            var owner = await svc.GetOverviewAsync(ownerCtx);
            Assert.True(owner.IsSuccess);
            Assert.Equal(0, owner.Value.TasksOpen);
            Assert.Equal(0, owner.Value.TicketsOpen);
            Assert.Equal(0, owner.Value.CasesMine);
        }
    }

    [Fact]
    public async Task Buckets_Return_Own_Paged_Items_And_Validate()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "wbown2", "wbown2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "WB Lab 2");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var memberCtx = await InviteMemberAsync(root, mail, ownerCtx, "wbmem2", "wbmem2@lab.test");

        var caseId = await CreateCaseAsync(root, ownerCtx, "bk", accept: true);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var member = (await sp.GetRequiredService<IMembershipStore>().FindActiveAsync(memberCtx.UserId, orgId))!;
            var task = await sp.GetRequiredService<ProductionService>().CreateTaskAsync(
                ownerCtx, caseId, new TaskInput("Mill bar", null, member.MembershipId, null, null, null));
            Assert.True(task.IsSuccess);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<WorkbenchService>();
            var tasks = await svc.GetItemsAsync(memberCtx, "task-open", 1, 25);
            Assert.True(tasks.IsSuccess);
            Assert.Single(tasks.Value.Items);
            Assert.Equal("task", tasks.Value.Items[0].Kind);
            Assert.Equal("Mill bar", tasks.Value.Items[0].Title);
            Assert.Equal(caseId, tasks.Value.Items[0].CaseId);
            Assert.Equal("action-required", tasks.Value.Items[0].Reason);

            var other = await svc.GetItemsAsync(ownerCtx, "task-open", 1, 25);
            Assert.True(other.IsSuccess);
            Assert.Empty(other.Value.Items);

            var bad = await svc.GetItemsAsync(memberCtx, "hacker", 1, 25);
            Assert.Equal("validation", bad.Error!.Code);

            // Zero/negative paging degrades to defaults instead of failing.
            var defaults = await svc.GetItemsAsync(memberCtx, "task-open", 0, 0);
            Assert.True(defaults.IsSuccess);
            Assert.Single(defaults.Value.Items);

            // Permission gate: member stripped of tasks.read cannot use the bucket.
            var pleb = memberCtx with { IsOwner = false, Permissions = new[] { "cases.read" } };
            Assert.Equal("forbidden", (await svc.GetItemsAsync(pleb, "task-open", 1, 25)).Error!.Code);
            Assert.Null((await svc.GetOverviewAsync(pleb)).Value.TasksOpen);
        }
    }

    [Fact]
    public async Task Reviews_And_Rework_Buckets_Work_Without_Double_Counting()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "wbown3", "wbown3@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "WB Lab 3");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var memberCtx = await InviteMemberAsync(root, mail, ownerCtx, "wbmem3", "wbmem3@lab.test");

        var caseId = await CreateCaseAsync(root, ownerCtx, "rw", accept: true);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var member = (await sp.GetRequiredService<IMembershipStore>().FindActiveAsync(memberCtx.UserId, orgId))!;
            Assert.True((await sp.GetRequiredService<CaseService>().AssignAsync(ownerCtx, caseId, member.MembershipId)).IsSuccess);

            using var content = new MemoryStream(PngBytes);
            var uploaded = await sp.GetRequiredService<DigitalAssetService>()
                .UploadAsync(ownerCtx, "scan.png", "image/png", PngBytes.Length, content, null);
            Assert.True(uploaded.IsSuccess);
            Assert.True((await sp.GetRequiredService<DigitalAssetService>()
                .AttachAsync(ownerCtx, caseId, uploaded.Value.AssetId)).IsSuccess);

            var reviews = sp.GetRequiredService<DesignRevisionService>();
            var created = await reviews.CreateAsync(ownerCtx, caseId, uploaded.Value.AssetId, "Check margins please");
            Assert.True(created.IsSuccess, created.Error?.ToString());

            var prod = sp.GetRequiredService<ProductionService>();
            var inspection = await prod.RecordInspectionAsync(ownerCtx, caseId, null, "Fail", "Porosity visible");
            Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
            var rework = await prod.CreateReworkAsync(ownerCtx, caseId, inspection.Value.InspectionId,
                new TaskInput("Rework coping", null, member.MembershipId, null, null, null));
            Assert.True(rework.IsSuccess, rework.Error?.ToString());

            var svc = sp.GetRequiredService<WorkbenchService>();
            var reviewsMine = await svc.GetItemsAsync(memberCtx, "reviews-mine", 1, 25);
            Assert.True(reviewsMine.IsSuccess);
            Assert.Single(reviewsMine.Value.Items);
            Assert.Equal("review", reviewsMine.Value.Items[0].Kind);
            Assert.Equal("review-open", reviewsMine.Value.Items[0].Reason);

            // Rework lives only in its own bucket, never alongside standard tasks.
            var reworkMine = await svc.GetItemsAsync(memberCtx, "rework-mine", 1, 25);
            Assert.Single(reworkMine.Value.Items);
            var taskOpen = await svc.GetItemsAsync(memberCtx, "task-open", 1, 25);
            Assert.Empty(taskOpen.Value.Items);

            var overview = await svc.GetOverviewAsync(memberCtx);
            Assert.Equal(1, overview.Value.ReviewsMine);
            Assert.Equal(1, overview.Value.ReworkMine);
        }
    }

    [Fact]
    public async Task Team_View_Shows_Unassigned_Queues_With_Permission_Gates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "wbown6", "wbown6@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "WB Lab 6");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        var caseId = await CreateCaseAsync(root, ownerCtx, "team", accept: true);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var task = await sp.GetRequiredService<ProductionService>().CreateTaskAsync(
                ownerCtx, caseId, new TaskInput("Unassigned grind", null, null, null, null, null));
            Assert.True(task.IsSuccess, task.Error?.ToString());
            var ticket = await sp.GetRequiredService<SupportDeskService>().CreateAsync(
                ownerCtx, caseId, new TicketInput("Request", "Normal", "Unassigned shade?", null, null, null, null));
            Assert.True(ticket.IsSuccess, ticket.Error?.ToString());
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<WorkbenchService>();
            // Owner bypasses permission checks: sees the team queues.
            var overview = await svc.GetOverviewAsync(ownerCtx);
            Assert.Equal(1, overview.Value.TasksUnassigned);
            Assert.Equal(1, overview.Value.TicketsUnassigned);
            var tasks = await svc.GetItemsAsync(ownerCtx, "task-unassigned", 1, 25);
            Assert.Single(tasks.Value.Items);
            Assert.Equal("task", tasks.Value.Items[0].Kind);
            var tickets = await svc.GetItemsAsync(ownerCtx, "ticket-unassigned", 1, 25);
            Assert.Single(tickets.Value.Items);

            // Member without assign permissions is gated out of team queues.
            var memberCtx = await InviteMemberAsync(root, mail, ownerCtx, "wbmem6", "wbmem6@lab.test");
            var pleb = memberCtx with { IsOwner = false, Permissions = new[] { "tasks.read" } };
            Assert.Equal("forbidden", (await svc.GetItemsAsync(pleb, "task-unassigned", 1, 25)).Error!.Code);
            Assert.Null((await svc.GetOverviewAsync(pleb)).Value.TasksUnassigned);
        }
    }

    [Fact]
    public async Task Tenant_Isolation_Holds_For_Workbench()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "wbown4a", "wbown4a@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "WB Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var userB = await SignupAsync(root, mail, "wbown4b", "wbown4b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "WB Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        var caseId = await CreateCaseAsync(root, ctxA, "tn", accept: true);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var member = (await sp.GetRequiredService<IMembershipStore>().FindActiveAsync(userA, orgA))!;
            var task = await sp.GetRequiredService<ProductionService>().CreateTaskAsync(
                ctxA, caseId, new TaskInput("Solo task", null, member.MembershipId, null, null, null));
            Assert.True(task.IsSuccess);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<WorkbenchService>();
            var foreign = await svc.GetOverviewAsync(ctxB);
            Assert.True(foreign.IsSuccess);
            Assert.Equal(0, foreign.Value.TasksOpen);
            Assert.Equal(0, foreign.Value.CasesMine);
            var foreignItems = await svc.GetItemsAsync(ctxB, "task-open", 1, 25);
            Assert.True(foreignItems.IsSuccess);
            Assert.Empty(foreignItems.Value.Items);
        }
    }

    [Fact]
    public async Task Endpoints_Enforce_Auth_And_Bucket_Rules()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "wbown5", "wbown5@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "WB Http Lab");
        var ctxA = await CtxAsync(root, userA, orgA);
        var memberCtx = await InviteMemberAsync(root, mail, ctxA, "wbmem5", "wbmem5@lab.test");

        var caseId = await CreateCaseAsync(root, ctxA, "http", accept: true);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var member = (await sp.GetRequiredService<IMembershipStore>().FindActiveAsync(memberCtx.UserId, orgA))!;
            var task = await sp.GetRequiredService<ProductionService>().CreateTaskAsync(
                ctxA, caseId, new TaskInput("Http task", null, member.MembershipId, null, null, null));
            Assert.True(task.IsSuccess);
        }

        using var anon = _factory.CreateClient();
        using var anonRes = await anon.GetAsync("/api/v1/workbench/overview");
        Assert.Equal(HttpStatusCode.Unauthorized, anonRes.StatusCode);

        var authed = _factory.CreateClient();
        var login = await authed.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "wbmem5@lab.test", password = Pw, organizationId = (Guid?)null });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var overview = await authed.GetAsync("/api/v1/workbench/overview");
        Assert.Equal(HttpStatusCode.OK, overview.StatusCode);
        var ov = await overview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, ov.GetProperty("tasksOpen").GetInt32());

        using var items = await authed.GetAsync("/api/v1/workbench/items?bucket=ticket-open&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, items.StatusCode);
        Assert.Equal(0, (await items.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("total").GetInt32());

        using var bad = await authed.GetAsync("/api/v1/workbench/items?bucket=hacker&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
    }
}
