// M06 service-level acceptance: intake lifecycle, snapshots + immunity, revisions,
// transitions, per-line cancel preview, duplicates, tenant isolation, audit.
// Every test starts reset. HTTP particle behavior is covered in M06ApiTests.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M06CaseTests : IClassFixture<TestDatabase>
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
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static async Task<(Guid ClinicId, Guid DentistId, Guid ItemId)> FixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Case Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var dentist = await crm.CreateDentistAsync(ctx, clinic.Value, $"Dr Case {suffix}", null, null, null);
        Assert.True(dentist.IsSuccess);
        var item = await catalog.CreateItemAsync(ctx, $"CSE-{suffix}", "Zirconia Crown", "Crown",
            "unit", 120m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        return (clinic.Value, dentist.Value, item.Value);
    }

    private static CaseLineInput Line(Guid itemId, string tooth = "11", string shade = "A2") =>
        new(itemId, tooth, shade, "Zirconia", 1, null);

    private static async Task RunRelayAsync(ServiceProvider root)
    {
        using var scope = root.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
    }

    private static void Ok(DentalLab.Domain.Common.Result r) =>
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    private static void FailCode(DentalLab.Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error!.Code);
    }
    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error!.Code);
    }

    [Fact]
    public async Task Intake_Submit_Accept_Writes_Snapshots_And_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "caseowner", "caseowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "s1");

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, dentistId, "PAT-001", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), "Handle with care",
                [Line(itemId, "11", "A2"), Line(itemId, "21", "A3")]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            caseId = created.Value.CaseId;
            Assert.Empty(created.Value.Warnings);

            var detail = await svc.GetAsync(ctx, caseId);
            Assert.True(detail.IsSuccess);
            Assert.Matches(@"^C-\d{4}-\d{4}$", detail.Value.CaseNumber);
            Assert.Equal("Draft", detail.Value.Status);
            Assert.Equal(2, detail.Value.LineCount);
            Assert.False(detail.Value.HasSnapshot);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            Ok(await svc.SubmitAsync(ctx, caseId));
            Ok(await svc.AcceptAsync(ctx, caseId));

            var detail = (await svc.GetAsync(ctx, caseId)).Value;
            Assert.Equal("Accepted", detail.Status);
            Assert.True(detail.HasSnapshot);

            var lines = (await svc.ListLinesAsync(ctx, caseId)).Value;
            Assert.All(lines, l =>
            {
                Assert.Equal(120m, l.SnapshotUnitPrice);
                Assert.Equal("USD", l.SnapshotCurrency);
                Assert.Equal("Zirconia Crown", l.SnapshotItemName);
            });

            var events = (await svc.ListEventsAsync(ctx, caseId)).Value;
            Assert.Contains(events, e => e.Action == "case.created");
            Assert.Contains(events, e => e.Action == "case.submitted");
            Assert.Contains(events, e => e.Action == "case.accepted");
        }

        await RunRelayAsync(root);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.ResourceKind == "case" && a.TenantId == orgId)
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("case.created", actions);
            Assert.Contains("case.submitted", actions);
            Assert.Contains("case.accepted", actions);
        }
    }

    [Fact]
    public async Task Intake_Validation_Rejects_Bad_Input()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "caseval", "caseval@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Val Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "v1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
        var past = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();

        // Missing shade (REQ-CSE-01).
        FailCode(await svc.CreateAsync(ctx, clinicId, dentistId, "P1", "Normal", future, null,
            [new CaseLineInput(itemId, "11", "", null, 1, null)]), "validation");
        // Bad tooth notation.
        FailCode(await svc.CreateAsync(ctx, clinicId, dentistId, "P1", "Normal", future, null,
            [new CaseLineInput(itemId, "99", "A2", null, 1, null)]), "validation");
        // Past due date.
        FailCode(await svc.CreateAsync(ctx, clinicId, dentistId, "P1", "Normal", past, null,
            [Line(itemId)]), "validation");
        // Unknown clinic (blind not-found).
        FailCode(await svc.CreateAsync(ctx, Guid.NewGuid(), dentistId, "P1", "Normal", future, null,
            [Line(itemId)]), "not-found");
        // Dentist from another clinic.
        FailCode(await svc.CreateAsync(ctx, clinicId, Guid.NewGuid(), "P1", "Normal", future, null,
            [Line(itemId)]), "not-found");
        // Empty lines.
        FailCode(await svc.CreateAsync(ctx, clinicId, dentistId, "P1", "Normal", future, null,
            []), "validation");
        // Bad priority.
        FailCode(await svc.CreateAsync(ctx, clinicId, dentistId, "P1", "Express", future, null,
            [Line(itemId)]), "validation");
        // Quantity out of range.
        FailCode(await svc.CreateAsync(ctx, clinicId, dentistId, "P1", "Normal", future, null,
            [new CaseLineInput(itemId, "11", "A2", null, 0, null)]), "validation");
    }

    [Fact]
    public async Task Retired_Catalog_Item_Blocked_At_Intake()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "caseret", "caseret@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Ret Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "r1");

        using (var scope = root.CreateScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
            Ok(await catalog.RetireItemAsync(ctx, itemId, "superseded"));
        }
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            FailCode(await svc.CreateAsync(ctx, clinicId, null, "P9", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [Line(itemId)]), "validation");
        }
    }

    [Fact]
    public async Task Duplicate_Suspicion_Warns_Without_Merging()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "casedup", "casedup@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Dup Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "d1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var first = await svc.CreateAsync(ctx, clinicId, null, "DUP-1", "Normal", future, null, [Line(itemId, "11")]);
        Assert.True(first.IsSuccess);
        Ok(await svc.SubmitAsync(ctx, first.Value.CaseId));

        // Same clinic + patient + tooth while the first is still open → warning, but created.
        var second = await svc.CreateAsync(ctx, clinicId, null, "DUP-1", "Normal", future, null, [Line(itemId, "11")]);
        Assert.True(second.IsSuccess);
        var warning = Assert.Single(second.Value.Warnings);
        Assert.Equal(first.Value.CaseId, warning.CaseId);
        Assert.Equal(["11"], warning.Teeth);

        // Different tooth → no warning.
        var third = await svc.CreateAsync(ctx, clinicId, null, "DUP-1", "Normal", future, null, [Line(itemId, "22")]);
        Assert.True(third.IsSuccess);
        Assert.Empty(third.Value.Warnings);
    }

    [Fact]
    public async Task Idempotent_Create_Replay_Returns_Original_Case()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "caseidem", "caseidem@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Idem Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "idem1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        const string key = "case-key-001";
        var first = await svc.CreateAsync(ctx, clinicId, dentistId, "IDEM-1", "Normal", future, null,
            [Line(itemId, "11", "A2")], null, key);
        Assert.True(first.IsSuccess, first.Error?.ToString());
        Assert.False(first.Value.Replay);

        // Retry with the same key and same content: same case, no duplicate intake.
        var replay = await svc.CreateAsync(ctx, clinicId, dentistId, "IDEM-1", "Normal", future, null,
            [Line(itemId, "11", "A2")], null, key);
        Assert.True(replay.IsSuccess, replay.Error?.ToString());
        Assert.True(replay.Value.Replay);
        Assert.Equal(first.Value.CaseId, replay.Value.CaseId);

        // Same key with different order content: crossed request, never a silent replay.
        FailCode(await svc.CreateAsync(ctx, clinicId, dentistId, "IDEM-OTHER", "Normal", future, null,
            [Line(itemId, "11", "A2")], null, key), "conflict");
    }

    [Fact]
    public async Task Accept_Snapshot_Survives_Catalog_Changes()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "casesnap", "casesnap@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Snap Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "n1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, null, "SNAP-1", "Normal", future, null, [Line(itemId)]);
            caseId = created.Value.CaseId;
            Ok(await svc.SubmitAsync(ctx, caseId));
            Ok(await svc.AcceptAsync(ctx, caseId));
        }
        using (var scope = root.CreateScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
            Ok(await catalog.UpdateItemAsync(ctx, itemId, "Zirconia Crown v2", "Crown", "unit", 999m, "USD", null));
        }
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var line = Assert.Single((await svc.ListLinesAsync(ctx, caseId)).Value);
            Assert.Equal(120m, line.SnapshotUnitPrice);
            Assert.Equal("Zirconia Crown", line.SnapshotItemName);
        }
    }

    [Fact]
    public async Task Revision_Requires_Reason_And_Returns_To_Submitted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "caserev", "caserev@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Rev Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "w1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, "REV-1", "Normal", future, "v1 notes", [Line(itemId)]);
        var caseId = created.Value.CaseId;
        Ok(await svc.SubmitAsync(ctx, caseId));
        Ok(await svc.AcceptAsync(ctx, caseId));

        FailCode(await svc.ReviseAsync(ctx, caseId, "  ", "v2 notes", null, null, null), "validation");
        FailCode(await svc.ReviseAsync(ctx, caseId, "ok reason", "v1 notes", null, null, null), "validation");

        var later = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14));
        Ok(await svc.ReviseAsync(ctx, caseId, "clinic asked for later delivery", "v2 notes", later, "Rush", null));
        var detail = (await svc.GetAsync(ctx, caseId)).Value;
        Assert.Equal("Submitted", detail.Status);
        Assert.Equal(1, detail.RevisionCount);
        Assert.Equal("v2 notes", detail.Notes);
        Assert.Equal(later, detail.DueDate);
        Assert.Equal("Rush", detail.Priority);

        var revision = Assert.Single((await svc.ListRevisionsAsync(ctx, caseId)).Value);
        Assert.Equal(1, revision.RevisionNumber);
        Assert.Contains("later delivery", revision.Reason);
        Assert.Contains("dueDate", revision.DiffJson);

        // Re-approval works after revision.
        Ok(await svc.AcceptAsync(ctx, caseId));
        Assert.Equal("Accepted", (await svc.GetAsync(ctx, caseId)).Value.Status);
    }

    [Fact]
    public async Task Invalid_Transitions_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "casetr", "casetr@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Tr Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "t1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, "TR-1", "Normal", future, null, [Line(itemId)]);
        var caseId = created.Value.CaseId;

        FailCode(await svc.AcceptAsync(ctx, caseId), "conflict");
        FailCode(await svc.CompleteAsync(ctx, caseId), "conflict");
        FailCode(await svc.RejectAsync(ctx, caseId, "x"), "validation");
        Ok(await svc.SubmitAsync(ctx, caseId));
        FailCode(await svc.SubmitAsync(ctx, caseId), "conflict");
        FailCode(await svc.CompleteAsync(ctx, caseId), "conflict");
        FailCode(await svc.ReviseAsync(ctx, caseId, "reason", null, null, null, null), "validation");
        Ok(await svc.RejectAsync(ctx, caseId, "shade unavailable"));
        FailCode(await svc.CancelAsync(ctx, caseId, "too late"), "conflict");
    }

    [Fact]
    public async Task Cancel_Line_Gives_Compensation_Preview()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "casecl", "casecl@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Cl Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "c1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, "CL-1", "Normal", future, null,
            [new CaseLineInput(itemId, "11", "A2", null, 2, null)]);
        var caseId = created.Value.CaseId;
        FailCode(await svc.CancelLineAsync(ctx, caseId, Guid.NewGuid(), "nope"), "conflict");
        Ok(await svc.SubmitAsync(ctx, caseId));
        Ok(await svc.AcceptAsync(ctx, caseId));

        var lineId = Assert.Single((await svc.ListLinesAsync(ctx, caseId)).Value).CaseLineId;
        var cancelled = await svc.CancelLineAsync(ctx, caseId, lineId, "tooth extracted");
        Assert.True(cancelled.IsSuccess);
        Assert.Equal(240m, cancelled.Value.Amount);
        Assert.Equal("USD", cancelled.Value.Currency);
        FailCode(await svc.CancelLineAsync(ctx, caseId, lineId, "again"), "conflict");

        var whole = await svc.CancelAsync(ctx, caseId, "clinic withdrew");
        Assert.True(whole.IsSuccess);
        Assert.Equal(0m, whole.Value.Amount);
    }

    [Fact]
    public async Task Tenant_Isolation_Is_Blind()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "casea", "casea@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Case A Lab");
        var ctxA = await CtxAsync(root, userA, orgA);
        var (clinicA, _, itemA) = await FixturesAsync(root, ctxA, "ia");
        var userB = await SignupAsync(root, mail, "caseb", "caseb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Case B Lab");
        var ctxB = await CtxAsync(root, userB, orgB);

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctxA, clinicA, null, "ISO-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [Line(itemA)]);
            caseId = created.Value.CaseId;
        }
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            FailCode(await svc.GetAsync(ctxB, caseId), "not-found");
            FailCode(await svc.SubmitAsync(ctxB, caseId), "not-found");
            FailCode(await svc.AcceptAsync(ctxB, caseId), "not-found");
            var search = await svc.SearchAsync(ctxB, null, null, null, null, true, "due", 1, 50);
            Assert.True(search.IsSuccess);
            Assert.Empty(search.Value.Items);
        }
    }

    [Fact]
    public async Task Member_Without_Case_Permission_Is_Denied()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "caseowner2", "caseowner2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Case Perm Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        Guid memberCtxUser;
        MembershipContext memberCtx;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<MembershipService>();
            var roles = sp.GetRequiredService<RoleService>();
            var memberRole = (await roles.ListAsync(ownerCtx)).Value.Single(r => r.Name == "Member").RoleId;
            var invite = await ms.InviteAsync(ownerCtx, "casemember@lab.test", [memberRole]);
            Assert.True(invite.IsSuccess);
            var accepted = await ms.AcceptAsync(mail.GetToken("invite", "casemember@lab.test"), "casemember", Pw);
            Assert.True(accepted.IsSuccess);
            memberCtxUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync("casemember"))!.UserId;
            memberCtx = await CtxAsync(root, memberCtxUser, orgId);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var (clinicId, _, itemId) = await FixturesAsync(root, ownerCtx, "p1");
            FailCode(await svc.CreateAsync(memberCtx, clinicId, null, "PM-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [Line(itemId)]), "forbidden");
            var created = await svc.CreateAsync(ownerCtx, clinicId, null, "PM-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [Line(itemId)]);
            FailCode(await svc.GetAsync(memberCtx, created.Value.CaseId), "forbidden");
        }
    }

    [Fact]
    public async Task Administrator_Role_Has_No_Case_Permission_By_Default()
    {
        // Least-privilege default (M04 Escalation test): the Administrator role grants
        // governance powers, NOT case powers. Owners bypass; admins need an explicit grant.
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "caseowner3", "caseowner3@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Case Least Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ownerCtx, "lp");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        Guid adminCtxUser;
        MembershipContext adminCtx;
        Guid adminMembership;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<MembershipService>();
            var roles = sp.GetRequiredService<RoleService>();
            var adminRole = (await roles.ListAsync(ownerCtx)).Value.Single(r => r.Name == "Administrator").RoleId;
            Assert.True((await ms.InviteAsync(ownerCtx, "caseadmin@lab.test", [adminRole])).IsSuccess);
            adminMembership = (await ms.AcceptAsync(mail.GetToken("invite", "caseadmin@lab.test"), "caseadmin", Pw)).Value;
            adminCtxUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync("caseadmin"))!.UserId;
            adminCtx = await CtxAsync(root, adminCtxUser, orgId);
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var svc = sp.GetRequiredService<CaseService>();
            FailCode(await svc.CreateAsync(adminCtx, clinicId, null, "LP-1", "Normal", future, null,
                [Line(itemId)]), "forbidden");

            // Explicit grant by the owner unlocks case work for the admin.
            var roles = sp.GetRequiredService<RoleService>();
            var caseRole = await roles.CreateAsync(ownerCtx, "CaseOps", ["cases.read", "cases.create", "cases.update", "orders.approve"]);
            Assert.True(caseRole.IsSuccess, caseRole.Error?.ToString());
            var ms = sp.GetRequiredService<MembershipService>();
            Ok(await ms.SetRolesAsync(ownerCtx, adminMembership, [caseRole.Value]));
            adminCtx = await CtxAsync(root, adminCtxUser, orgId);
            var created = await svc.CreateAsync(adminCtx, clinicId, null, "LP-1", "Normal", future, null,
                [Line(itemId)]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
        }
    }

    [Fact]
    public async Task Clinic_With_Open_Cases_Cannot_Deactivate()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "caseguard", "caseguard@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Guard Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "g1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<CaseService>();
        var crm = sp.GetRequiredService<CrmService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, "GUARD-1", "Normal", future, null, [Line(itemId)]);
        var caseId = created.Value.CaseId;

        FailCode(await crm.DeactivateClinicAsync(ctx, clinicId, "closing"), "conflict");
        Ok(await svc.SubmitAsync(ctx, caseId));
        Ok(await svc.AcceptAsync(ctx, caseId));
        Ok(await svc.CompleteAsync(ctx, caseId));
        Ok(await crm.DeactivateClinicAsync(ctx, clinicId, "contract ended"));
    }

    [Fact]
    public async Task Draft_Can_Be_Corrected_Until_Submitted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "casedraft", "casedraft@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Draft Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "e1");
        var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, "EDIT-1", "Normal", future, "v1", [Line(itemId, "11")]);
        var caseId = created.Value.CaseId;

        FailCode(await svc.UpdateDraftAsync(ctx, caseId, "", "Normal", future, null, null, [Line(itemId)]), "validation");
        Ok(await svc.UpdateDraftAsync(ctx, caseId, "EDIT-1b", "Rush", future, "v2", null,
            [Line(itemId, "11"), Line(itemId, "12", "B1")]));
        var detail = (await svc.GetAsync(ctx, caseId)).Value;
        Assert.Equal("EDIT-1b", detail.PatientRef);
        Assert.Equal("Rush", detail.Priority);
        Assert.Equal(2, detail.LineCount);
        Assert.Equal(0, detail.RevisionCount);
        var events = (await svc.ListEventsAsync(ctx, caseId)).Value;
        Assert.Contains(events, e => e.Action == "case.draft-updated");

        Ok(await svc.SubmitAsync(ctx, caseId));
        FailCode(await svc.UpdateDraftAsync(ctx, caseId, "EDIT-1c", "Normal", future, null, null,
            [Line(itemId)]), "conflict");
    }

    [Fact]
    public async Task Concurrent_Submit_Second_Writer_Loses()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "casecc", "casecc@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Case Cc Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "k1");

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, null, "CC-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [Line(itemId)]);
            caseId = created.Value.CaseId;
        }

        using var scopeA = root.CreateScope();
        using var scopeB = root.CreateScope();
        var svcA = scopeA.ServiceProvider.GetRequiredService<CaseService>();
        var svcB = scopeB.ServiceProvider.GetRequiredService<CaseService>();
        Ok(await svcA.SubmitAsync(ctx, caseId));
        FailCode(await svcB.SubmitAsync(ctx, caseId), "conflict");
    }
}
