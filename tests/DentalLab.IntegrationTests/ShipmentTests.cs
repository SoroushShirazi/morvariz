// G36 service-level acceptance: manual dispatch lifecycle, POD proof, failure/
// return paths, one-live-per-case guard, idempotent repeats, tenant isolation,
// permissions, audit. HTTP particle behavior is covered by delivery E2E.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Quality;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ShipmentTests : IClassFixture<TestDatabase>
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

    private static ShipmentService Ship(ServiceProvider root)
    {
        // Scope intentionally outlives the call (test-lifetime service, FinanceTests convention).
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ShipmentService>();
    }

    private static async Task<(Guid ClinicId, Guid ItemId)> FixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Ship Clinic {suffix}", null, null, null, "12 Lab Road", null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await catalog.CreateItemAsync(ctx, $"SH{suffix}", "Ship Crown", "Crown",
            "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        return (clinic.Value, item.Value);
    }

    private static async Task<Guid> CompletedCaseAsync(
        ServiceProvider root, MembershipContext ctx, Guid clinicId, Guid itemId, string patient)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, patient, "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(itemId, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var caseId = created.Value.CaseId;
        Assert.True((await svc.SubmitAsync(ctx, caseId)).IsSuccess);
        Assert.True((await svc.AcceptAsync(ctx, caseId)).IsSuccess);
        var completed = await svc.CompleteAsync(ctx, caseId);
        Assert.True(completed.IsSuccess, completed.Error?.ToString());
        // Dispatch now requires an approved quality release (P0 gate). Seed the
        // decision directly: this fixture exercises the shipment lifecycle, not
        // the inspection workflow.
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        db.QualityReleases.Add(new QualityRelease
        {
            ReleaseId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Status = QualityReleaseStatus.Approved,
            RequestedByMembershipId = ctx.MembershipId,
            RequestedAtUtc = DateTimeOffset.UtcNow,
            DecidedByMembershipId = ctx.MembershipId,
            DecidedAtUtc = DateTimeOffset.UtcNow,
            DecisionNote = "shipment test fixture",
        });
        await db.SaveChangesAsync();
        return caseId;
    }

    private static async Task<Guid> AcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, Guid clinicId, Guid itemId, string patient)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, patient, "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(itemId, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var caseId = created.Value.CaseId;
        Assert.True((await svc.SubmitAsync(ctx, caseId)).IsSuccess);
        Assert.True((await svc.AcceptAsync(ctx, caseId)).IsSuccess);
        return caseId;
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

    private static void FailConflictWith<T>(Result<T> r, string fragment)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal("conflict", r.Error!.Code);
        Assert.Contains(fragment, r.Error!.Message);
    }

    private static async Task RevokeReleaseAsync(ServiceProvider root, MembershipContext ctx, Guid caseId)
    {
        Guid releaseId;
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var rel = await db.QualityReleases.IgnoreQueryFilters()
                .SingleAsync(r => r.OrgId == ctx.OrgId && r.CaseId == caseId && r.Status == QualityReleaseStatus.Approved);
            releaseId = rel.ReleaseId;
        }
        using (var scope = root.CreateScope())
        {
            var releases = scope.ServiceProvider.GetRequiredService<QualityReleaseService>();
            var restricted = await releases.RestrictAsync(ctx, releaseId, "post-release complaint under investigation");
            Assert.True(restricted.IsSuccess, restricted.Error?.ToString());
        }
    }

    private static async Task CancelCaseDirectAsync(ServiceProvider root, Guid caseId)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var kase = await db.Cases.IgnoreQueryFilters().SingleAsync(c => c.CaseId == caseId);
        kase.Status = CaseStatus.Cancelled;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Full_Lifecycle_Draft_To_Delivered_With_Proof()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner1", "shipowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s1");
        var caseId = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-1");
        var svc = Ship(root);

        var draft = Ok(await svc.CreateDraftAsync(ctx, caseId));
        Assert.Equal("Draft", draft.Status);
        Assert.StartsWith("SHP-", draft.ShipmentNumber);
        Assert.Equal("12 Lab Road", draft.AddressSnapshot);

        var ready = Ok(await svc.MarkReadyAsync(ctx, draft.ShipmentId));
        Assert.Equal("Ready", ready.Status);

        var handed = Ok(await svc.HandOverAsync(ctx, draft.ShipmentId, "CourierManual", "TRK-1"));
        Assert.Equal("HandedOver", handed.Status);
        Assert.Equal("CourierManual", handed.Method);
        Assert.Equal("TRK-1", handed.TrackingRef);
        Assert.NotNull(handed.HandedOverAtUtc);

        var delivered = Ok(await svc.DeliverAsync(ctx, draft.ShipmentId, "Reception Desk", "Left at front desk"));
        Assert.Equal("Delivered", delivered.Status);
        Assert.Equal("Reception Desk", delivered.ReceiverName);
        Assert.NotNull(delivered.DeliveredAtUtc);

        // A repeat delivery is not idempotent success: the recorded receiver and
        // proof stay authoritative, and the second request is told why.
        var again = await svc.DeliverAsync(ctx, draft.ShipmentId, "Another Receiver", "Different note");
        FailConflictWith(again, "already delivered");
        Assert.Contains("Reception Desk", again.Error!.Message);
        Assert.Contains("UTC", again.Error!.Message);

        // New draft allowed after terminal (live index only guards live states).
        var redraft = Ok(await svc.CreateDraftAsync(ctx, caseId));
        Assert.Equal("Draft", redraft.Status);
        Assert.NotEqual(draft.ShipmentId, redraft.ShipmentId);
    }

    [Fact]
    public async Task Guards_Reject_Bad_States_And_Duplicates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner2", "shipowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s2");
        var acceptedId = await AcceptedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-2A");
        var completedId = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-2B");
        var svc = Ship(root);

        // Only completed cases ship.
        FailCode(await svc.CreateDraftAsync(ctx, acceptedId), "conflict");

        var draft = Ok(await svc.CreateDraftAsync(ctx, completedId));
        // Second live shipment for the same case is rejected.
        FailCode(await svc.CreateDraftAsync(ctx, completedId), "conflict");
        // Wrong transitions are rejected with the current state named.
        FailCode(await svc.DeliverAsync(ctx, draft.ShipmentId, "Someone", null), "conflict");
        FailCode(await svc.FailAsync(ctx, draft.ShipmentId, "Lost parcel"), "conflict");
        FailCode(await svc.ReturnAsync(ctx, draft.ShipmentId, "Refused"), "conflict");
        // Unknown method / bad proof are validation failures, not conflicts.
        Ok(await svc.MarkReadyAsync(ctx, draft.ShipmentId));
        FailCode(await svc.HandOverAsync(ctx, draft.ShipmentId, "Drone", null), "validation");
        FailCode(await svc.HandOverAsync(ctx, draft.ShipmentId, "Pickup", new string('x', 101)), "validation");
        FailCode(await svc.HandOverAsync(ctx, draft.ShipmentId, "Pickup", "><img src=x onerror=alert(1)>"), "validation");
        Ok(await svc.HandOverAsync(ctx, draft.ShipmentId, "pickup", null));
        FailCode(await svc.DeliverAsync(ctx, draft.ShipmentId, "X", null), "validation");
        FailCode(await svc.DeliverAsync(ctx, draft.ShipmentId, "Receiver", new string('y', 1001)), "validation");
    }

    [Fact]
    public async Task Failed_And_Returned_Paths_With_Reasons()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner3", "shipowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s3");
        var caseA = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-3A");
        var caseB = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-3B");
        var svc = Ship(root);

        var a = Ok(await svc.CreateDraftAsync(ctx, caseA));
        Ok(await svc.MarkReadyAsync(ctx, a.ShipmentId));
        Ok(await svc.HandOverAsync(ctx, a.ShipmentId, "HandDelivery", null));
        FailCode(await svc.FailAsync(ctx, a.ShipmentId, "no"), "validation");
        var failed = Ok(await svc.FailAsync(ctx, a.ShipmentId, "Nobody answered the door"));
        Assert.Equal("Failed", failed.Status);
        Assert.Equal("Nobody answered the door", failed.FailureReason);
        var returned = Ok(await svc.ReturnAsync(ctx, a.ShipmentId, "Parcel came back damaged"));
        Assert.Equal("Returned", returned.Status);

        // Direct return from handed-over (refused at the door) is allowed too.
        var b = Ok(await svc.CreateDraftAsync(ctx, caseB));
        Ok(await svc.MarkReadyAsync(ctx, b.ShipmentId));
        Ok(await svc.HandOverAsync(ctx, b.ShipmentId, "Pickup", null));
        var bReturned = Ok(await svc.ReturnAsync(ctx, b.ShipmentId, "Clinic refused duplicate parcel"));
        Assert.Equal("Returned", bReturned.Status);
    }

    [Fact]
    public async Task Tenant_Isolation_And_Permissions_Hold()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "shipowner4a", "shipowner4a@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Ship Lab 4A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var userB = await SignupAsync(root, mail, "shipowner4b", "shipowner4b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Ship Lab 4B");
        var ctxB = await CtxAsync(root, userB, orgB);
        var (clinicId, itemId) = await FixturesAsync(root, ctxA, "s4");
        var caseId = await CompletedCaseAsync(root, ctxA, clinicId, itemId, "SHP-PAT-4");
        var svc = Ship(root);
        var draft = Ok(await svc.CreateDraftAsync(ctxA, caseId));

        // Org B sees nothing: blind 404s and empty search.
        FailCode(await svc.GetAsync(ctxB, draft.ShipmentId), "not-found");
        FailCode(await svc.MarkReadyAsync(ctxB, draft.ShipmentId), "not-found");
        FailCode(await svc.CreateDraftAsync(ctxB, caseId), "not-found");
        var searchB = Ok(await svc.SearchAsync(ctxB, null, null, null, 1, 50));
        Assert.Equal(0, searchB.Total);

        // A member without shipping permissions is forbidden (not blind: same org).
        var pleb = ctxA with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await svc.CreateDraftAsync(pleb, caseId), "forbidden");
        FailCode(await svc.GetAsync(pleb, draft.ShipmentId), "forbidden");
        var searchPleb = await svc.SearchAsync(pleb, null, null, null, 1, 50);
        Assert.True(searchPleb.IsFailure);
        Assert.Equal("forbidden", searchPleb.Error!.Code);
    }

    [Fact]
    public async Task Search_Filters_And_Case_Scope_Work()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner5", "shipowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s5");
        var caseA = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-5A");
        var caseB = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-5B");
        var svc = Ship(root);
        var a = Ok(await svc.CreateDraftAsync(ctx, caseA));
        var b = Ok(await svc.CreateDraftAsync(ctx, caseB));
        Ok(await svc.MarkReadyAsync(ctx, a.ShipmentId));

        var ready = Ok(await svc.SearchAsync(ctx, "Ready", null, null, 1, 50));
        Assert.Equal(1, ready.Total);
        Assert.Equal(a.ShipmentId, ready.Items[0].ShipmentId);

        var byNumber = Ok(await svc.SearchAsync(ctx, null, null, b.ShipmentNumber, 1, 50));
        Assert.Equal(1, byNumber.Total);

        var byCase = Ok(await svc.ListByCaseAsync(ctx, caseA));
        Assert.Single(byCase);
        Assert.Equal("Ready", byCase[0].Status);
    }

    [Fact]
    public async Task Shipment_Operations_Are_Audited()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner6", "shipowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s6");
        var caseId = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-6");
        var svc = Ship(root);
        var draft = Ok(await svc.CreateDraftAsync(ctx, caseId));
        Ok(await svc.MarkReadyAsync(ctx, draft.ShipmentId));
        Ok(await svc.HandOverAsync(ctx, draft.ShipmentId, "Pickup", null));
        Ok(await svc.DeliverAsync(ctx, draft.ShipmentId, "Dr Receiver", null));

        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId && a.ResourceKind == "shipment")
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("shipment.created", actions);
            Assert.Contains("shipment.marked-ready", actions);
            Assert.Contains("shipment.handed-over", actions);
            Assert.Contains("shipment.delivered", actions);
        }
    }

    [Fact]
    public async Task Concurrent_CreateDraft_Pair_Yields_One_Success_And_Live_Conflict_With_Detail()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner7", "shipowner7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s7");
        var caseId = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-7");

        // Both racers pass the guard before either commits; the filtered unique
        // index UX_Shipment_Org_Case_Live is the final arbiter. Exactly one draft
        // wins; the loser reports the live shipment with its number and status.
        using var barrier = new Barrier(2);
        async Task<string> Attempt()
        {
            barrier.SignalAndWait(TimeSpan.FromSeconds(30));
            using var scope = root.CreateScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<ShipmentService>()
                .CreateDraftAsync(ctx, caseId);
            return outcome.IsSuccess
                ? "ok|" + outcome.Value.ShipmentNumber
                : outcome.Error!.Code + "|" + outcome.Error!.Message;
        }

        var attempts = await Task.WhenAll(Task.Run(Attempt), Task.Run(Attempt));
        Assert.Equal(1, attempts.Count(a => a.StartsWith("ok|", StringComparison.Ordinal)));
        var loser = Assert.Single(attempts.Where(a => !a.StartsWith("ok|", StringComparison.Ordinal)));
        Assert.StartsWith("conflict|", loser, StringComparison.Ordinal);
        var detail = loser["conflict|".Length..];
        Assert.Contains("already has live shipment", detail);
        Assert.Contains("Resolve it first", detail);
    }

    [Fact]
    public async Task Concurrent_CreateDraft_On_Different_Cases_Retries_Number_Collision_To_Success()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner8", "shipowner8@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 8");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s8");
        var caseA = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-8A");
        var caseB = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-8B");

        // Both racers read the same count prefix and mint the same SHP-YYYY-NNNN
        // candidate; UX_Shipment_Org_Number rejects the second insert and the
        // service retries with a fresh candidate. Both drafts must land with
        // distinct numbers — a number is never issued twice.
        using var barrier = new Barrier(2);
        async Task<DentalLab.Domain.Common.Result<ShipmentDetails>> Attempt(Guid targetCaseId)
        {
            barrier.SignalAndWait(TimeSpan.FromSeconds(30));
            using var scope = root.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ShipmentService>()
                .CreateDraftAsync(ctx, targetCaseId);
        }

        var results = await Task.WhenAll(
            Task.Run(() => Attempt(caseA)),
            Task.Run(() => Attempt(caseB)));
        Assert.All(results, r => Assert.True(r.IsSuccess, r.Error?.ToString()));
        Assert.NotEqual(results[0].Value.ShipmentNumber, results[1].Value.ShipmentNumber);
        Assert.StartsWith("SHP-", results[0].Value.ShipmentNumber, StringComparison.Ordinal);
        Assert.StartsWith("SHP-", results[1].Value.ShipmentNumber, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Transitions_Blocked_After_Release_Revoked()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner9", "shipowner9@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 9");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s9");
        var caseReady = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-9R");
        var caseHandover = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-9H");
        var caseDeliver = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-9D");
        var svc = Ship(root);

        var draft = Ok(await svc.CreateDraftAsync(ctx, caseReady));
        var ready = Ok(await svc.CreateDraftAsync(ctx, caseHandover));
        Ok(await svc.MarkReadyAsync(ctx, ready.ShipmentId));
        var handed = Ok(await svc.CreateDraftAsync(ctx, caseDeliver));
        Ok(await svc.MarkReadyAsync(ctx, handed.ShipmentId));
        Ok(await svc.HandOverAsync(ctx, handed.ShipmentId, "Pickup", null));

        await RevokeReleaseAsync(root, ctx, caseReady);
        await RevokeReleaseAsync(root, ctx, caseHandover);
        await RevokeReleaseAsync(root, ctx, caseDeliver);

        // Fresh scope: the revocations above committed through other contexts,
        // so the asserting reads must not reuse entities tracked before them.
        using var assertScope = root.CreateScope();
        var fresh = assertScope.ServiceProvider.GetRequiredService<ShipmentService>();
        FailConflictWith(await fresh.MarkReadyAsync(ctx, draft.ShipmentId), "no approved quality release");
        FailConflictWith(await fresh.HandOverAsync(ctx, ready.ShipmentId, "Pickup", null), "no approved quality release");
        FailConflictWith(await fresh.DeliverAsync(ctx, handed.ShipmentId, "Receiver", null), "no approved quality release");
    }

    [Fact]
    public async Task Transitions_Blocked_After_Case_Cancelled()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner10", "shipowner10@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 10");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s10");
        var caseReady = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-10R");
        var caseHandover = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-10H");
        var caseDeliver = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-10D");
        var svc = Ship(root);

        var draft = Ok(await svc.CreateDraftAsync(ctx, caseReady));
        var ready = Ok(await svc.CreateDraftAsync(ctx, caseHandover));
        Ok(await svc.MarkReadyAsync(ctx, ready.ShipmentId));
        var handed = Ok(await svc.CreateDraftAsync(ctx, caseDeliver));
        Ok(await svc.MarkReadyAsync(ctx, handed.ShipmentId));
        Ok(await svc.HandOverAsync(ctx, handed.ShipmentId, "Pickup", null));

        // CaseService refuses to cancel Completed work (history intact), so the
        // cancellation is applied as a direct status move — the transition guard
        // reads the same Completed precondition either way.
        await CancelCaseDirectAsync(root, caseReady);
        await CancelCaseDirectAsync(root, caseHandover);
        await CancelCaseDirectAsync(root, caseDeliver);

        // Fresh scope: the cancellations above committed through another context,
        // so the asserting reads must not reuse entities tracked before them.
        using var assertScope = root.CreateScope();
        var fresh = assertScope.ServiceProvider.GetRequiredService<ShipmentService>();
        FailConflictWith(await fresh.MarkReadyAsync(ctx, draft.ShipmentId), "dispatch requires a completed case");
        FailConflictWith(await fresh.HandOverAsync(ctx, ready.ShipmentId, "Pickup", null), "dispatch requires a completed case");
        var deliver = await fresh.DeliverAsync(ctx, handed.ShipmentId, "Receiver", null);
        FailConflictWith(deliver, "dispatch requires a completed case");
        Assert.Contains("Cancelled", deliver.Error!.Message);
    }

    [Fact]
    public async Task Duplicate_Deliver_Returns_Conflict_With_Recorded_Receiver()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "shipowner11", "shipowner11@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ship Lab 11");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, itemId) = await FixturesAsync(root, ctx, "s11");
        var caseId = await CompletedCaseAsync(root, ctx, clinicId, itemId, "SHP-PAT-11");
        var svc = Ship(root);

        var draft = Ok(await svc.CreateDraftAsync(ctx, caseId));
        Ok(await svc.MarkReadyAsync(ctx, draft.ShipmentId));
        Ok(await svc.HandOverAsync(ctx, draft.ShipmentId, "Pickup", null));
        var first = Ok(await svc.DeliverAsync(ctx, draft.ShipmentId, "Operator Alpha", "Signed slip"));
        Assert.Equal("Delivered", first.Status);
        Assert.Equal("Operator Alpha", first.ReceiverName);

        // Sequential repeat (two tabs): 409, the first proof is never overwritten.
        var duplicate = await svc.DeliverAsync(ctx, draft.ShipmentId, "Operator Beta", "Other proof");
        FailConflictWith(duplicate, "already delivered");
        Assert.Contains("Operator Alpha", duplicate.Error!.Message);
        Assert.DoesNotContain("Operator Beta", duplicate.Error!.Message);

        var stored = Ok(await svc.GetAsync(ctx, draft.ShipmentId));
        Assert.Equal("Operator Alpha", stored.ReceiverName);
        Assert.Equal("Signed slip", stored.ProofNote);
    }
}
