// Phase 35 acceptance: inspection review and explicit product quality release
// over real Case/Production/Quality records in an isolated database.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class QualityReleaseTests : IClassFixture<TestDatabase>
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
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync(email, (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess, result.Error?.ToString());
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

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix,
        bool approvedDesign = true)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"QR Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"QR-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"QR-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        if (approvedDesign)
        {
            // Release readiness requires an approved design. Seed the decision
            // directly: the approval workflow itself is covered by DesignApprovalTests.
            using var designScope = root.CreateScope();
            var db = designScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            db.DesignApprovals.Add(new DesignApproval
            {
                ApprovalId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = created.Value.CaseId,
                AssetId = Guid.NewGuid(), AssetVersion = 1, Decision = DesignDecisions.Approved,
                Reason = "Integration fixture: design reviewed.",
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }
        return created.Value.CaseId;
    }

    private static async Task<Guid> CreateTaskAsync(ServiceProvider root, MembershipContext ctx,
        Guid caseId, string title)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, caseId, new TaskInput(title, null, null, null, null, "Normal"));
        Assert.True(result.IsSuccess, result.Error?.ToString());
        return result.Value.TaskId;
    }

    private static async Task<Guid> RecordInspectionAsync(ServiceProvider root, MembershipContext ctx,
        Guid caseId, string verdict, string? reason)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ProductionService>()
            .RecordInspectionAsync(ctx, caseId, null, verdict, reason);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        return result.Value.InspectionId;
    }

    [Fact]
    public async Task Inspection_Must_Be_Reviewed_Before_An_Explicit_Release_Is_Approved()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr1", "qr1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release One");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R1");
        var inspectionId = await RecordInspectionAsync(root, ctx, caseId, "Pass", "final conformity check");

        using var scope = root.CreateScope();
        var releaseService = scope.ServiceProvider.GetRequiredService<QualityReleaseService>();
        var reviewService = scope.ServiceProvider.GetRequiredService<InspectionReviewService>();

        var before = await releaseService.EvaluateAsync(ctx, caseId);
        Assert.True(before.IsSuccess, before.Error?.ToString());
        Assert.Equal("Blocked", before.Value.Decision);
        Assert.Contains(before.Value.Checks, c => c.Key == "inspection-review"
            && c.Status == "Blocked");
        Assert.Equal("conflict", (await releaseService.RequestAsync(ctx, caseId, "please release")).Error!.Code);

        var review = await reviewService.ReviewAsync(ctx, inspectionId, "Approve", "independent review");
        Assert.True(review.IsSuccess, review.Error?.ToString());
        Assert.Equal("Approved", review.Value.ReviewStatus);

        var after = await releaseService.EvaluateAsync(ctx, caseId);
        Assert.True(after.IsSuccess);
        Assert.Equal("ReadyWithWarnings", after.Value.Decision);
        Assert.Contains(after.Value.Checks, c => c.Key == "final-inspection" && c.Status == "Pass");
        Assert.Contains(after.Value.Checks, c => c.Key == "inspection-review" && c.Status == "Pass");

        var requested = await releaseService.RequestAsync(ctx, caseId, "final release request");
        Assert.True(requested.IsSuccess, requested.Error?.ToString());
        Assert.Equal("Pending", requested.Value.Status);
        var approved = await releaseService.DecideAsync(ctx, requested.Value.ReleaseId, "Approve", "released");
        Assert.True(approved.IsSuccess, approved.Error?.ToString());
        Assert.Equal("Approved", approved.Value.Status);
        Assert.Equal(ctx.MembershipId, approved.Value.DecidedByMembershipId);

        var list = await releaseService.ListForCaseAsync(ctx, caseId);
        Assert.True(list.IsSuccess);
        Assert.Equal("Approved", Assert.Single(list.Value).Status);
    }

    [Fact]
    public async Task Open_Nonconformance_Blocks_Release_Even_After_A_Later_Pass()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr2", "qr2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Two");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R2");
        var failedId = await RecordInspectionAsync(root, ctx, caseId, "Fail", "surface defect observed");

        using var scope = root.CreateScope();
        var ncrs = scope.ServiceProvider.GetRequiredService<NonconformanceService>();
        var created = await ncrs.CreateAsync(ctx, caseId, failedId, "Surface", "Surface defect",
            "A surface defect was observed during final inspection.", null, null, null, null, null, null);
        Assert.True(created.IsSuccess, created.Error?.ToString());

        var passedId = await RecordInspectionAsync(root, ctx, caseId, "Pass", "rework verified");
        var review = scope.ServiceProvider.GetRequiredService<InspectionReviewService>();
        Assert.True((await review.ReviewAsync(ctx, passedId, "Approve", "reinspection approved")).IsSuccess);
        var release = scope.ServiceProvider.GetRequiredService<QualityReleaseService>();
        var readiness = await release.EvaluateAsync(ctx, caseId);
        Assert.True(readiness.IsSuccess);
        Assert.Equal("Blocked", readiness.Value.Decision);
        Assert.Contains(readiness.Value.Checks, c => c.Key == "nonconformances"
            && c.Status == "Blocked");
        Assert.Equal("conflict", (await release.RequestAsync(ctx, caseId, null)).Error!.Code);
    }

    [Fact]
    public async Task Release_Rechecks_Holds_And_A_Later_Restriction_Preserves_The_Decision()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr3", "qr3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Three");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R3");
        var inspectionId = await RecordInspectionAsync(root, ctx, caseId, "Pass", "final conformity check");

        using var scope = root.CreateScope();
        var review = scope.ServiceProvider.GetRequiredService<InspectionReviewService>();
        var holds = scope.ServiceProvider.GetRequiredService<QualityHoldService>();
        var release = scope.ServiceProvider.GetRequiredService<QualityReleaseService>();
        Assert.True((await review.ReviewAsync(ctx, inspectionId, "Approve", "approved")).IsSuccess);
        var requested = await release.RequestAsync(ctx, caseId, "release request");
        Assert.True(requested.IsSuccess, requested.Error?.ToString());

        var hold = await holds.CreateAsync(ctx, "Case", caseId, "Investigation hold");
        Assert.True(hold.IsSuccess, hold.Error?.ToString());
        var blocked = await release.EvaluateAsync(ctx, caseId);
        Assert.True(blocked.IsSuccess);
        Assert.Equal("Blocked", blocked.Value.Decision);
        Assert.Equal("conflict", (await release.DecideAsync(ctx,
            requested.Value.ReleaseId, "Approve", "should not approve")).Error!.Code);

        Assert.True((await holds.ReleaseAsync(ctx, hold.Value.HoldId, "investigation completed")).IsSuccess);
        var approved = await release.DecideAsync(ctx, requested.Value.ReleaseId, "Approve", "released");
        Assert.True(approved.IsSuccess, approved.Error?.ToString());
        Assert.Equal("Approved", approved.Value.Status);
        Assert.Equal(ctx.MembershipId, approved.Value.DecidedByMembershipId);

        var restricted = await release.RestrictAsync(ctx, requested.Value.ReleaseId,
            "Post-release complaint under investigation");
        Assert.True(restricted.IsSuccess, restricted.Error?.ToString());
        Assert.Equal("Restricted", restricted.Value.Status);
        Assert.Equal(ctx.MembershipId, restricted.Value.DecidedByMembershipId);
        Assert.Equal("Post-release complaint under investigation", restricted.Value.RestrictionReason);
        var history = await release.ListForCaseAsync(ctx, caseId);
        Assert.True(history.IsSuccess);
        Assert.Equal("Restricted", Assert.Single(history.Value).Status);
    }

    [Fact]
    public async Task Multiple_Independent_Holds_Must_All_Be_Cleared()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr4", "qr4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Four");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R4");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Completed task");
        using (var scope = root.CreateScope())
        {
            var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var completed = await production.CompleteTaskAsync(ctx, taskId, "Work completed");
            Assert.True(completed.IsSuccess, completed.Error?.ToString());
        }
        var inspectionId = await RecordInspectionAsync(root, ctx, caseId, "Pass", "final conformity check");

        using var checkScope = root.CreateScope();
        var holds = checkScope.ServiceProvider.GetRequiredService<QualityHoldService>();
        var release = checkScope.ServiceProvider.GetRequiredService<QualityReleaseService>();
        var review = checkScope.ServiceProvider.GetRequiredService<InspectionReviewService>();
        Assert.True((await review.ReviewAsync(ctx, inspectionId, "Approve", "approved")).IsSuccess);
        var caseHold = await holds.CreateAsync(ctx, "Case", caseId, "Case conformity hold");
        Assert.True(caseHold.IsSuccess, caseHold.Error?.ToString());
        var taskHold = await holds.CreateAsync(ctx, "Task", taskId, "Task evidence hold");
        Assert.True(taskHold.IsSuccess, taskHold.Error?.ToString());

        var blocked = await release.EvaluateAsync(ctx, caseId);
        Assert.True(blocked.IsSuccess);
        Assert.Equal("Blocked", blocked.Value.Decision);
        var holdCheck = blocked.Value.Checks.Single(c => c.Key == "quality-holds");
        Assert.Equal("Blocked", holdCheck.Status);
        Assert.Equal(2, holdCheck.Details.Count);

        Assert.True((await holds.ReleaseAsync(ctx, caseHold.Value.HoldId, "case review complete")).IsSuccess);
        var stillBlocked = await release.EvaluateAsync(ctx, caseId);
        Assert.True(stillBlocked.IsSuccess);
        Assert.Equal("Blocked", stillBlocked.Value.Decision);
        Assert.Single(stillBlocked.Value.Checks.Single(c => c.Key == "quality-holds").Details);

        Assert.True((await holds.ReleaseAsync(ctx, taskHold.Value.HoldId, "task evidence verified")).IsSuccess);
        var clear = await release.EvaluateAsync(ctx, caseId);
        Assert.True(clear.IsSuccess);
        Assert.NotEqual("Blocked", clear.Value.Decision);
    }

    [Fact]
    public async Task Review_Approval_Requires_Pinned_Checklist_Evidence()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr6", "qr6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Six");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R6");

        using var scope = root.CreateScope();
        var templates = scope.ServiceProvider.GetRequiredService<QualityTemplateService>();
        var created = await templates.CreateAsync(ctx, "Final Crown Plan", "Crown", "Final");
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var revision = await scope.ServiceProvider.GetRequiredService<QualityTemplateService>()
            .AddRevisionAsync(ctx, created.Value.TemplateId, "Final Crown Plan",
                "[{\"code\":\"dimension\",\"text\":\"Dimension check\",\"requiresEvidence\":true}]");
        Assert.True(revision.IsSuccess, revision.Error?.ToString());
        Assert.True((await templates.SubmitAsync(ctx, created.Value.TemplateId)).IsSuccess);
        Assert.True((await templates.ApproveAsync(ctx, created.Value.TemplateId)).IsSuccess);
        Assert.True((await templates.ReleaseAsync(ctx, created.Value.TemplateId)).IsSuccess);

        var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
        var inspection = await production.RecordInspectionAsync(ctx, caseId, null, "Pass",
            "inspection recorded under released plan", created.Value.TemplateId,
            revision.Value.RevisionNumber);
        Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
        var review = scope.ServiceProvider.GetRequiredService<InspectionReviewService>();
        var missing = await review.ReviewAsync(ctx, inspection.Value.InspectionId, "Approve", "checked");
        Assert.Equal("validation", missing.Error!.Code);

        var observations = scope.ServiceProvider.GetRequiredService<QualityObservationService>();
        Assert.True((await observations.AddAsync(ctx, caseId, inspection.Value.InspectionId,
            "Dimension check", "verified visually", null, null, "Pass", null)).IsSuccess);
        var stillMissing = await review.ReviewAsync(ctx, inspection.Value.InspectionId, "Approve", "checked");
        Assert.Equal("validation", stillMissing.Error!.Code);
    }

    [Fact]
    public async Task Numeric_Criteria_Are_Evaluated_And_A_Pass_Verdict_Cannot_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr7", "qr7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Seven");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R7");

        using var scope = root.CreateScope();
        var templates = scope.ServiceProvider.GetRequiredService<QualityTemplateService>();
        var created = await templates.CreateAsync(ctx, "Numeric plan", "Crown", "Final");
        Assert.True(created.IsSuccess, created.Error?.ToString());
        const string itemsJson =
            "[{\"code\":\"dim\",\"text\":\"Dimension\",\"requiresEvidence\":false,\"resultType\":\"numeric\",\"unit\":\"mm\",\"min\":1,\"max\":10,\"source\":\"TEST FIXTURE — not a laboratory requirement\"}]";
        var revision = await templates.AddRevisionAsync(ctx, created.Value.TemplateId,
            "Numeric plan", itemsJson);
        Assert.True(revision.IsSuccess, revision.Error?.ToString());
        Assert.True((await templates.SubmitAsync(ctx, created.Value.TemplateId)).IsSuccess);
        Assert.True((await templates.ApproveAsync(ctx, created.Value.TemplateId)).IsSuccess);
        Assert.True((await templates.ReleaseAsync(ctx, created.Value.TemplateId)).IsSuccess);

        var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
        var inspection = await production.RecordInspectionAsync(ctx, caseId, null, "Pass",
            "criteria run", created.Value.TemplateId, revision.Value.RevisionNumber);
        Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
        var review = scope.ServiceProvider.GetRequiredService<InspectionReviewService>();
        var missing = await review.ReviewAsync(ctx, inspection.Value.InspectionId, "Approve", "checked");
        Assert.Equal("validation", missing.Error!.Code);

        var observations = scope.ServiceProvider.GetRequiredService<QualityObservationService>();
        var wrongUnit = await observations.AddAsync(ctx, caseId, inspection.Value.InspectionId,
            "dim", "5", "cm", null, null, null);
        Assert.Equal("validation", wrongUnit.Error!.Code);
        var outOfRange = await observations.AddAsync(ctx, caseId, inspection.Value.InspectionId,
            "dim", "11", "mm", null, null, null);
        Assert.True(outOfRange.IsSuccess, outOfRange.Error?.ToString());
        Assert.Equal("Fail", outOfRange.Value.Result);
        var conflict = await review.ReviewAsync(ctx, inspection.Value.InspectionId, "Approve", "checked");
        Assert.Equal("validation", conflict.Error!.Code);

        var second = await production.RecordInspectionAsync(ctx, caseId, null, "Pass",
            "corrected criteria run", created.Value.TemplateId, revision.Value.RevisionNumber);
        Assert.True(second.IsSuccess, second.Error?.ToString());
        var boundary = await observations.AddAsync(ctx, caseId, second.Value.InspectionId,
            "dim", "10", "mm", null, null, null);
        Assert.True(boundary.IsSuccess, boundary.Error?.ToString());
        Assert.Equal("Pass", boundary.Value.Result);
        var approved = await review.ReviewAsync(ctx, second.Value.InspectionId, "Approve", "checked");
        Assert.True(approved.IsSuccess, approved.Error?.ToString());

        var workspace = scope.ServiceProvider.GetRequiredService<InspectionWorkspaceService>()
            .GetAsync(ctx, caseId, second.Value.InspectionId);
        var detail = await workspace;
        Assert.True(detail.IsSuccess, detail.Error?.ToString());
        Assert.Single(detail.Value.Criteria);
        Assert.Contains(detail.Value.Evaluations, e => e.Status == "Pass");
        Assert.False(detail.Value.HasBlockingProblem);
    }

    [Fact]
    public async Task Verified_Capa_Needs_An_Independent_Effective_Review_Before_Close_And_Release()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr8", "qr8@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Eight");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R8");
        var failedId = await RecordInspectionAsync(root, ctx, caseId, "Fail", "surface defect observed");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ncrs = sp.GetRequiredService<NonconformanceService>();
        var investigations = sp.GetRequiredService<InvestigationService>();
        var release = sp.GetRequiredService<QualityReleaseService>();

        var ncr = await ncrs.CreateAsync(ctx, caseId, failedId, "Process", "Sinter profile",
            "The profile deviated from the released programme.", null, null, null, null, null, null);
        Assert.True(ncr.IsSuccess, ncr.Error?.ToString());
        var inv = await investigations.StartAsync(ctx, ncr.Value.NcrId, null);
        Assert.True(inv.IsSuccess, inv.Error?.ToString());
        var action = await investigations.CreateActionAsync(ctx, inv.Value.InvestigationId,
            "Recalibrate the furnace", ctx.MembershipId, null);
        Assert.True(action.IsSuccess, action.Error?.ToString());
        Assert.True((await investigations.CompleteActionAsync(ctx, action.Value.ActionId,
            "Furnace recalibrated against the released programme.", null)).IsSuccess);

        var verifier = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), orgId, null,
            false, ["capa.manage"], 1);
        Assert.True((await investigations.VerifyActionAsync(verifier, action.Value.ActionId,
            "Calibration record checked.")).IsSuccess);

        // Unreviewed verification cannot close and blocks product release.
        Assert.Equal("validation", (await investigations.CloseActionAsync(verifier,
            action.Value.ActionId)).Error!.Code);
        var blocked = await release.EvaluateAsync(ctx, caseId);
        Assert.True(blocked.IsSuccess, blocked.Error?.ToString());
        Assert.Contains(blocked.Value.Checks, c => c.Key == "capa-effectiveness"
            && c.Status == "Blocked");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        // The responsible person and the implementation verifier cannot review effectiveness.
        Assert.Equal("forbidden", (await investigations.SubmitEffectivenessAsync(ctx,
            action.Value.ActionId, "Rework record review", today.AddDays(-30), today,
            "Effective", null, "No recurrence in the review window.")).Error!.Code);
        Assert.Equal("forbidden", (await investigations.SubmitEffectivenessAsync(verifier,
            action.Value.ActionId, "Rework record review", today.AddDays(-30), today,
            "Effective", null, "No recurrence in the review window.")).Error!.Code);

        var reviewer = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), orgId, null,
            false, ["capa.manage"], 1);
        var ineffective = await investigations.SubmitEffectivenessAsync(reviewer,
            action.Value.ActionId, "Review of rework records and recurrence reports",
            today.AddDays(-30), today, "Ineffective", null,
            "The deviation recurred on two later cases in the same window.");
        Assert.True(ineffective.IsSuccess, ineffective.Error?.ToString());
        Assert.Equal("Ineffective", ineffective.Value.EffectivenessResult);
        Assert.Equal("validation", (await investigations.CloseActionAsync(verifier,
            action.Value.ActionId)).Error!.Code);
        var stillBlocked = await release.EvaluateAsync(ctx, caseId);
        Assert.Contains(stillBlocked.Value.Checks, c => c.Key == "capa-effectiveness"
            && c.Status == "Blocked");

        // A later independent review can supersede the judgement; history is preserved.
        var reviewer2 = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), orgId, null,
            false, ["capa.manage"], 1);
        var effective = await investigations.SubmitEffectivenessAsync(reviewer2,
            action.Value.ActionId, "Post-improvement review of the same rework records",
            today.AddDays(-10), today, "Effective", null,
            "No recurrence was recorded after the recalibration.");
        Assert.True(effective.IsSuccess, effective.Error?.ToString());
        Assert.Equal("Effective", effective.Value.EffectivenessResult);
        var history = await investigations.ListEffectivenessAsync(ctx, action.Value.ActionId);
        Assert.True(history.IsSuccess);
        Assert.Equal(2, history.Value.Count);
        var detail = await investigations.GetActionAsync(ctx, action.Value.ActionId);
        Assert.True(detail.IsSuccess);
        Assert.Equal("Effective", detail.Value.EffectivenessResult);
        Assert.Equal(reviewer2.MembershipId, (await investigations.ListEffectivenessAsync(ctx,
            action.Value.ActionId)).Value[^1].ReviewerMembershipId);

        Assert.True((await investigations.CloseActionAsync(verifier, action.Value.ActionId)).IsSuccess);
        var released = await release.EvaluateAsync(ctx, caseId);
        Assert.Contains(released.Value.Checks, c => c.Key == "capa-effectiveness"
            && c.Status == "Pass");

        var foreign = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null,
            false, ["capa.manage"], 1);
        Assert.Equal("not-found", (await investigations.GetActionAsync(foreign,
            action.Value.ActionId)).Error!.Code);
        Assert.Equal("not-found", (await investigations.ListEffectivenessAsync(foreign,
            action.Value.ActionId)).Error!.Code);
        Assert.Equal("not-found", (await investigations.SubmitEffectivenessAsync(foreign,
            action.Value.ActionId, "Foreign review", today.AddDays(-2), today, "Effective",
            null, "Cross-tenant attempt.")).Error!.Code);
    }

    [Fact]
    public async Task Failing_Observation_Blocks_Release_And_Reviewed_Evidence_Is_Immutable()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr9", "qr9@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Nine");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R9");
        var inspectionId = await RecordInspectionAsync(root, ctx, caseId, "Pass", "final conformity check");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var observations = sp.GetRequiredService<QualityObservationService>();
        var review = sp.GetRequiredService<InspectionReviewService>();
        var release = sp.GetRequiredService<QualityReleaseService>();

        // Q-01: a Fail observation recorded against a Pass verdict blocks the gate
        // even before any review decision exists.
        Assert.True((await observations.AddAsync(ctx, caseId, inspectionId,
            "Margins fit", "Gap 0.4 mm", "mm", null, "Fail", null)).IsSuccess);
        var blocked = await release.EvaluateAsync(ctx, caseId);
        Assert.True(blocked.IsSuccess, blocked.Error?.ToString());
        Assert.Equal("Blocked", blocked.Value.Decision);
        Assert.Contains(blocked.Value.Checks, c => c.Key == "final-inspection"
            && c.Status == "Blocked");
        Assert.Equal("conflict", (await release.RequestAsync(ctx, caseId, null)).Error!.Code);

        // The contradictory Pass cannot be approved either.
        Assert.Equal("validation",
            (await review.ReviewAsync(ctx, inspectionId, "Approve", "checked")).Error!.Code);

        // A later clean inspection can be approved, but its evidence is now
        // immutable: no observation may be appended after review.
        var cleanId = await RecordInspectionAsync(root, ctx, caseId, "Pass", "recheck");
        Assert.True((await review.ReviewAsync(ctx, cleanId, "Approve", "checked")).IsSuccess);
        Assert.Equal("conflict", (await observations.AddAsync(ctx, caseId, cleanId,
            "Margins fit", "Gap 0.4 mm", "mm", null, "Fail", null)).Error!.Code);
        var after = await release.EvaluateAsync(ctx, caseId);
        Assert.True(after.IsSuccess);
        Assert.Equal("ReadyWithWarnings", after.Value.Decision);
        Assert.Contains(after.Value.Checks, c => c.Key == "final-inspection" && c.Status == "Pass");
    }

    [Fact]
    public async Task Incomplete_Pinned_Plan_Blocks_Readiness_And_Reevaluates_After_Observations()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr10", "qr10@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Ten");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R10");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var templates = sp.GetRequiredService<QualityTemplateService>();
        var created = await templates.CreateAsync(ctx, "Required margins plan", "Crown", "Final");
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var revision = await templates.AddRevisionAsync(ctx, created.Value.TemplateId,
            "Required margins plan",
            "[{\"code\":\"margins\",\"text\":\"Margins fit\",\"requiresEvidence\":false,\"resultType\":\"check\",\"required\":true}]");
        Assert.True(revision.IsSuccess, revision.Error?.ToString());
        Assert.True((await templates.SubmitAsync(ctx, created.Value.TemplateId)).IsSuccess);
        Assert.True((await templates.ApproveAsync(ctx, created.Value.TemplateId)).IsSuccess);
        Assert.True((await templates.ReleaseAsync(ctx, created.Value.TemplateId)).IsSuccess);

        var production = sp.GetRequiredService<ProductionService>();
        var inspection = await production.RecordInspectionAsync(ctx, caseId, null, "Pass",
            "recorded before criteria", created.Value.TemplateId, revision.Value.RevisionNumber);
        Assert.True(inspection.IsSuccess, inspection.Error?.ToString());

        // Q-05: readiness must not claim final-inspection: Pass for an incomplete plan.
        var release = sp.GetRequiredService<QualityReleaseService>();
        var incomplete = await release.EvaluateAsync(ctx, caseId);
        Assert.True(incomplete.IsSuccess, incomplete.Error?.ToString());
        Assert.Equal("Blocked", incomplete.Value.Decision);
        var finalCheck = incomplete.Value.Checks.Single(c => c.Key == "final-inspection");
        Assert.Equal("Blocked", finalCheck.Status);
        Assert.Contains(finalCheck.Details, d => d.Contains("margins"));
        Assert.Equal("conflict", (await release.RequestAsync(ctx, caseId, null)).Error!.Code);

        var review = sp.GetRequiredService<InspectionReviewService>();
        Assert.Equal("validation",
            (await review.ReviewAsync(ctx, inspection.Value.InspectionId, "Approve", "checked")).Error!.Code);

        // Recording the criterion re-evaluates the same readiness request.
        var observations = sp.GetRequiredService<QualityObservationService>();
        Assert.True((await observations.AddAsync(ctx, caseId, inspection.Value.InspectionId,
            "margins", "continuous", null, null, "Pass", null)).IsSuccess);
        var complete = await release.EvaluateAsync(ctx, caseId);
        Assert.True(complete.IsSuccess);
        Assert.Contains(complete.Value.Checks, c => c.Key == "final-inspection" && c.Status == "Pass");
        Assert.Contains(complete.Value.Checks, c => c.Key == "inspection-review" && c.Status == "Blocked");
        Assert.True((await review.ReviewAsync(ctx, inspection.Value.InspectionId, "Approve", "checked")).IsSuccess);
        var ready = await release.EvaluateAsync(ctx, caseId);
        Assert.True(ready.IsSuccess);
        Assert.Equal("ReadyWithWarnings", ready.Value.Decision);
    }

    [Fact]
    public async Task Missing_Design_Approval_Blocks_Readiness_And_Refuses_A_Decision()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "qr11", "qr11@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Quality Release Eleven");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "R11", approvedDesign: false);
        var inspectionId = await RecordInspectionAsync(root, ctx, caseId, "Pass", "final conformity check");

        using var scope = root.CreateScope();
        var review = scope.ServiceProvider.GetRequiredService<InspectionReviewService>();
        Assert.True((await review.ReviewAsync(ctx, inspectionId, "Approve", "approved")).IsSuccess);
        var release = scope.ServiceProvider.GetRequiredService<QualityReleaseService>();

        var readiness = await release.EvaluateAsync(ctx, caseId);
        Assert.True(readiness.IsSuccess, readiness.Error?.ToString());
        Assert.Equal("Blocked", readiness.Value.Decision);
        Assert.Contains(readiness.Value.Checks, c => c.Key == "design-approval"
            && c.Status == "Blocked");
        Assert.Equal("conflict", (await release.RequestAsync(ctx, caseId, null)).Error!.Code);

        // A pending release that predates the gate cannot be approved either.
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var pending = new QualityRelease
        {
            ReleaseId = Guid.NewGuid(), OrgId = orgId, CaseId = caseId,
            Status = QualityReleaseStatus.Pending, RequestedByMembershipId = ctx.MembershipId,
            RequestedAtUtc = DateTimeOffset.UtcNow, RequestSnapshotJson = "[]"
        };
        db.QualityReleases.Add(pending);
        await db.SaveChangesAsync();
        Assert.Equal("conflict",
            (await release.DecideAsync(ctx, pending.ReleaseId, "Approve", "release")).Error!.Code);
    }

    [Fact]
    public async Task Review_And_Release_Are_Tenant_And_Permission_Scoped()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "qr5a", "qr5a@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Quality Tenant A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var caseA = await CreateAcceptedCaseAsync(root, ctxA, "R5A");
        var inspectionA = await RecordInspectionAsync(root, ctxA, caseA, "Pass", "tenant A final");

        var userB = await SignupAsync(root, mail, "qr5b", "qr5b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Quality Tenant B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using var scopeB = root.CreateScope();
        var reviewB = scopeB.ServiceProvider.GetRequiredService<InspectionReviewService>();
        var releaseB = scopeB.ServiceProvider.GetRequiredService<QualityReleaseService>();
        Assert.Equal("not-found", (await reviewB.ReviewAsync(ctxB, inspectionA, "Approve", "x")).Error!.Code);
        Assert.Equal("not-found", (await releaseB.EvaluateAsync(ctxB, caseA)).Error!.Code);

        var readOnly = new MembershipContext(ctxA.UserId, ctxA.MembershipId, ctxA.OrgId,
            ctxA.BranchId, false, ["quality.read"], ctxA.TokenVersion);
        using var scopeA = root.CreateScope();
        var reviewA = scopeA.ServiceProvider.GetRequiredService<InspectionReviewService>();
        var releaseA = scopeA.ServiceProvider.GetRequiredService<QualityReleaseService>();
        Assert.Equal("forbidden", (await reviewA.ReviewAsync(readOnly, inspectionA, "Approve", "x")).Error!.Code);
        Assert.Equal("forbidden", (await releaseA.RequestAsync(readOnly, caseA, null)).Error!.Code);
        Assert.True((await releaseA.EvaluateAsync(readOnly, caseA)).IsSuccess);
    }
}
