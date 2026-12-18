// Module 07 acceptance: versioned plans/templates, typed decisions, evidence,
// qualified inspectors, NCR/rework/reinspection, holds, release gates, dispatch
// guard, analytics and Case 360 composition over real services/DB.

using System.Text;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AdvancedQualityPlanTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private sealed record Lab(ServiceProvider Root, TestMailBox Mail, Guid OrgId, MembershipContext Owner, Guid CaseId);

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
        Assert.True(result.IsSuccess, result.Error?.Message ?? result.Error?.Code);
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

    private static async Task<MembershipContext> InviteMemberAsync(ServiceProvider root, TestMailBox mail,
        MembershipContext owner, string suffix, string[] permissions)
    {
        var email = $"{suffix}-{Guid.NewGuid():N}@quality.test";
        var user = $"q{suffix}{Guid.NewGuid():N}"[..16];
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var role = await sp.GetRequiredService<RoleService>().CreateAsync(owner,
            $"Quality {suffix} {Guid.NewGuid():N}"[..30], permissions);
        Assert.True(role.IsSuccess, role.Error?.Message ?? role.Error?.Code);
        var invited = await sp.GetRequiredService<MembershipService>().InviteAsync(owner, email, [role.Value]);
        Assert.True(invited.IsSuccess, invited.Error?.Message ?? invited.Error?.Code);
        var accepted = await sp.GetRequiredService<MembershipService>()
            .AcceptAsync(mail.GetToken("invite", email), user, Pw);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message ?? accepted.Error?.Code);
        var account = await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user);
        Assert.NotNull(account);
        return await CtxAsync(root, account!.UserId, owner.OrgId);
    }

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"AQ Clinic {suffix}", null, null, null, "1 Quality Way", null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.Message);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"AQ-{suffix}", "Crown", "Crown", "unit", 50m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.Message);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"AQ-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.Message);
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var db = sp.GetRequiredService<OperationsDbContext>();
        db.DesignApprovals.Add(new DesignApproval
        {
            ApprovalId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = created.Value.CaseId,
            AssetId = Guid.NewGuid(), AssetVersion = 1, Decision = DesignDecisions.Approved,
            Reason = "Integration fixture approved design.", CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return created.Value.CaseId;
    }

    private static async Task<Lab> NewLabAsync(string suffix)
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, $"owner{suffix}{Guid.NewGuid():N}"[..16],
            $"owner-{suffix}-{Guid.NewGuid():N}@quality.test");
        var orgId = await CreateOrgAsync(root, userId, $"Advanced Quality Lab {suffix}");
        var owner = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, owner, suffix);
        return new Lab(root, mail, orgId, owner, caseId);
    }

    private static QualityTemplateSchema MeasurementSchema(string fieldCode = "margin") => new(
    [
        new QualityTemplateSection("dimensional", "Dimensional inspection", null, 0,
        [
            new QualityTemplateField("id-" + fieldCode, fieldCode, "Margin fit", QualityFieldTypes.NumericMeasurement,
                Required: true, Unit: "mm", Target: 10m, Tolerance: 0.05m, Precision: 3,
                Criticality: QualityCriticalities.Major, FailureCategory: QualityFailureCategories.DimensionalDeviation,
                EvidenceRule: QualityEvidenceRules.Always)
        ])
    ]);

    private static async Task<QualityStageView> CreateStageAsync(ServiceProvider root, MembershipContext ctx,
        string code, Guid? requiredSkillId = null)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<QualityPlanCatalogService>();
        var result = await service.CreateStageAsync(ctx, new QualityStageInput(
            Code: code, Name: "Stage " + code, Description: null, Sequence: 1,
            ProductCategory: null, ProcessKey: null, IsMandatory: true, RequiresApproval: false,
            GateBehavior: QualityStageGateBehaviors.BeforeRelease, RequiredSkillId: requiredSkillId,
            MinProficiencyOrdinal: requiredSkillId.HasValue ? 2 : null, RequiredCertificationTypeId: null,
            RequiredPermission: null, IsActive: true, PrerequisiteStageIds: null, ExpectedRowVersion: null));
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value;
    }

    private static async Task<InspectionTemplateView> PublishTemplateAsync(ServiceProvider root, MembershipContext ctx,
        string code, QualityTemplateSchema schema)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<QualityPlanTemplateService>();
        var created = await service.CreateAsync(ctx, new CreateInspectionTemplateRequest(
            code, "Template " + code, "Typed inspection template", "Dimensional", schema, "Initial"));
        Assert.True(created.IsSuccess, created.Error?.Message);
        var submitted = await service.SubmitAsync(ctx, created.Value.TemplateId);
        Assert.True(submitted.IsSuccess, submitted.Error?.Message);
        var approved = await service.ApproveAsync(ctx, created.Value.TemplateId);
        Assert.True(approved.IsSuccess, approved.Error?.Message);
        var published = await service.PublishAsync(ctx, created.Value.TemplateId);
        Assert.True(published.IsSuccess, published.Error?.Message);
        var fetched = await service.GetAsync(ctx, created.Value.TemplateId);
        Assert.True(fetched.IsSuccess);
        return fetched.Value;
    }

    private static async Task<QualityPlanView> PublishPlanAsync(ServiceProvider root, MembershipContext ctx,
        string code, Guid templateVersionId, string stageCode = "FINAL",
        IReadOnlyList<QualityPlanRuleInput>? rules = null, bool allowConditional = false, int priority = 10)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<QualityPlanService>();
        var definition = new QualityPlanDefinitionInput(priority, true, allowConditional, null, null,
            "Initial", [new QualityPlanStageBindingInput(stageCode, templateVersionId, true, false,
                QualityStageGateBehaviors.BeforeRelease)],
            rules ?? [new QualityPlanRuleInput(QualityPlanRuleKinds.ProductCategory, "Crown", null)]);
        var created = await service.CreateAsync(ctx, new CreateQualityPlanRequest(code, "Plan " + code,
            "Advanced plan", null, definition));
        Assert.True(created.IsSuccess, created.Error?.Message);
        var submitted = await service.SubmitAsync(ctx, created.Value.PlanId);
        Assert.True(submitted.IsSuccess, submitted.Error?.Message);
        var approved = await service.ApproveAsync(ctx, created.Value.PlanId);
        Assert.True(approved.IsSuccess, approved.Error?.Message);
        var published = await service.PublishAsync(ctx, created.Value.PlanId);
        Assert.True(published.IsSuccess, published.Error?.Message);
        var fetched = await service.GetPlanAsync(ctx, created.Value.PlanId);
        Assert.True(fetched.IsSuccess);
        return fetched.Value;
    }

    private static async Task<PlanInspectionDetailView> GenerateAndGetInspectionAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, string stageCode = "FINAL")
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<QualityPlanInspectionService>();
        var generated = await service.GenerateFromApplicabilityAsync(ctx, new GeneratePlanInspectionsRequest(caseId));
        Assert.True(generated.IsSuccess, generated.Error?.Message);
        var item = generated.Value.Inspections.Single(i => i.StageCode == stageCode);
        var detail = await service.GetAsync(ctx, item.InspectionId);
        Assert.True(detail.IsSuccess, detail.Error?.Message);
        return detail.Value;
    }

    private static async Task<PlanInspectionDetailView> RefreshInspectionAsync(ServiceProvider root,
        MembershipContext ctx, Guid inspectionId)
    {
        using var scope = root.CreateScope();
        var detail = await scope.ServiceProvider.GetRequiredService<QualityPlanInspectionService>()
            .GetAsync(ctx, inspectionId);
        Assert.True(detail.IsSuccess, detail.Error?.Message);
        return detail.Value;
    }

    private static Stream Pdf(string text)
    {
        var bytes = Encoding.UTF8.GetBytes("%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\n" + text + "\n%%EOF");
        return new MemoryStream(bytes);
    }

    private static JsonElement Value(string value, string? unit = null) =>
        unit is null
            ? JsonSerializer.SerializeToElement(value)
            : JsonSerializer.SerializeToElement(new { value, unit });

    [Fact]
    public async Task Template_and_plan_lifecycle_enforces_independent_approval_immutability_and_rowversion()
    {
        var lab = await NewLabAsync("life");
        var creator = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "creator",
            ["quality.read", "quality.plans.manage"]);
        var approver = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "approver",
            ["quality.read", "quality.plans.manage", "quality.plans.approve"]);
        await CreateStageAsync(lab.Root, lab.Owner, "FINAL");

        Guid templateId;
        Guid templateVersionId;
        using (var scope = lab.Root.CreateScope())
        {
            var templates = scope.ServiceProvider.GetRequiredService<QualityPlanTemplateService>();
            var draft = await templates.CreateAsync(creator, new CreateInspectionTemplateRequest(
                "DIM-1", "Dimension check", null, "Dimensional", MeasurementSchema(), "Initial"));
            Assert.True(draft.IsSuccess, draft.Error?.Message);
            templateId = draft.Value.TemplateId;
            templateVersionId = draft.Value.CurrentVersion!.TemplateVersionId;

            var selfApprove = await templates.SubmitAsync(creator, templateId);
            Assert.True(selfApprove.IsSuccess);
            // Creator cannot approve their own non-owner submission.
            var forbidden = await templates.ApproveAsync(creator, templateId);
            Assert.True(forbidden.IsFailure);
            Assert.Equal("forbidden", forbidden.Error!.Code);

            Assert.True((await templates.ApproveAsync(approver, templateId)).IsSuccess);
            Assert.True((await templates.PublishAsync(approver, templateId)).IsSuccess);
            var immutable = await templates.UpdateDraftAsync(creator, templateId, new UpdateInspectionTemplateDraftRequest(
                "Dimension check", null, null, MeasurementSchema(), "edit", draft.Value.RowVersion));
            Assert.True(immutable.IsFailure);
            Assert.Equal("conflict", immutable.Error!.Code);
            var versions = await templates.ListVersionsAsync(creator, templateId);
            Assert.Equal(QualityInspectionTemplateStatuses.Published, versions.Value.Single().Status);
            templateVersionId = versions.Value.Single().TemplateVersionId;
        }

        Guid planId;
        Guid firstVersionId;
        using (var scope = lab.Root.CreateScope())
        {
            var plans = scope.ServiceProvider.GetRequiredService<QualityPlanService>();
            var definition = new QualityPlanDefinitionInput(10, true, false, null, null, "Initial",
                [new QualityPlanStageBindingInput("FINAL", templateVersionId, true, false,
                    QualityStageGateBehaviors.BeforeRelease)],
                [new QualityPlanRuleInput(QualityPlanRuleKinds.ProductCategory, "Crown", null)]);
            var created = await plans.CreateAsync(creator, new CreateQualityPlanRequest(
                "PLAN-1", "Crown plan", null, null, definition));
            Assert.True(created.IsSuccess, created.Error?.Message);
            planId = created.Value.PlanId;
            firstVersionId = created.Value.CurrentVersionId!.Value;
            Assert.True((await plans.SubmitAsync(creator, planId)).IsSuccess);
            var selfApprove = await plans.ApproveAsync(creator, planId);
            Assert.True(selfApprove.IsFailure);
            Assert.Equal("forbidden", selfApprove.Error!.Code);
            Assert.True((await plans.ApproveAsync(approver, planId)).IsSuccess);
            Assert.True((await plans.PublishAsync(approver, planId)).IsSuccess);

            var updatePublished = await plans.UpdateDraftAsync(creator, planId, new UpdateQualityPlanDraftRequest(
                definition, created.Value.RowVersion));
            Assert.True(updatePublished.IsFailure);
            Assert.Equal("conflict", updatePublished.Error!.Code);

            var next = await plans.CreateVersionAsync(creator, planId, null);
            Assert.True(next.IsSuccess, next.Error?.Message);
            var nextVersionId = next.Value.CurrentVersionId!.Value;
            Assert.NotEqual(firstVersionId, nextVersionId);
            var wrongRowVersion = await plans.UpdateDraftAsync(creator, planId,
                new UpdateQualityPlanDraftRequest(definition, "AAAA"));
            Assert.True(wrongRowVersion.IsFailure);
            Assert.Equal("conflict", wrongRowVersion.Error!.Code);
            var updated = await plans.UpdateDraftAsync(creator, planId,
                new UpdateQualityPlanDraftRequest(definition, next.Value.RowVersion));
            Assert.True(updated.IsSuccess, updated.Error?.Message);
            Assert.True((await plans.SubmitAsync(creator, planId)).IsSuccess);
            Assert.True((await plans.ApproveAsync(approver, planId)).IsSuccess);
            Assert.True((await plans.PublishAsync(approver, planId)).IsSuccess);
            var versions = await plans.ListVersionsAsync(approver, planId);
            Assert.True(versions.IsSuccess);
            Assert.Equal(2, versions.Value.Count);
            Assert.Contains(versions.Value, v => v.PlanVersionId == firstVersionId && v.Status == QualityPlanStatuses.Superseded);
            Assert.Contains(versions.Value, v => v.Status == QualityPlanStatuses.Published);
        }
    }

    [Fact]
    public async Task Applicability_distinguishes_missing_plans_conflicts_and_supports_conditional_acceptance()
    {
        var lab = await NewLabAsync("cond");
        await CreateStageAsync(lab.Root, lab.Owner, "FINISH");
        using (var scope = lab.Root.CreateScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<QualityPlanCatalogService>();
            var settings = await catalog.UpdateSettingsAsync(lab.Owner,
                new QualityProgramSettingsInput(true, true, null));
            Assert.True(settings.IsSuccess, settings.Error?.Message);
            var missing = await scope.ServiceProvider.GetRequiredService<QualityPlanService>()
                .EvaluateApplicabilityAsync(lab.Owner, lab.CaseId);
            Assert.True(missing.IsSuccess);
            Assert.Equal(ApplicabilityDecisions.MissingPlan, missing.Value.Decision);
        }

        var finishSchema = new QualityTemplateSchema(
        [
            new QualityTemplateSection("finish", "Finish inspection", null, 0,
            [
                new QualityTemplateField("id-finish", "finish", "Surface finish", QualityFieldTypes.PassFail,
                    Required: true, Criticality: QualityCriticalities.Major,
                    FailureCategory: QualityFailureCategories.SurfaceDefect, AllowConditional: true)
            ])
        ]);
        InspectionTemplateView template;
        using (var scope = lab.Root.CreateScope()) template = await PublishTemplateAsync(lab.Root, lab.Owner, "FINISH-T", finishSchema);
        var plan = await PublishPlanAsync(lab.Root, lab.Owner, "FINISH-P", template.CurrentVersion!.TemplateVersionId,
            "FINISH", allowConditional: true);
        // A second plan binding the same stage to a different template version conflicts deterministically.
        var otherSchema = new QualityTemplateSchema(
        [
            new QualityTemplateSection("finish", "Other finish", null, 0,
            [
                new QualityTemplateField("id-finish2", "finish2", "Glaze", QualityFieldTypes.PassFail,
                    Required: true, Criticality: QualityCriticalities.Major)
            ])
        ]);
        var otherTemplate = await PublishTemplateAsync(lab.Root, lab.Owner, "FINISH-T2", otherSchema);
        var conflictPlan = await PublishPlanAsync(lab.Root, lab.Owner, "FINISH-P2", otherTemplate.CurrentVersion!.TemplateVersionId,
            "FINISH", rules: [new QualityPlanRuleInput(QualityPlanRuleKinds.Material, "Zirconia", null)], priority: 20);
        using (var scope = lab.Root.CreateScope())
        {
            var apply = await scope.ServiceProvider.GetRequiredService<QualityPlanService>()
                .EvaluateApplicabilityAsync(lab.Owner, lab.CaseId);
            Assert.True(apply.IsSuccess);
            Assert.Equal(ApplicabilityDecisions.Conflict, apply.Value.Decision);
            Assert.NotEmpty(apply.Value.Conflicts);
            // Archive conflicting plan so the primary plan applies for execution.
            var archive = await scope.ServiceProvider.GetRequiredService<QualityPlanService>()
                .ArchiveAsync(lab.Owner, conflictPlan.PlanId);
            Assert.True(archive.IsSuccess, archive.Error?.Message);
        }
        Assert.False(string.IsNullOrWhiteSpace(plan.CurrentVersionId?.ToString()));

        var approver = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "release", ["quality.read", "quality.release"]);
        var inspection = await GenerateAndGetInspectionAsync(lab.Root, lab.Owner, lab.CaseId, "FINISH");
        Guid inspectionId = inspection.Summary.InspectionId;
        using (var scope = lab.Root.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<QualityPlanInspectionService>();
            var current = await RefreshInspectionAsync(lab.Root, lab.Owner, inspectionId);
            Assert.True((await service.AssignAsync(lab.Owner, inspectionId,
                new AssignPlanInspectionRequest(lab.Owner.MembershipId, null, null, current.Summary.RowVersion))).IsSuccess);
            current = await RefreshInspectionAsync(lab.Root, lab.Owner, inspectionId);
            Assert.True((await service.StartAsync(lab.Owner, inspectionId)).IsSuccess);
            current = await RefreshInspectionAsync(lab.Root, lab.Owner, inspectionId);
            var submitted = await service.SubmitAsync(lab.Owner, inspectionId, new SubmitPlanInspectionRequest(
                new Dictionary<string, JsonElement> { ["finish"] = Value("Fail") }, "finish fail",
                current.Summary.RowVersion));
            Assert.True(submitted.IsSuccess, submitted.Error?.Message);
            Assert.Equal(QualityInspectionStatuses.Failed, submitted.Value.Summary.Status);
            Assert.NotNull(submitted.Value.ActiveHold);
        }

        using (var scope = lab.Root.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<QualityPlanInspectionService>();
            var current = await RefreshInspectionAsync(lab.Root, lab.Owner, inspectionId);
            var accepted = await service.ConditionalAcceptAsync(approver, inspectionId, new ConditionalAcceptRequest(
                "Surface finish deviation is cosmetic and accepted with restriction",
                "Do not deliver to anterior zone without polishing", DateTimeOffset.UtcNow.AddDays(7),
                current.Summary.RowVersion));
            Assert.True(accepted.IsSuccess, accepted.Error?.Message);
            Assert.Equal(QualityInspectionStatuses.ConditionallyAccepted, accepted.Value.Summary.Status);
            Assert.NotNull(accepted.Value.Decision);
            var history = await service.GetHistoryAsync(lab.Owner, inspectionId);
            Assert.True(history.IsSuccess);
            Assert.NotEmpty(history.Value.Assignments);
            Assert.All(history.Value.Nonconformances, n => Assert.Equal(QualityPlanNonconformanceStatuses.Closed, n.Status));
        }
        using (var scope = lab.Root.CreateScope())
        {
            var release = scope.ServiceProvider.GetRequiredService<QualityReleaseService>();
            var readiness = await release.EvaluateAsync(lab.Owner, lab.CaseId);
            Assert.True(readiness.IsSuccess, readiness.Error?.Message);
            Assert.Contains(readiness.Value.Checks, c => c.Key == "quality-plan-inspections" && c.Status == ReleaseCheckStatus.Pass);
        }
    }

    [Fact]
    public async Task Failed_inspection_creates_ncr_hold_rework_reinspection_and_gates_release_and_dispatch()
    {
        var lab = await NewLabAsync("flow");
        await CreateStageAsync(lab.Root, lab.Owner, "FINAL");
        var template = await PublishTemplateAsync(lab.Root, lab.Owner, "DIM-T", MeasurementSchema());
        await PublishPlanAsync(lab.Root, lab.Owner, "DIM-P", template.CurrentVersion!.TemplateVersionId);

        var inspection = await GenerateAndGetInspectionAsync(lab.Root, lab.Owner, lab.CaseId);
        var inspectionId = inspection.Summary.InspectionId;
        string originalRowVersion;
        using (var scope = lab.Root.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<QualityPlanInspectionService>();
            var assigned = await service.AssignAsync(lab.Owner, inspectionId,
                new AssignPlanInspectionRequest(lab.Owner.MembershipId, "Assign owner", null,
                    inspection.Summary.RowVersion));
            Assert.True(assigned.IsSuccess, assigned.Error?.Message);
            await using var pdf = Pdf("measurement evidence fail");
            var evidence = await service.UploadEvidenceAsync(lab.Owner, inspectionId, "margin", "Fail measurement",
                "measure-fail.pdf", "application/pdf", pdf);
            Assert.True(evidence.IsSuccess, evidence.Error?.Message);
            var download = await service.DownloadEvidenceAsync(lab.Owner, evidence.Value.EvidenceId);
            Assert.True(download.IsSuccess, download.Error?.Message);
            Assert.Equal("application/pdf", download.Value.ContentType);
            var current = await RefreshInspectionAsync(lab.Root, lab.Owner, inspectionId);
            var submitted = await service.SubmitAsync(lab.Owner, inspectionId, new SubmitPlanInspectionRequest(
                new Dictionary<string, JsonElement> { ["margin"] = Value("1.1", "cm") }, "out of tolerance",
                current.Summary.RowVersion));
            Assert.True(submitted.IsSuccess, submitted.Error?.Message);
            Assert.Equal(QualityInspectionStatuses.Failed, submitted.Value.Summary.Status);
            Assert.Equal(QualityInspectionDecisions.Fail, submitted.Value.Summary.DecisionOutcome);
            var ncr = Assert.Single(submitted.Value.Nonconformances);
            Assert.Equal(QualityPlanNonconformanceStatuses.Open, ncr.Status);
            Assert.NotNull(submitted.Value.ActiveHold);
            Assert.NotNull(submitted.Value.ActiveHold!.LegacyHoldId);
            originalRowVersion = submitted.Value.Summary.RowVersion;

            var duplicate = await service.SubmitAsync(lab.Owner, inspectionId, new SubmitPlanInspectionRequest(
                new Dictionary<string, JsonElement> { ["margin"] = Value("10", "mm") }, "duplicate",
                originalRowVersion));
            Assert.True(duplicate.IsFailure);
            Assert.Equal("conflict", duplicate.Error!.Code);
        }

        using (var scope = lab.Root.CreateScope())
        {
            var release = scope.ServiceProvider.GetRequiredService<QualityReleaseService>();
            var readiness = await release.EvaluateAsync(lab.Owner, lab.CaseId);
            Assert.True(readiness.IsSuccess);
            Assert.Equal(ReleaseDecision.Blocked, readiness.Value.Decision);
            Assert.Contains(readiness.Value.Checks, c => c.Key == "quality-plan-inspections" && c.Status == ReleaseCheckStatus.Blocked);
            Assert.Contains(readiness.Value.Checks, c => c.Key == "quality-plan-nonconformances" && c.Status == ReleaseCheckStatus.Blocked);
            Assert.Contains(readiness.Value.Checks, c => c.Key == "quality-plan-holds" && c.Status == ReleaseCheckStatus.Blocked);
            Assert.Contains(readiness.Value.Checks, c => c.Key == "quality-holds" && c.Status == ReleaseCheckStatus.Blocked);
        }

        Guid ncrId;
        Guid holdId;
        Guid legacyHoldId;
        using (var scope = lab.Root.CreateScope())
        {
            var detail = await RefreshInspectionAsync(lab.Root, lab.Owner, inspectionId);
            ncrId = Assert.Single(detail.Nonconformances).NcrId;
            holdId = detail.ActiveHold!.HoldId;
            legacyHoldId = detail.ActiveHold.LegacyHoldId!.Value;
            var ncrs = scope.ServiceProvider.GetRequiredService<QualityPlanNonconformanceService>();
            var currentNcr = (await ncrs.GetAsync(lab.Owner, ncrId)).Value;
            var disposition = await ncrs.DispositionAsync(lab.Owner, ncrId,
                new DispositionPlanNonconformanceRequest(QualityPlanDispositions.Rework, "Polish margin", null,
                    currentNcr.RowVersion));
            Assert.True(disposition.IsSuccess, disposition.Error?.Message);
            Assert.Equal(QualityPlanNonconformanceStatuses.ReworkRequired, disposition.Value.Status);
            var rework = await ncrs.RequestReworkAsync(lab.Owner, ncrId, new RequestPlanReworkRequest(
                "Rework margin", "Refinish margin to tolerance", lab.Owner.MembershipId,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), null, "High", disposition.Value.RowVersion));
            Assert.True(rework.IsSuccess, rework.Error?.Message);
            Assert.NotNull(rework.Value.ReworkTaskId);
            var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var completed = await production.CompleteTaskAsync(lab.Owner, rework.Value.ReworkTaskId!.Value, "Rework done");
            Assert.True(completed.IsSuccess, completed.Error?.Message);
        }

        Guid reinspectionId;
        using (var scope = lab.Root.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<QualityPlanInspectionService>();
            var original = await RefreshInspectionAsync(lab.Root, lab.Owner, inspectionId);
            var reinspect = await service.ReinspectAsync(lab.Owner, inspectionId, new ReinspectRequest(
                lab.Owner.MembershipId, "High", null, "reinspect-1", original.Summary.RowVersion));
            Assert.True(reinspect.IsSuccess, reinspect.Error?.Message);
            reinspectionId = reinspect.Value.Summary.InspectionId;
            Assert.Equal(inspectionId, reinspect.Value.Summary.OriginalInspectionId);
            Assert.True((await service.AssignAsync(lab.Owner, reinspectionId,
                new AssignPlanInspectionRequest(lab.Owner.MembershipId, "Reinspect", null,
                    reinspect.Value.Summary.RowVersion))).IsSuccess);
            await using var pdf = Pdf("measurement evidence pass");
            Assert.True((await service.UploadEvidenceAsync(lab.Owner, reinspectionId, "margin",
                "Pass measurement", "measure-pass.pdf", "application/pdf", pdf)).IsSuccess);
            var current = await RefreshInspectionAsync(lab.Root, lab.Owner, reinspectionId);
            var submitted = await service.SubmitAsync(lab.Owner, reinspectionId, new SubmitPlanInspectionRequest(
                new Dictionary<string, JsonElement> { ["margin"] = Value("10.01", "mm") }, "within tolerance",
                current.Summary.RowVersion));
            Assert.True(submitted.IsSuccess, submitted.Error?.Message);
            Assert.Equal(QualityInspectionStatuses.Passed, submitted.Value.Summary.Status);
        }

        using (var scope = lab.Root.CreateScope())
        {
            var ncrs = scope.ServiceProvider.GetRequiredService<QualityPlanNonconformanceService>();
            var currentNcr = (await ncrs.GetAsync(lab.Owner, ncrId)).Value;
            Assert.Equal(reinspectionId, currentNcr.ReinspectionId);
            var closed = await ncrs.CloseAsync(lab.Owner, ncrId,
                new ClosePlanNonconformanceRequest("Rework completed and reinspection passed", currentNcr.RowVersion));
            Assert.True(closed.IsSuccess, closed.Error?.Message);
            Assert.Equal(QualityPlanNonconformanceStatuses.Closed, closed.Value.Status);

            var holds = scope.ServiceProvider.GetRequiredService<QualityPlanHoldService>();
            var hold = (await holds.GetAsync(lab.Owner, holdId)).Value;
            var released = await holds.ReleaseAsync(lab.Owner, holdId,
                new PlanHoldDecisionRequest("Reinspection passed", hold.RowVersion));
            Assert.True(released.IsSuccess, released.Error?.Message);
            Assert.Equal(QualityPlanHoldStatuses.Released, released.Value.Status);
            var legacy = await scope.ServiceProvider.GetRequiredService<IQualityHoldStore>().GetAsync(legacyHoldId);
            Assert.NotNull(legacy);
            Assert.Equal(QualityHoldStatus.Released, legacy!.Status);
        }

        using (var scope = lab.Root.CreateScope())
        {
            var cases = scope.ServiceProvider.GetRequiredService<CaseService>();
            var completedCase = await cases.CompleteAsync(lab.Owner, lab.CaseId);
            Assert.True(completedCase.IsSuccess, completedCase.Error?.Message);
            var release = scope.ServiceProvider.GetRequiredService<QualityReleaseService>();
            var readiness = await release.EvaluateAsync(lab.Owner, lab.CaseId);
            Assert.True(readiness.IsSuccess, readiness.Error?.Message);
            Assert.Equal(ReleaseDecision.Ready, readiness.Value.Decision);
            var requested = await release.RequestAsync(lab.Owner, lab.CaseId, "All plan gates passed");
            Assert.True(requested.IsSuccess, requested.Error?.Message);
            var approved = await release.DecideAsync(lab.Owner, requested.Value.ReleaseId, "Approve", "Release approved");
            Assert.True(approved.IsSuccess, approved.Error?.Message);
            Assert.Equal(QualityReleaseStatus.Approved.ToString(), approved.Value.Status);
            var queue = await release.ListQueueAsync(lab.Owner, "Approved", lab.CaseId, 1, 10);
            Assert.True(queue.IsSuccess);
            Assert.Contains(queue.Value.Items, i => i.ReleaseId == requested.Value.ReleaseId &&
                i.RequestChecks.Any(c => c.Key == "quality-plan-inspections"));
        }

        // Direct dispatch must re-check live plan gates even after an approved release exists.
        Guid manualHoldId;
        using (var scope = lab.Root.CreateScope())
        {
            var holds = scope.ServiceProvider.GetRequiredService<QualityPlanHoldService>();
            var hold = await holds.CreateAsync(lab.Owner, new CreatePlanHoldRequest(
                lab.CaseId, null, null, "Case", lab.CaseId, "Complaint investigation hold",
                "Resolve complaint before dispatch", null));
            Assert.True(hold.IsSuccess, hold.Error?.Message);
            manualHoldId = hold.Value.HoldId;
            var shipment = scope.ServiceProvider.GetRequiredService<ShipmentService>();
            var blocked = await shipment.CreateDraftAsync(lab.Owner, lab.CaseId);
            Assert.True(blocked.IsFailure);
            Assert.Equal("conflict", blocked.Error!.Code);
            Assert.Contains("Quality plan gate blocks dispatch", blocked.Error.Message);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var holds = scope.ServiceProvider.GetRequiredService<QualityPlanHoldService>();
            var hold = (await holds.GetAsync(lab.Owner, manualHoldId)).Value;
            var released = await holds.ReleaseAsync(lab.Owner, manualHoldId,
                new PlanHoldDecisionRequest("Complaint resolved", hold.RowVersion));
            Assert.True(released.IsSuccess, released.Error?.Message);
            var shipment = scope.ServiceProvider.GetRequiredService<ShipmentService>();
            var draft = await shipment.CreateDraftAsync(lab.Owner, lab.CaseId);
            Assert.True(draft.IsSuccess, draft.Error?.Message);
            Assert.Equal("Draft", draft.Value.Status);
        }

        using (var scope = lab.Root.CreateScope())
        {
            var analytics = scope.ServiceProvider.GetRequiredService<QualityPlanAnalyticsService>();
            var overview = await analytics.GetAnalyticsAsync(lab.Owner, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            Assert.True(overview.IsSuccess, overview.Error?.Message);
            Assert.Contains(overview.Value.Metrics, m => m.Code == "total-inspections" && m.Value >= 2);
            Assert.Contains(overview.Value.MeasurementStatistics, m => m.FieldCode == "margin" && m.SampleCount == 2);
            var center = await analytics.GetCommandCenterAsync(lab.Owner);
            Assert.True(center.IsSuccess, center.Error?.Message);
            Assert.True(center.Value.TotalPlans >= 1);
        }
    }

    [Fact]
    public async Task Inspector_qualification_rejection_and_staff_case_workspace_quality_summary_do_not_leak_to_portal()
    {
        var lab = await NewLabAsync("qual");
        var skillId = Guid.NewGuid();
        await CreateStageAsync(lab.Root, lab.Owner, "SKILLED", skillId);
        var template = await PublishTemplateAsync(lab.Root, lab.Owner, "SKILL-T", MeasurementSchema());
        await PublishPlanAsync(lab.Root, lab.Owner, "SKILL-P", template.CurrentVersion!.TemplateVersionId,
            "SKILLED");

        var inspection = await GenerateAndGetInspectionAsync(lab.Root, lab.Owner, lab.CaseId, "SKILLED");
        using (var scope = lab.Root.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<QualityPlanInspectionService>();
            var assign = await service.AssignAsync(lab.Owner, inspection.Summary.InspectionId,
                new AssignPlanInspectionRequest(lab.Owner.MembershipId, "Should fail qualification",
                    null, inspection.Summary.RowVersion));
            Assert.True(assign.IsFailure);
            Assert.Equal("forbidden", assign.Error!.Code);
            Assert.Contains("skill", assign.Error.Message, StringComparison.OrdinalIgnoreCase);
        }

        // A staff Case 360 includes advanced plan rows; a clinic portal workspace keeps quality Denied.
        using (var scope = lab.Root.CreateScope())
        {
            using var tenant = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Tenancy.ITenantScope>()
                .BeginScope(lab.Owner.OrgId);
            var workspace = scope.ServiceProvider.GetRequiredService<CaseWorkspaceService>();
            var staff = await workspace.GetStaffWorkspaceAsync(lab.Owner, lab.CaseId, "en");
            Assert.True(staff.IsSuccess, staff.Error?.Message);
            Assert.NotNull(staff.Value.Quality.Data);
            Assert.Contains(staff.Value.Quality.Data!.PlanStages ?? [], s => s.StageCode == "SKILLED");
        }
        using (var scope = lab.Root.CreateScope())
        {
            var workspace = scope.ServiceProvider.GetRequiredService<CaseWorkspaceService>();
            var portal = await workspace.GetPortalWorkspaceAsync(lab.Owner, lab.CaseId, "en");
            Assert.True(portal.IsFailure);
            Assert.True(portal.Error!.Code is "forbidden" or "not_found");
        }
    }
}
