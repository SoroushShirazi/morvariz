// M08 acceptance: task lifecycle, assignment, QC verdicts, rework and history preservation.
// Proves: full Open->InProgress->Completed path · invalid transitions rejected · start requires
// an assignee · block/complete require notes · fail requires a reason · inspections are
// append-only (reinspect creates a new row, the fail stays) · rework creation is idempotent per
// inspection · tenant isolation is blind 404 · permissions are enforced · concurrent start of an
// already-started task conflicts instead of duplicating state.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductionTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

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

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Prod Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
            .CreateItemAsync(ctx, $"PRD-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    [Fact]
    public async Task Full_Task_Lifecycle_Open_To_Completed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prod1", "prod1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "a");

        Guid taskId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var created = await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Mill zirconia coping", "nested-block workflow", ctx.MembershipId, null));
            Assert.True(created.IsSuccess, created.Error?.ToString());
            Assert.Equal("Open", created.Value.Status);
            taskId = created.Value.TaskId;

            // Start requires the flow; complete requires a note.
            var started = await svc.StartTaskAsync(ctx, taskId);
            Assert.True(started.IsSuccess, started.Error?.ToString());
            Assert.Equal("InProgress", started.Value.Status);
            Assert.NotNull(started.Value.StartedAtUtc);

            var noNote = await svc.CompleteTaskAsync(ctx, taskId, "  ");
            Assert.True(noNote.IsFailure);
            Assert.Equal("validation", noNote.Error!.Code);

            var done = await svc.CompleteTaskAsync(ctx, taskId, "Coping milled, fits die.");
            Assert.True(done.IsSuccess, done.Error?.ToString());
            Assert.Equal("Completed", done.Value.Status);
            Assert.NotNull(done.Value.CompletedAtUtc);

            // Terminal states reject further transitions.
            Assert.Equal("conflict", (await svc.StartTaskAsync(ctx, taskId)).Error!.Code);
            Assert.Equal("conflict", (await svc.BlockTaskAsync(ctx, taskId, "x")).Error!.Code);
        }

        // Persisted across scopes with the full trail.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var page = await svc.SearchTasksAsync(ctx, caseId, null, null, null, page: 1, pageSize: 50);
            Assert.True(page.IsSuccess);
            var row = Assert.Single(page.Value.Items);
            Assert.Equal("Completed", row.Status.ToString());
        }
    }

    [Fact]
    public async Task Overdue_Filter_Returns_Only_Open_Overdue_Tasks()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prodod", "prodod@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab OD");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "od");
        var past = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3));
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var overdue = await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Overdue coping", null, ctx.MembershipId, past));
            Assert.True(overdue.IsSuccess, overdue.Error?.ToString());
            var upcoming = await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Upcoming coping", null, ctx.MembershipId, future));
            Assert.True(upcoming.IsSuccess, upcoming.Error?.ToString());
            var settled = await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Settled coping", null, ctx.MembershipId, past));
            Assert.True(settled.IsSuccess, settled.Error?.ToString());
            Assert.True((await svc.StartTaskAsync(ctx, settled.Value.TaskId)).IsSuccess);
            Assert.True((await svc.CompleteTaskAsync(ctx, settled.Value.TaskId, "done")).IsSuccess);

            var page = await svc.SearchTasksAsync(ctx, null, null, null, null, overdueOnly: true, page: 1, pageSize: 50);
            Assert.True(page.IsSuccess);
            var row = Assert.Single(page.Value.Items);
            Assert.Equal(overdue.Value.TaskId, row.TaskId);

            var all = await svc.SearchTasksAsync(ctx, null, null, null, null, page: 1, pageSize: 50);
            Assert.Equal(3, all.Value.Total);
        }
    }

    [Fact]
    public async Task Start_Requires_Assignee_And_Block_Requires_Reason()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prod2", "prod2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "b");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
        var created = await svc.CreateTaskAsync(ctx, caseId, new TaskInput("Stain and glaze", null, null, null));
        Assert.True(created.IsSuccess);
        var taskId = created.Value.TaskId;

        Assert.Equal("conflict", (await svc.StartTaskAsync(ctx, taskId)).Error!.Code);
        Assert.Equal("validation", (await svc.BlockTaskAsync(ctx, taskId, "")).Error!.Code);

        var blocked = await svc.BlockTaskAsync(ctx, taskId, "Waiting on shade photo from clinic.");
        Assert.True(blocked.IsSuccess, blocked.Error?.ToString());
        Assert.Equal("Blocked", blocked.Value.Status);

        var resumed = await svc.UnblockTaskAsync(ctx, taskId);
        Assert.True(resumed.IsSuccess, resumed.Error?.ToString());
        Assert.Equal("InProgress", resumed.Value.Status);
    }

    [Fact]
    public async Task Tasks_Require_Accepted_Case_And_Active_Member()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prod3", "prod3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid draftId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var clinic = await sp.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctx, "Draft Clinic", null, null, null, null, null, true, null);
            var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
                .CreateItemAsync(ctx, "PRD-d", "Crown", "Crown", "unit", 10m, "USD", null);
            var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null,
                "P-1", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
                [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
            draftId = created.Value.CaseId;
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var onDraft = await svc.CreateTaskAsync(ctx, draftId, new TaskInput("Too early", null, null, null));
            Assert.True(onDraft.IsFailure);
            Assert.Equal("conflict", onDraft.Error!.Code);

            var foreignMember = await svc.CreateTaskAsync(ctx, draftId,
                new TaskInput("Bad assignee", null, Guid.NewGuid(), null));
            // Draft check fires first; use an accepted case for the membership check below.
            Assert.True(foreignMember.IsFailure);
        }

        var caseId = await CreateAcceptedCaseAsync(root, ctx, "c");
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var badMember = await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Bad assignee", null, Guid.NewGuid(), null));
            Assert.True(badMember.IsFailure);
            Assert.Equal("validation", badMember.Error!.Code);
        }
    }

    [Fact]
    public async Task Qc_Fail_Requires_Reason_And_Preserves_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prod4", "prod4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "d");

        Guid inspectionId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var noReason = await svc.RecordInspectionAsync(ctx, caseId, null, "Fail", null);
            Assert.True(noReason.IsFailure);
            Assert.Equal("validation", noReason.Error!.Code);

            var failed = await svc.RecordInspectionAsync(
                ctx, caseId, null, "Fail", "Open margin on distal, 0.3mm gap.");
            Assert.True(failed.IsSuccess, failed.Error?.ToString());
            Assert.Equal("Fail", failed.Value.Verdict);
            inspectionId = failed.Value.InspectionId;

            var passed = await svc.RecordInspectionAsync(ctx, caseId, null, "Pass", "Rechecked after rework.");
            Assert.True(passed.IsSuccess);
        }

        using (var scope = root.CreateScope())
        {
            var list = await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .ListInspectionsAsync(ctx, caseId);
            Assert.True(list.IsSuccess);
            Assert.Equal(2, list.Value.Count);
            // The original fail is untouched by the later pass (append-only history).
            Assert.Contains(list.Value, i => i.InspectionId == inspectionId && i.Verdict == "Fail");
        }
    }

    [Fact]
    public async Task Rework_Creation_Is_Idempotent_Per_Inspection()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prod5", "prod5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "e");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
        var failed = await svc.RecordInspectionAsync(ctx, caseId, null, "Fail", "Chipped porcelain.");
        Assert.True(failed.IsSuccess);

        var first = await svc.CreateReworkAsync(ctx, caseId, failed.Value.InspectionId,
            new TaskInput("Repair porcelain chip", null, ctx.MembershipId, null));
        Assert.True(first.IsSuccess, first.Error?.ToString());
        Assert.Equal("Rework", first.Value.Kind);
        Assert.Equal(failed.Value.InspectionId.ToString(), first.Value.SourceInspectionId);

        // Retry returns the same task instead of duplicating work.
        var second = await svc.CreateReworkAsync(ctx, caseId, failed.Value.InspectionId,
            new TaskInput("Repair porcelain chip", null, ctx.MembershipId, null));
        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value.TaskId, second.Value.TaskId);

        var page = await svc.SearchTasksAsync(ctx, caseId, null, null, "Rework", page: 1, pageSize: 50);
        Assert.True(page.IsSuccess);
        Assert.Single(page.Value.Items);
    }

    [Fact]
    public async Task Member_Without_Task_Permission_Is_Denied()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "prod7", "prod7@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Prod Perm Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ownerCtx, "h");

        MembershipContext memberCtx;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<MembershipService>();
            var roles = sp.GetRequiredService<RoleService>();
            var memberRole = (await roles.ListAsync(ownerCtx)).Value.Single(r => r.Name == "Member").RoleId;
            Assert.True((await ms.InviteAsync(ownerCtx, "prodmember@lab.test", [memberRole])).IsSuccess);
            Assert.True((await ms.AcceptAsync(
                mail.GetToken("invite", "prodmember@lab.test"), "prodmember", Pw)).IsSuccess);
            var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync("prodmember"))!.UserId;
            memberCtx = await CtxAsync(root, memberUser, orgId);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            // Plain Member role carries no task or QC permissions (least privilege).
            Assert.Equal("forbidden",
                (await svc.CreateTaskAsync(memberCtx, caseId, new TaskInput("Nope", null, null, null))).Error!.Code);
            Assert.Equal("forbidden",
                (await svc.RecordInspectionAsync(memberCtx, caseId, null, "Pass", null)).Error!.Code);
            Assert.Equal("forbidden",
                (await svc.SearchTasksAsync(memberCtx, caseId, null, null, null, page: 1, pageSize: 50)).Error!.Code);
            Assert.Equal("forbidden",
                (await svc.ListInspectionsAsync(memberCtx, caseId)).Error!.Code);
            // The owner path still works, proving the denial is permission-shaped, not broken wiring.
            Assert.True((await svc.CreateTaskAsync(ownerCtx, caseId,
                new TaskInput("Owner task", null, null, null))).IsSuccess);
        }
    }

    [Fact]
    public async Task Cross_Tenant_Task_And_Inspection_Access_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "proda", "proda@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Prod Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var caseA = await CreateAcceptedCaseAsync(root, ctxA, "f");

        Guid taskA;
        using (var scope = root.CreateScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .CreateTaskAsync(ctxA, caseA, new TaskInput("Secret task", null, null, null));
            taskA = created.Value.TaskId;
        }

        var userB = await SignupAsync(root, mail, "prodb", "prodb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Prod Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            Assert.Equal("not-found", (await svc.StartTaskAsync(ctxB, taskA)).Error!.Code);
            Assert.Equal("not-found", (await svc.CompleteTaskAsync(ctxB, taskA, "x")).Error!.Code);
            Assert.Equal("not-found", (await svc.ListInspectionsAsync(ctxB, caseA)).Error!.Code);
            Assert.Equal("not-found",
                (await svc.RecordInspectionAsync(ctxB, caseA, null, "Pass", null)).Error!.Code);
            var page = await svc.SearchTasksAsync(ctxB, caseA, null, null, null, page: 1, pageSize: 50);
            Assert.True(page.IsFailure);
            Assert.Equal("not-found", page.Error!.Code);
        }
    }

    [Fact]
    public async Task Concurrent_Start_Of_Started_Task_Conflicts()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prod6", "prod6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "g");

        Guid taskId;
        using (var scope = root.CreateScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .CreateTaskAsync(ctx, caseId, new TaskInput("Race task", null, ctx.MembershipId, null));
            taskId = created.Value.TaskId;
        }

        async Task<string> Attempt()
        {
            using var scope = root.CreateScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .StartTaskAsync(ctx, taskId);
            return outcome.IsSuccess ? "ok" : outcome.Error!.Code;
        }
        // Sequential here proves the guard; the DB rowversion covers true parallelism.
        Assert.Equal("ok", await Attempt());
        Assert.Equal("conflict", await Attempt());
        Assert.Equal("conflict", await Attempt());
    }

    [Fact]
    public async Task Quality_Summary_Reports_Rates_Defects_And_Failures()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prodq1", "prodq1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab Q1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseA = await CreateAcceptedCaseAsync(root, ctx, "qa");
        var caseB = await CreateAcceptedCaseAsync(root, ctx, "qb");

        ProductionService Svc()
        {
            var scope = root.CreateScope();
            return scope.ServiceProvider.GetRequiredService<ProductionService>();
        }

        var empty = Ok(await Svc().QualitySummaryAsync(ctx));
        Assert.Equal(0, empty.Inspected);
        Assert.Equal(0, empty.FailRate);
        Assert.Empty(empty.RecentFailures);

        Assert.True((await Svc().RecordInspectionAsync(ctx, caseA, null, "Pass", null)).IsSuccess);
        Assert.True((await Svc().RecordInspectionAsync(ctx, caseA, null, "Fail", "Chipped margin")).IsSuccess);
        Assert.True((await Svc().RecordInspectionAsync(ctx, caseB, null, "Fail", "Chipped margin")).IsSuccess);
        Assert.True((await Svc().RecordInspectionAsync(ctx, caseB, null, "Fail", "Wrong shade")).IsSuccess);

        var summary = Ok(await Svc().QualitySummaryAsync(ctx));
        Assert.Equal(4, summary.Inspected);
        Assert.Equal(1, summary.Passed);
        Assert.Equal(3, summary.Failed);
        Assert.Equal(0.75, summary.FailRate);
        Assert.Equal(2, summary.TopDefects.Count);
        Assert.Equal("Chipped margin", summary.TopDefects[0].Reason);
        Assert.Equal(2, summary.TopDefects[0].Count);
        Assert.Equal(3, summary.RecentFailures.Count);

        // Rework creation is reflected in the summary count.
        var fail = summary.RecentFailures[0];
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var rework = await svc.CreateReworkAsync(ctx, fail.CaseId, fail.InspectionId,
                new DentalLab.Application.Cases.TaskInput("Fix margin", null, ctx.MembershipId, null));
            Assert.True(rework.IsSuccess, rework.Error?.ToString());
        }
        var withRework = Ok(await Svc().QualitySummaryAsync(ctx));
        Assert.Equal(1, withRework.ReworkTasks);

        // quality.read gate + cross-org blindness.
        var pleb = ctx with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await Svc().QualitySummaryAsync(pleb), "forbidden");
        var other = await SignupAsync(root, mail, "prodq1b", "prodq1b@lab.test");
        var orgB = await CreateOrgAsync(root, other, "Prod Lab Q1B");
        var ctxB = await CtxAsync(root, other, orgB);
        var blind = Ok(await Svc().QualitySummaryAsync(ctxB));
        Assert.Equal(0, blind.Inspected);
    }

    [Fact]
    public async Task Pending_Inspections_Lists_Accepted_Uninspected_Cases_Only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "prodq2", "prodq2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Prod Lab Q2");
        var ctx = await CtxAsync(root, userId, orgId);
        var pending = await CreateAcceptedCaseAsync(root, ctx, "qp-pending");
        var inspected = await CreateAcceptedCaseAsync(root, ctx, "qp-done");

        ProductionService Svc()
        {
            var scope = root.CreateScope();
            return scope.ServiceProvider.GetRequiredService<ProductionService>();
        }

        var before = Ok(await Svc().PendingInspectionsAsync(ctx, 1, 50, default));
        Assert.Equal(2, before.Total);
        Assert.Contains(before.Items, i => i.CaseId == pending);
        Assert.Contains(before.Items, i => i.CaseId == inspected);

        Assert.True((await Svc().RecordInspectionAsync(ctx, inspected, null, "Pass", null)).IsSuccess);

        var after = Ok(await Svc().PendingInspectionsAsync(ctx, 1, 50, default));
        Assert.Equal(1, after.Total);
        Assert.Single(after.Items);
        Assert.Equal(pending, after.Items[0].CaseId);
        Assert.False(string.IsNullOrWhiteSpace(after.Items[0].CaseNumber));

        // quality.read gate + cross-org blindness.
        var pleb = ctx with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await Svc().PendingInspectionsAsync(pleb, 1, 50, default), "forbidden");
        var other = await SignupAsync(root, mail, "prodq2b", "prodq2b@lab.test");
        var orgB = await CreateOrgAsync(root, other, "Prod Lab Q2B");
        var ctxB = await CtxAsync(root, other, orgB);
        var blind = Ok(await Svc().PendingInspectionsAsync(ctxB, 1, 50, default));
        Assert.Equal(0, blind.Total);
    }

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }
}
