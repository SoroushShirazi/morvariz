// Module 06: Workforce & Skills Management integration scenarios (real
// services + SQL Server test DB). Covers declaration -> evidence -> assessment
// -> verification -> eligibility, insufficient proficiency, certification
// expiry/revalidation/notifications, availability revalidation without silent
// schedule rewrite, coverage gaps + development plans, separation of duties and
// legacy unverified data handling.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Scheduling;
using DentalLab.Application.Tenancy;
using DentalLab.Application.Workforce;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class WorkforceManagementTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private sealed record Lab(
        ServiceProvider Root, Guid OrgId, MembershipContext Owner, Guid CellId,
        Guid SkillId, Guid SkillCadId, Guid CertTypeId, IReadOnlyList<WorkforceWorkcellRefView> Cells);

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
        var org = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(org.IsSuccess, org.Error?.ToString());
        return org.Value;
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

    private static async Task<(Guid MembershipId, MembershipContext Ctx)> InviteMemberAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext owner, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var memberRole = (await sp.GetRequiredService<RoleService>().ListAsync(owner))
            .Value.Single(r => r.Name == "Member").RoleId;
        var invited = await sp.GetRequiredService<MembershipService>().InviteAsync(owner, email, [memberRole]);
        Assert.True(invited.IsSuccess, invited.Error?.ToString());
        var accepted = await sp.GetRequiredService<MembershipService>().AcceptAsync(mail.GetToken("invite", email), user, Pw);
        Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user))!.UserId;
        var ctx = await CtxAsync(root, memberUser, owner.OrgId);
        return (ctx.MembershipId, ctx);
    }

    private static T Ok<T>(Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void FailCode<T>(Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<Lab> SetupLabAsync(string name, bool withCalendar = true)
    {
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, $"wfowner{Guid.NewGuid():N}"[..16], $"wfowner{Guid.NewGuid():N}"[..12] + "@wf.test");
        var orgId = await CreateOrgAsync(root, userId, name);
        var owner = await CtxAsync(root, userId, orgId);
        if (withCalendar)
        {
            using var scope = root.CreateScope();
            var setup = scope.ServiceProvider.GetRequiredService<ProductionPlanningSetupService>();
            var shifts = Enumerable.Range(0, 7).Select(d => new CalendarShiftInput(d, 0, 1440, null, null)).ToList();
            var cal = await setup.UpsertCalendarAsync(owner, null, new CalendarUpsertInput(
                null, CalendarScopeKinds.Organization, null, "24x7 UTC", "UTC", true, shifts, []));
            Assert.True(cal.IsSuccess, cal.Error?.ToString());
        }
        Guid cellId = Guid.NewGuid();
        Guid skillId, skillCadId, certTypeId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<OperationsDbContext>();
            db.Workcells.Add(new Workcell
            {
                WorkcellId = cellId, OrgId = orgId, BranchId = null, Name = "Digital Cell", Code = "DIG",
                Category = "Digital", IsActive = true, CreatedByMembershipId = owner.MembershipId,
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
            var catalog = sp.GetRequiredService<WorkforceCatalogService>();
            skillId = Ok(await catalog.CreateSkillAsync(owner, new SkillCatalogCreateInput(
                "CAM Milling", "CAM", null, "Milling machine operation", null, "Practical", 365,
                null, null, null, "initial"))).SkillId;
            skillCadId = Ok(await catalog.CreateSkillAsync(owner, new SkillCatalogCreateInput(
                "CAD Design", "CAD", null, "CAD design", null, "Practical", null,
                null, null, null, "initial"))).SkillId;
            certTypeId = Ok(await sp.GetRequiredService<WorkforceCertificationService>().CreateTypeAsync(owner,
                new CertificationTypeInput("MILL-CERT", "Milling Safety Certificate", "Test Institute", null,
                    "Safety certification for milling equipment", "Safety", 12, "Annual renewal", true,
                    ["scan"], [skillId], true, null))).CertificationTypeId;
        }
        using (var scope = root.CreateScope())
        {
            var cells = Ok(await scope.ServiceProvider.GetRequiredService<TechnicianDirectoryService>().ListWorkcellsAsync(owner));
            return new Lab(root, orgId, owner, cellId, skillId, skillCadId, certTypeId, cells);
        }
    }

    private static async Task CreateProfileAndAssignAsync(Lab lab, Guid membershipId, string title = "Dental Technician")
    {
        using var scope = lab.Root.CreateScope();
        var dir = scope.ServiceProvider.GetRequiredService<TechnicianDirectoryService>();
        var created = await dir.CreateProfileAsync(lab.Owner, new TechnicianCreateProfileInput(
            membershipId, $"PRO-{membershipId.ToString("N")[..8]}", title, "Technician", null, lab.CellId,
            "Operational profile", null, null, null));
        Ok(created);
        Ok(await dir.AssignWorkcenterAsync(lab.Owner, membershipId, new TechnicianWorkcenterAssignInput(
            lab.CellId, true, null, "Primary work center")));
    }

    private static async Task<MemberCompetencyView> DeclareSubmitAsync(
        Lab lab, MembershipContext actorCtx, Guid membershipId, Guid skillId, int claimedLevel,
        string note = "Practical experience evidence")
    {
        using var scope = lab.Root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<WorkforceCompetencyService>();
        Ok(await svc.DeclareAsync(actorCtx, membershipId, skillId,
            new CompetencyDeclarationInput(claimedLevel, note, null)));
        var submitted = Ok(await svc.SubmitAsync(actorCtx, membershipId, skillId, null));
        return submitted.Competency;
    }

    private static async Task<CompetencyDetailView> ApproveSkillAsync(
        Lab lab, MembershipContext verifier, Guid membershipId, Guid skillId, int level,
        string note = "Assessed and verified", DateTimeOffset? expires = null, bool conditional = false)
    {
        using var scope = lab.Root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<WorkforceCompetencyService>();
        var detail = Ok(await svc.GetCompetencyAsync(lab.Owner, membershipId, skillId));
        return Ok(await svc.ApproveAsync(verifier, membershipId, skillId, new CompetencyApproveInput(
            level, null, expires ?? DateTimeOffset.UtcNow.AddDays(365), null, null, conditional, note,
            detail.Competency.RowVersion)));
    }

    private static async Task VerifySkillAsync(
        Lab lab, Guid membershipId, Guid skillId, int level, DateTimeOffset? expires = null, MembershipContext? actor = null)
    {
        actor ??= lab.Owner;
        await DeclareSubmitAsync(lab, actor, membershipId, skillId, level);
        await ApproveSkillAsync(lab, actor, membershipId, skillId, level, expires: expires);
    }

    private static async Task<TechnicianCertificationDetailView> CreateVerifyCertAsync(
        Lab lab, MembershipContext actor, Guid membershipId, Guid typeId, DateOnly expiry)
    {
        using var scope = lab.Root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<WorkforceCertificationService>();
        var created = Ok(await svc.CreateAsync(actor, new TechnicianCertificationCreateInput(
            membershipId, typeId, $"CERT-{Guid.NewGuid():N}"[..12], "Test Institute",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)), expiry, null, "submitted evidence")));
        var submitted = Ok(await svc.SubmitAsync(actor, created.CertificationId, new TechnicianCertificationSubmitInput("submitted")));
        return Ok(await svc.VerifyAsync(actor, created.CertificationId, new TechnicianCertificationVerifyInput(
            "Document review", null, null, null, null, null, "evidence verified", submitted.RowVersion)));
    }

    private static async Task<Guid> CreateRequirementAsync(
        Lab lab, string opKey, IReadOnlyList<Guid> skillIds, int minLevel, bool requireWorkcell,
        Guid? certTypeId = null, bool requireCert = false)
    {
        using var scope = lab.Root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<WorkforceCatalogService>();
        var created = Ok(await svc.CreateRequirementAsync(lab.Owner, new QualificationRequirementInput(
            $"Requirement {opKey}", opKey, null, null, null, null, QualificationRequirementModes.All,
            minLevel, true, requireCert, certTypeId, false, requireWorkcell, true, "Test requirement",
            skillIds.Select(s => new QualificationRequirementSkillInput(s, minLevel, true)).ToList(), null)));
        return created.RequirementId;
    }

    private static async Task<(Guid CaseId, Guid TaskId)> CreateAcceptedCaseWithTaskAsync(
        Lab lab, string title, string opKey, string opName, Guid skillId, int plannedMinutes)
    {
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>().CreateClinicAsync(lab.Owner,
            $"Clinic {Guid.NewGuid():N}"[..20], null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<CatalogService>().CreateItemAsync(lab.Owner,
            $"WF-{Guid.NewGuid():N}"[..12], "Crown", "Crown", "unit", 100m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(lab.Owner, clinic.Value, null, "WF-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(lab.Owner, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(lab.Owner, created.Value.CaseId)).IsSuccess);
        var task = Ok(await sp.GetRequiredService<ProductionService>().CreateTaskAsync(lab.Owner, created.Value.CaseId,
            new TaskInput(title, null, null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), skillId, "High")));
        using var dbScope = lab.Root.CreateScope();
        var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var now = DateTimeOffset.UtcNow;
        db.TaskPlanningDetails.Add(new TaskPlanningDetail
        {
            TaskId = task.TaskId, OrgId = lab.OrgId, CaseId = created.Value.CaseId,
            OperationKey = opKey, OperationName = opName, RequiredSkillId = skillId,
            RequiredWorkcellId = lab.CellId, PlannedMinutes = plannedMinutes,
            SetupMinutes = 0, CleanupMinutes = 0, CanInterrupt = false, RequiresTechnician = true,
            CreatedAtUtc = now, UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();
        return (created.Value.CaseId, task.TaskId);
    }

    private static async Task<(Guid RunId, OptimizationResult Result)> PublishOptimizationAsync(Lab lab, string key)
    {
        Guid runId;
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            runId = Ok(await svc.CreateRunAsync(lab.Owner, new OptimizationRunRequest(
                null, 2, null, 30, OptimizationPolicies.DueDateFirst, null, key))).RunId;
        }
        using (var execScope = lab.Root.CreateScope())
            Assert.True((await execScope.ServiceProvider.GetRequiredService<ProductionOptimizationExecutor>()
                .ExecuteRunAsync(lab.OrgId, runId)).IsSuccess);
        OptimizationRunView run;
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            run = Ok(await svc.GetRunAsync(lab.Owner, runId));
            Assert.True(run.Status == OptimizationRunStatuses.Proposed,
                $"expected Proposed, got {run.Status} ({run.ErrorCode}: {run.ErrorMessage})");
        }
        OptimizationResult result;
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var r = Ok(await svc.GetRunResultAsync(lab.Owner, runId));
            Assert.NotNull(r.Result);
            result = r.Result!;
            Ok(await svc.SubmitAsync(lab.Owner, runId, null));
        }
        OptimizationRunView submitted;
        using (var scope = lab.Root.CreateScope())
            submitted = Ok(await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
                .GetRunAsync(lab.Owner, runId));
        var approver = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), lab.OrgId, null, false,
            ["scheduling.manage", "scheduling.approve", "scheduling.publish", "scheduling.read",
             "tasks.update", "tasks.create", "cases.read"], 1);
        OptimizationRunView approved;
        using (var scope = lab.Root.CreateScope())
            approved = Ok(await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
                .ApproveAsync(approver, runId, new OptimizationDecisionRequest("Approved for workforce scenario", submitted.RowVersion)));
        using (var scope = lab.Root.CreateScope())
        {
            var published = Ok(await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
                .PublishAsync(approver, runId, approved.RowVersion));
            Assert.Equal(OptimizationRunStatuses.Published, published.Status);
        }
        return (runId, result);
    }

    private static async Task<MembershipContext?> GetMembershipCtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        if (m is null) return null;
        return new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    // =====================================================================
    // Scenario A: profile -> declaration -> evidence -> assessment -> verify
    // -> operation eligibility, plus Case 360 staff context.
    // =====================================================================
    [Fact]
    public async Task ScenarioA_Technician_Declaration_Assessment_Verification_And_Eligibility()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wfownera", "wfownera@wf.test");
        var orgId = await CreateOrgAsync(root, userId, "Workforce Lab A");
        var owner = await CtxAsync(root, userId, orgId);
        var (techId, techCtx) = await InviteMemberAsync(root, mail, owner, "techalpha", "techalpha@wf.test");
        Lab lab;
        using (var scope = root.CreateScope())
        {
            var setup = scope.ServiceProvider.GetRequiredService<ProductionPlanningSetupService>();
            var shifts = Enumerable.Range(0, 7).Select(d => new CalendarShiftInput(d, 0, 1440, null, null)).ToList();
            Ok(await setup.UpsertCalendarAsync(owner, null, new CalendarUpsertInput(
                null, CalendarScopeKinds.Organization, null, "24x7 UTC", "UTC", true, shifts, [])));
        }
        Guid cellId = Guid.NewGuid(), skillId, certTypeId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<OperationsDbContext>();
            db.Workcells.Add(new Workcell
            {
                WorkcellId = cellId, OrgId = orgId, Name = "CAD Cell", Code = "CAD", Category = "Digital",
                IsActive = true, CreatedByMembershipId = owner.MembershipId, CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
            var catalog = sp.GetRequiredService<WorkforceCatalogService>();
            skillId = Ok(await catalog.CreateSkillAsync(owner, new SkillCatalogCreateInput(
                "CAD Design", "CAD", null, "Crown design", null, "Practical", 365, null, null, null, "init"))).SkillId;
            certTypeId = Ok(await sp.GetRequiredService<WorkforceCertificationService>().CreateTypeAsync(owner,
                new CertificationTypeInput("CAD-CERT", "CAD Safety Certificate", "Test Body", null, null, "Safety",
                    12, "Annual renewal", false, ["design"], [skillId], true, null))).CertificationTypeId;
            var cells = Ok(await sp.GetRequiredService<TechnicianDirectoryService>().ListWorkcellsAsync(owner));
            lab = new Lab(root, orgId, owner, cellId, skillId, skillId, certTypeId, cells);
        }
        await CreateProfileAndAssignAsync(lab, techId, "CAD Designer");

        // Upload private evidence document (valid PDF magic bytes) and verify secure download.
        Guid docId;
        using (var scope = root.CreateScope())
        {
            var docs = scope.ServiceProvider.GetRequiredService<WorkforceDocumentService>();
            var pdf = System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\ntrailer\n<<>>\n%%EOF");
            using var ms = new MemoryStream(pdf);
            var uploaded = Ok(await docs.UploadAsync(techCtx, techId, WorkforceDocumentKinds.AssessmentEvidence,
                "portfolio.pdf", "application/pdf", ms));
            docId = uploaded.DocumentId;
            var downloaded = Ok(await docs.DownloadAsync(owner, docId));
            using var copy = new MemoryStream();
            await downloaded.Content.CopyToAsync(copy);
            Assert.Equal(pdf.Length, copy.Length);
            downloaded.Dispose();
            // Wrong declared type/magic is rejected.
            using var bad = new MemoryStream(System.Text.Encoding.ASCII.GetBytes("not a pdf"));
            FailCode(await docs.UploadAsync(techCtx, techId, WorkforceDocumentKinds.AssessmentEvidence,
                "fake.pdf", "image/png", bad), "validation");
        }

        // Declare with claimed level 3 + evidence document, submit, schedule assessment, complete Pass.
        using (var scope = root.CreateScope())
        {
            var comp = scope.ServiceProvider.GetRequiredService<WorkforceCompetencyService>();
            Ok(await comp.DeclareAsync(techCtx, techId, skillId, new CompetencyDeclarationInput(3, "portfolio attached", docId)));
            var submitted = Ok(await comp.SubmitAsync(techCtx, techId, skillId, null));
            Assert.Equal(CompetencyStatuses.PendingAssessment, submitted.Competency.Status);
            // Requesting verification before verified assessment is blocked by state, not simulated.
            var assessor = owner;
            var assess = Ok(await comp.ScheduleAssessmentAsync(owner, new CompetencyAssessmentCreateInput(
                techId, skillId, "Practical", assessor.MembershipId, DateTimeOffset.UtcNow.AddDays(1),
                "Assess crown design criteria", 3, "practical sample", docId)));
            Assert.Equal(CompetencyAssessmentResults.Pending, assess.Result);
            // Candidate cannot approve before assessment/decision workflow completes.
            FailCode(await comp.ApproveAsync(owner, techId, skillId, new CompetencyApproveInput(
                1, null, null, null, null, null, "premature", submitted.Competency.RowVersion)), "conflict");
            var complete = Ok(await comp.CompleteAssessmentAsync(owner, assess.AssessmentId,
                new CompetencyAssessmentCompleteInput("Pass", 3, null, DateTimeOffset.UtcNow.AddDays(365),
                    null, "passed practical", docId, "meets criteria", null, "Assessed at level 3",
                    assess.RowVersion)));
            Assert.Equal(CompetencyAssessmentResults.Pass, complete.Result);
            var competency = Ok(await comp.GetCompetencyAsync(owner, techId, skillId));
            Assert.Equal(CompetencyStatuses.Verified, competency.Competency.Status);
            Assert.Equal(3, competency.Competency.VerifiedLevelOrdinal);
            Assert.True(competency.Competency.EffectiveFromUtc is not null);
            Assert.True(competency.Competency.ExpiresAtUtc is not null);
            Assert.True(competency.History.Count >= 3);
            Assert.NotEmpty(competency.Evidence);
            Assert.True(competency.Assessments.Count >= 1);
            Assert.Equal(CompetencyVerificationSources.Module06, competency.Competency.VerificationSource);
            // Re-verify assessment history is append-only and contains previous/new levels.
            Assert.Contains(competency.History, h => h.PreviousLevelOrdinal != 3 && h.NewLevelOrdinal == 3);
        }

        // Operation requirement (workcenter assignment + verified level 3) -> eligible.
        await CreateRequirementAsync(lab, "design", [skillId], 3, true);
        using (var scope = root.CreateScope())
        {
            var eligibility = scope.ServiceProvider.GetRequiredService<WorkforceEligibilityService>();
            var eval = Ok(await eligibility.EvaluateAsync(owner, new EligibilityCheckInput(
                techId, null, "design", null, cellId, null, null, null, null)));
            Assert.Equal(EligibilityDecisions.Eligible, eval.Decision);
            Assert.True(eval.AppliedRequirementIds.Count >= 1);
            Assert.NotEmpty(eval.ProfileVersionHash);
        }

        // Case 360 staff production context contains safe professional summary, not private documents.
        var (caseId, taskId) = await CreateAcceptedCaseWithTaskAsync(lab, "Design crown", "design", "Design", skillId, 45);
        using (var scope = root.CreateScope())
        {
            var prod = scope.ServiceProvider.GetRequiredService<ProductionService>();
            Ok(await prod.ReassignTaskAsync(owner, taskId, techId));
            var wfProvider = scope.ServiceProvider.GetRequiredService<ICaseWorkforceContextProvider>();
            Assert.NotNull(wfProvider);
            var directContext = await wfProvider.LoadForCaseAsync(lab.OrgId, [taskId]);
            Assert.True(directContext.ContainsKey(taskId), "provider did not return context for assigned task");
            Assert.Equal("CAD Designer", directContext[taskId].JobTitle);
            using var tenant = scope.ServiceProvider.GetRequiredService<ITenantScope>().BeginScope(orgId);
            var ws = Ok(await scope.ServiceProvider.GetRequiredService<CaseWorkspaceService>()
                .GetStaffWorkspaceAsync(owner, caseId, "en"));
            Assert.True(ws.Production.IsAvailable);
            Assert.True(ws.Production.Data!.Tasks.Any(t => t.TaskId == taskId),
                $"task not present in Case 360 production section (count={ws.Production.Data.Tasks.Count})");
            var wf = ws.Production.Data!.WorkforceAssignments;
            Assert.NotNull(wf);
            var ctx = Assert.Single(wf!);
            Assert.Equal(techId, ctx.TechnicianMembershipId);
            Assert.Equal("CAD Designer", ctx.JobTitle);
            Assert.Contains("CAD Design", ctx.VerifiedSkills);
            Assert.NotNull(ctx.QualificationSummary);
            Assert.DoesNotContain("portfolio.pdf", ctx.QualificationSummary!, StringComparison.OrdinalIgnoreCase);
        }

        // Assessment history, audit and notifications exist.
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId).Select(a => a.Action).ToListAsync();
            Assert.Contains("workforce.competency.declared", actions);
            Assert.Contains("workforce.assessment.completed", actions);
            Assert.Contains("workforce.competency.verified", actions);
            Assert.Contains("workforce.document.downloaded", actions);
            var notes = await db.Notifications.IgnoreQueryFilters()
                .Where(n => n.OrgId == orgId && n.RecipientUserId == techCtx.UserId).Select(n => n.EventType).ToListAsync();
            Assert.Contains(NotificationEvents.WorkforceCompetencyVerified, notes);
            Assert.Contains(NotificationEvents.WorkforceAssessmentCompleted, notes);
        }
    }

    // =====================================================================
    // Scenario B: insufficient proficiency is explained and Module 05 excludes.
    // =====================================================================
    [Fact]
    public async Task ScenarioB_Insufficient_Proficiency_Excluded_From_Eligibility_And_Optimizer()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync("Workforce Lab B");
        var (techId, _) = await InviteMemberAsync(lab.Root, lab.Root.GetRequiredService<TestMailBox>(), lab.Owner, "techb", "techb@wf.test");
        await CreateProfileAndAssignAsync(lab, techId);
        await VerifySkillAsync(lab, techId, lab.SkillId, 2);
        await CreateRequirementAsync(lab, "mill", [lab.SkillId], 4, true);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<WorkforceEligibilityService>();
            var eval = Ok(await svc.EvaluateAsync(lab.Owner, new EligibilityCheckInput(
                techId, null, "mill", null, lab.CellId, null, null, null, null)));
            Assert.Equal(EligibilityDecisions.MissingRequiredProficiency, eval.Decision);
            Assert.Contains(eval.Reasons, r => r.Code == "insufficient-proficiency");
            // Production gate rejects when the operation requirement needs level 4.
            var gate = await scope.ServiceProvider.GetRequiredService<IWorkforceAssignmentGate>().CheckAsync(
                new WorkforceAssignmentCheckRequest(lab.OrgId, techId, Guid.Empty, lab.SkillId, "mill", "Milling", lab.CellId, null));
            Assert.False(gate.Allowed);
        }
        await CreateAcceptedCaseWithTaskAsync(lab, "Mill crown", "mill", "Milling", lab.SkillId, 30);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var created = Ok(await svc.CreateRunAsync(lab.Owner, new OptimizationRunRequest(
                null, 2, null, 30, OptimizationPolicies.DueDateFirst, null, "wf-b-" + Guid.NewGuid().ToString("N")[..8])));
            Assert.True((await scope.ServiceProvider.GetRequiredService<ProductionOptimizationExecutor>()
                .ExecuteRunAsync(lab.OrgId, created.RunId)).IsSuccess);
            var result = Ok(await svc.GetRunResultAsync(lab.Owner, created.RunId));
            Assert.NotNull(result.Result);
            Assert.Empty(result.Result!.Allocations);
            var unscheduled = Assert.Single(result.Result.Unscheduled);
            Assert.Equal("no-qualified-technician", unscheduled.Code);
            Assert.Contains("not eligible", unscheduled.Detail, StringComparison.OrdinalIgnoreCase);
        }
    }

    // =====================================================================
    // Scenario C: certification expiry is time-dependent, notifies and creates
    // a revalidation marker without rewriting the active published schedule.
    // =====================================================================
    [Fact]
    public async Task ScenarioC_Certification_Expiry_Notifies_Revalidates_Without_Rewriting_Active_Schedule()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync("Workforce Lab C");
        var mail = lab.Root.GetRequiredService<TestMailBox>();
        var (techId, techCtx) = await InviteMemberAsync(lab.Root, mail, lab.Owner, "techc", "techc@wf.test");
        await CreateProfileAndAssignAsync(lab, techId);
        await VerifySkillAsync(lab, techId, lab.SkillId, 3);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var cert = await CreateVerifyCertAsync(lab, lab.Owner, techId, lab.CertTypeId, today.AddDays(2));
        Assert.Equal(CertificationStatuses.Verified, cert.Certification.Status);
        // second certification type expiring soon to exercise configurable warning notifications
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<WorkforceCertificationService>();
            var soonType = Ok(await svc.CreateTypeAsync(lab.Owner, new CertificationTypeInput(
                "SOON-CERT", "Annual Refresher", "Test Institute", null, "expiring soon test type", "Annual", 12,
                "Annual renewal", false, ["scan"], [lab.SkillId], true, null)));
            var created = Ok(await svc.CreateAsync(lab.Owner, new TechnicianCertificationCreateInput(
                techId, soonType.CertificationTypeId, "SOON-1", "Test Institute", today.AddDays(-30), today.AddDays(5),
                null, "expiring soon test")));
            var submitted = Ok(await svc.SubmitAsync(lab.Owner, created.CertificationId, null));
            Ok(await svc.VerifyAsync(lab.Owner, created.CertificationId, new TechnicianCertificationVerifyInput(
                "Document review", null, null, null, null, null, "verified expiring soon cert", submitted.RowVersion)));
        }
        await CreateRequirementAsync(lab, "scan", [lab.SkillId], 3, true, lab.CertTypeId, true);
        await CreateAcceptedCaseWithTaskAsync(lab, "Scan crown", "scan", "Optical scan", lab.SkillId, 30);
        var (runId, result) = await PublishOptimizationAsync(lab, "wf-c-" + Guid.NewGuid().ToString("N")[..8]);
        var allocation = Assert.Single(result.Allocations, a => a.TechnicianMembershipId == techId);

        // Simulate elapsed time: certification passed expiry while stored status is still Verified.
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var row = await db.TechnicianCertifications.IgnoreQueryFilters()
                .FirstAsync(c => c.CertificationId == cert.Certification.CertificationId);
            row.ExpiryDate = today.AddDays(-1);
            await db.SaveChangesAsync();
        }
        using (var scope = lab.Root.CreateScope())
        {
            var evaluation = await scope.ServiceProvider.GetRequiredService<ITechnicianQualificationProvider>()
                .EvaluateAsync(lab.OrgId, techId, new EligibilityContext(OperationKey: "scan", WorkcellId: lab.CellId,
                    RequiredOperation: "Optical scan", WindowStartUtc: allocation.StartUtc, WindowEndUtc: allocation.EndUtc,
                    EvaluationDate: today), DateTimeOffset.UtcNow);
            Assert.Equal(EligibilityDecisions.MissingRequiredCertification, evaluation.Decision);
            Assert.Contains(evaluation.Reasons, r => r.Code is "certification-expired" or "certification-missing");
        }

        WorkforceExpiryScanResult scan;
        using (var scope = lab.Root.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<WorkforceMaintenanceService>();
            scan = Ok(await service.ScanAsync(lab.OrgId, lab.Owner.MembershipId));
        }
        Assert.True(scan.CertificationsExpired >= 1, $"expected expired cert, got {scan.CertificationsExpired}");
        Assert.True(scan.CertificationWarningsSent >= 1, "expected expiring-soon warning");
        Assert.True(scan.RevalidationsCreated >= 1, $"expected revalidation marker, got {scan.RevalidationsCreated}");
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var stored = await db.TechnicianCertifications.IgnoreQueryFilters()
                .FirstAsync(c => c.CertificationId == cert.Certification.CertificationId);
            Assert.Equal(CertificationStatuses.Expired, stored.Status);
            var run = await db.OptimizationRuns.IgnoreQueryFilters().FirstAsync(r => r.RunId == runId);
            Assert.Equal(OptimizationRunStatuses.Published, run.Status);
            var task = await db.ProductionTasks.IgnoreQueryFilters().FirstAsync(t => t.CaseId == result.Allocations[0].CaseId);
            Assert.Equal(ProductionTaskStatus.Open, task.Status);
            var markers = await db.WorkforceScheduleRevalidations.IgnoreQueryFilters()
                .Where(r => r.OrgId == lab.OrgId && r.MembershipId == techId && r.Status == RevalidationStatuses.Open).ToListAsync();
            Assert.NotEmpty(markers);
            Assert.Contains(markers, m => m.RunId == runId);
            var notes = await db.Notifications.IgnoreQueryFilters()
                .Where(n => n.OrgId == lab.OrgId && n.RecipientUserId == techCtx.UserId).Select(n => n.EventType).ToListAsync();
            Assert.Contains(NotificationEvents.WorkforceCertificationExpired, notes);
            Assert.Contains(NotificationEvents.WorkforceCertificationExpiring, notes);
            var noteCountBefore = notes.Count;
            // Idempotent rescan: no duplicate notification for the same threshold/expiry.
            var second = Ok(await scope.ServiceProvider.GetRequiredService<WorkforceMaintenanceService>()
                .ScanAsync(lab.OrgId, lab.Owner.MembershipId));
            Assert.Equal(0, second.CertificationsExpired);
            var notesAfter = await db.Notifications.IgnoreQueryFilters()
                .CountAsync(n => n.OrgId == lab.OrgId && n.RecipientUserId == techCtx.UserId);
            Assert.True(notesAfter <= noteCountBefore + 1, "rescan must not duplicate notifications");
        }
        using (var scope = lab.Root.CreateScope())
        {
            var reval = scope.ServiceProvider.GetRequiredService<WorkforceRevalidationService>();
            var markers = Ok(await reval.ListAsync(lab.Owner, RevalidationStatuses.Open, techId, runId));
            var marker = Assert.Single(markers);
            Assert.Equal(runId, marker.RunId);
            var resolved = Ok(await reval.ResolveAsync(lab.Owner, marker.RevalidationId,
                new WorkforceRevalidationResolveInput(RevalidationStatuses.Resolved, "Replacement planned", marker.RowVersion)));
            Assert.Equal(RevalidationStatuses.Resolved, resolved.Status);
        }
    }

    // =====================================================================
    // Scenario D: approved absence affects availability, creates revalidation,
    // keeps active schedule intact and blocks overlap requests.
    // =====================================================================
    [Fact]
    public async Task ScenarioD_Approved_Absence_Marks_Revalidation_And_Does_Not_Rewrite_Schedule()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync("Workforce Lab D");
        var mail = lab.Root.GetRequiredService<TestMailBox>();
        var (techId, _) = await InviteMemberAsync(lab.Root, mail, lab.Owner, "techd", "techd@wf.test");
        await CreateProfileAndAssignAsync(lab, techId);
        await VerifySkillAsync(lab, techId, lab.SkillId, 3);
        await CreateRequirementAsync(lab, "mill", [lab.SkillId], 3, true);
        var (_, taskId) = await CreateAcceptedCaseWithTaskAsync(lab, "Mill crown", "mill", "Milling", lab.SkillId, 30);
        var (runId, result) = await PublishOptimizationAsync(lab, "wf-d-" + Guid.NewGuid().ToString("N")[..8]);
        var allocation = Assert.Single(result.Allocations);
        Assert.Equal(techId, allocation.TechnicianMembershipId);
        string resultJsonBefore;
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            resultJsonBefore = (await db.OptimizationRuns.IgnoreQueryFilters().FirstAsync(r => r.RunId == runId)).ResultJson;
        }

        Guid availabilityId;
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<WorkforceAvailabilityService>();
            var created = Ok(await svc.RequestAsync(lab.Owner, new AvailabilityRequestInput(
                techId, AvailabilityKinds.TemporaryUnavailability, allocation.StartUtc.AddMinutes(-5),
                allocation.EndUtc.AddMinutes(5), "UTC", AvailabilityVisibilities.Private, "private medical detail",
                true)));
            availabilityId = created.AvailabilityId;
            Assert.Equal(AvailabilityStatuses.Submitted, created.Status);
            FailCode(await svc.RequestAsync(lab.Owner, new AvailabilityRequestInput(
                techId, AvailabilityKinds.Training, allocation.StartUtc, allocation.EndUtc, "UTC", null, null, true)), "conflict");
            // Requester cannot approve their own request.
            var selfApprove = await svc.ApproveAsync(lab.Owner, availabilityId,
                new AvailabilityDecisionInput("self", created.RowVersion));
            FailCode(selfApprove, "forbidden");
            var reviewer = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), lab.OrgId, null, false,
                ["workforce.availability.manage", "workforce.read"], 1);
            var approved = Ok(await svc.ApproveAsync(reviewer, availabilityId,
                new AvailabilityDecisionInput("approved absence", created.RowVersion)));
            Assert.Equal(AvailabilityStatuses.Approved, approved.Status);
            // Coarse visibility keeps reason out of planner reads while preserving operational block.
            var viewer = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), lab.OrgId, null, false,
                ["workforce.read"], 1);
            var board = Ok(await svc.GetBoardAsync(viewer, allocation.StartUtc, allocation.EndUtc));
            var row = Assert.Single(board.Technicians, t => t.MembershipId == techId);
            Assert.Contains(row.Blocks, b => b.Source.Contains("temporaryunavailability", StringComparison.OrdinalIgnoreCase));
            Assert.True(row.AvailableMinutes < row.GrossMinutes - row.BreakMinutes);
            var record = Assert.Single(board.Records, r => r.AvailabilityId == availabilityId);
            Assert.Null(record.Reason);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var run = await db.OptimizationRuns.IgnoreQueryFilters().FirstAsync(r => r.RunId == runId);
            Assert.Equal(OptimizationRunStatuses.Published, run.Status);
            Assert.Equal(resultJsonBefore, run.ResultJson);
            var task = await db.ProductionTasks.IgnoreQueryFilters().FirstAsync(t => t.TaskId == taskId);
            Assert.Null(task.AssignedMembershipId);
            var markers = await db.WorkforceScheduleRevalidations.IgnoreQueryFilters()
                .Where(r => r.OrgId == lab.OrgId && r.MembershipId == techId && r.RunId == runId).ToListAsync();
            Assert.NotEmpty(markers);
            var availability = await scope.ServiceProvider.GetRequiredService<ITechnicianAvailabilityProvider>()
                .GetAvailableWindowsAsync(lab.OrgId, techId, null, allocation.StartUtc.AddHours(-1), allocation.EndUtc.AddHours(1));
            Assert.All(availability, w => Assert.False(w.StartUtc < allocation.EndUtc && allocation.StartUtc < w.EndUtc));
        }
    }

    // =====================================================================
    // Scenario E: coverage gap, development plan cannot verify by completion.
    // =====================================================================
    [Fact]
    public async Task ScenarioE_Coverage_Gap_And_Development_Plan_Does_Not_Verify_By_Completion()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync("Workforce Lab E");
        var mail = lab.Root.GetRequiredService<TestMailBox>();
        var (tech1, _) = await InviteMemberAsync(lab.Root, mail, lab.Owner, "teche1", "teche1@wf.test");
        var (tech2, tech2Ctx) = await InviteMemberAsync(lab.Root, mail, lab.Owner, "teche2", "teche2@wf.test");
        await CreateProfileAndAssignAsync(lab, tech1);
        await CreateProfileAndAssignAsync(lab, tech2);
        await VerifySkillAsync(lab, tech1, lab.SkillId, 3);
        var requirementId = await CreateRequirementAsync(lab, "layer", [lab.SkillId], 3, true);

        using (var scope = lab.Root.CreateScope())
        {
            var intel = scope.ServiceProvider.GetRequiredService<WorkforceIntelligenceService>();
            var coverage = Ok(await intel.GetCoverageAsync(lab.Owner));
            Assert.Equal(CoverageRisks.CriticalCoverage, coverage.OverallRisk);
            var gap = Assert.Single(coverage.Gaps, g => g.RiskCategory == CoverageRisks.CriticalCoverage && g.RequirementName is not null);
            Assert.Equal(1, gap.QualifiedTechnicianCount);
            Assert.Equal(1, gap.AvailableTechnicianCount);
            Assert.NotEmpty(gap.SuggestedActions);
            Assert.Contains(gap.QualifiedTechnicianNames, n => n.Length > 0);
            Assert.Contains(coverage.Workcenters, w => w.WorkcellId == lab.CellId && w.CoverageRisk == CoverageRisks.CriticalCoverage);
            var ops = Ok(await intel.GetCoverageByOperationAsync(lab.Owner));
            Assert.Contains(ops, o => o.OperationKey == "layer");
            // Skill matrix shows verified holder vs not-declared technician.
            var matrix = Ok(await intel.GetSkillMatrixAsync(lab.Owner, skillId: lab.SkillId));
            Assert.Single(matrix.Columns);
            Assert.Equal(2, matrix.TotalRows);
            var row1 = Assert.Single(matrix.Rows, r => r.MembershipId == tech1);
            Assert.Equal("Verified", Assert.Single(row1.Cells).State);
            var row2 = Assert.Single(matrix.Rows, r => r.MembershipId == tech2);
            Assert.Equal("NoDeclaredSkill", Assert.Single(row2.Cells).State);
            var overview = Ok(await intel.GetOverviewAsync(lab.Owner));
            Assert.True(overview.ActiveTechnicians >= 2);
            Assert.Equal(CoverageRisks.CriticalCoverage, overview.OverallCoverageRisk);
            Assert.Contains(overview.Alerts, a => a.Code == "coverage-risk");
        }

        // Development plan for tech2: transitions are controlled, completion needs verified competency.
        Guid planId;
        using (var scope = lab.Root.CreateScope())
        {
            var dev = scope.ServiceProvider.GetRequiredService<SkillDevelopmentService>();
            var plan = Ok(await dev.CreateAsync(lab.Owner, new DevelopmentPlanCreateInput(
                tech2, lab.SkillId, null, 3, "Cross-train for backup milling coverage", lab.Owner.MembershipId,
                lab.Owner.MembershipId, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)), true,
                [new DevelopmentMilestoneInput("Complete supervised practice", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)))])));
            planId = plan.PlanId;
            Assert.Equal(DevelopmentPlanStatuses.Draft, plan.Status);
            Assert.Contains("does not verify", plan.QualificationNote, StringComparison.OrdinalIgnoreCase);
            Ok(await dev.UpdateAsync(lab.Owner, planId, new DevelopmentPlanUpdateInput(
                plan.Objective, 3, lab.Owner.MembershipId, lab.Owner.MembershipId,
                plan.TargetCompletionDate, DevelopmentPlanStatuses.Planned, true, null, "scheduled", plan.RowVersion)));
            var planned = Ok(await dev.GetAsync(lab.Owner, planId));
            Ok(await dev.UpdateAsync(lab.Owner, planId, new DevelopmentPlanUpdateInput(
                planned.Objective, 3, lab.Owner.MembershipId, lab.Owner.MembershipId,
                planned.TargetCompletionDate, DevelopmentPlanStatuses.InProgress, true, null, "started", planned.RowVersion)));
            var inProgress = Ok(await dev.GetAsync(lab.Owner, planId));
            var milestone = Assert.Single(inProgress.Milestones);
            Ok(await dev.UpdateMilestoneAsync(lab.Owner, milestone.MilestoneId,
                new DevelopmentMilestoneUpdateInput(milestone.Title, milestone.DueDate,
                    DevelopmentMilestoneStatuses.Completed, "supervised practice completed", null, milestone.RowVersion)));
            var blocked = await dev.UpdateAsync(lab.Owner, planId, new DevelopmentPlanUpdateInput(
                inProgress.Objective, 3, inProgress.MentorMembershipId, inProgress.SupervisorMembershipId,
                inProgress.TargetCompletionDate, DevelopmentPlanStatuses.Completed, true, null, "complete plan", inProgress.RowVersion));
            FailCode(blocked, "conflict");
            Assert.Contains("verified", blocked.Error!.Message, StringComparison.OrdinalIgnoreCase);
            // Technician's skill is still not verified by the development plan.
            using var scope2 = lab.Root.CreateScope();
            var comp = Ok(await scope2.ServiceProvider.GetRequiredService<WorkforceCompetencyService>()
                .ListMemberCompetenciesAsync(lab.Owner, tech2));
            Assert.DoesNotContain(comp, c => c.SkillId == lab.SkillId && CompetencyStatuses.IsVerifiedState(c.Status));
        }
        // Actually verify tech2 via evidence workflow, then complete development plan.
        await VerifySkillAsync(lab, tech2, lab.SkillId, 3, actor: lab.Owner);
        using (var scope = lab.Root.CreateScope())
        {
            var dev = scope.ServiceProvider.GetRequiredService<SkillDevelopmentService>();
            var plan = Ok(await dev.GetAsync(lab.Owner, planId));
            Ok(await dev.UpdateAsync(lab.Owner, planId, new DevelopmentPlanUpdateInput(
                plan.Objective, 3, plan.MentorMembershipId, plan.SupervisorMembershipId,
                plan.TargetCompletionDate, DevelopmentPlanStatuses.AwaitingAssessment, true, null, "awaiting assessment", plan.RowVersion)));
            var awaiting = Ok(await dev.GetAsync(lab.Owner, planId));
            var completed = Ok(await dev.UpdateAsync(lab.Owner, planId, new DevelopmentPlanUpdateInput(
                awaiting.Objective, 3, awaiting.MentorMembershipId, awaiting.SupervisorMembershipId,
                awaiting.TargetCompletionDate, DevelopmentPlanStatuses.Completed, true, "verified via workflow",
                "completed after verification", awaiting.RowVersion)));
            Assert.Equal(DevelopmentPlanStatuses.Completed, completed.Status);
            Assert.NotNull(completed.CompletedAtUtc);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var coverage = Ok(await scope.ServiceProvider.GetRequiredService<WorkforceIntelligenceService>().GetCoverageAsync(lab.Owner));
            // 2 qualified technicians -> LimitedCoverage (still a resilience gap, now with a backup).
            Assert.Equal(CoverageRisks.LimitedCoverage, coverage.OverallRisk);
            Assert.Contains(coverage.Gaps, g => g.RiskCategory == CoverageRisks.LimitedCoverage && g.RequirementName is not null);
            var cap = Ok(await scope.ServiceProvider.GetRequiredService<WorkforceCapacityService>()
                .GetCapacityAsync(lab.Owner));
            Assert.True(cap.Totals.TechnicianCount >= 2);
            Assert.True(cap.Totals.AvailableMinutes > 0);
            var workload = Ok(await scope.ServiceProvider.GetRequiredService<WorkforceCapacityService>()
                .GetWorkloadAsync(lab.Owner, tech1));
            Assert.True(workload.AvailableMinutes > 0);
            Assert.NotEmpty(workload.Thresholds);
            Assert.Contains("not equivalent to actual", string.Join(" ", workload.Thresholds), StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Actual recorded minutes", string.Join(" ", workload.Notes), StringComparison.OrdinalIgnoreCase);
        }
        _ = requirementId;
    }

    // =====================================================================
    // Scenario F: separation of duties blocks self-approval; explicit policy
    // exception requires written reason and both manage+verify permissions.
    // =====================================================================
    [Fact]
    public async Task ScenarioF_Unauthorized_Self_Approval_Rejected_And_Exception_Is_Explicit()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync("Workforce Lab F");
        var mail = lab.Root.GetRequiredService<TestMailBox>();
        var (techId, techCtx) = await InviteMemberAsync(lab.Root, mail, lab.Owner, "techf", "techf@wf.test");
        await CreateProfileAndAssignAsync(lab, techId);
        await DeclareSubmitAsync(lab, techCtx, techId, lab.SkillId, 3);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<WorkforceCompetencyService>();
            var detail = Ok(await svc.GetCompetencyAsync(lab.Owner, techId, lab.SkillId));
            var selfVerifier = new MembershipContext(techCtx.UserId, techId, lab.OrgId, null, false,
                ["workforce.verify", "workforce.manage"], 1);
            FailCode(await svc.ApproveAsync(selfVerifier, techId, lab.SkillId, new CompetencyApproveInput(
                3, null, DateTimeOffset.UtcNow.AddDays(30), null, null, null, "self approval attempt",
                detail.Competency.RowVersion)), "forbidden");
            var unchanged = Ok(await svc.GetCompetencyAsync(lab.Owner, techId, lab.SkillId));
            Assert.NotEqual(CompetencyStatuses.Verified, unchanged.Competency.Status);
            Assert.NotEqual(CompetencyStatuses.ConditionallyQualified, unchanged.Competency.Status);
            var os = scope.ServiceProvider.GetRequiredService<WorkforceCatalogService>();
            var settings = Ok(await os.GetSettingsAsync(lab.Owner));
            Ok(await os.UpdateSettingsAsync(lab.Owner, new WorkforceSettingsInput(
                null, true, null, null, null, null, null, settings.RowVersion)));
            // Exception requires a note.
            FailCode(await svc.ApproveAsync(selfVerifier, techId, lab.SkillId, new CompetencyApproveInput(
                3, null, DateTimeOffset.UtcNow.AddDays(30), null, null, null, "", detail.Competency.RowVersion)), "validation");
            var afterExceptionSettings = Ok(await svc.GetCompetencyAsync(lab.Owner, techId, lab.SkillId));
            var allowed = Ok(await svc.ApproveAsync(selfVerifier, techId, lab.SkillId, new CompetencyApproveInput(
                3, null, DateTimeOffset.UtcNow.AddDays(30), null, null, null,
                "Small lab documented exception with owner witness", afterExceptionSettings.Competency.RowVersion)));
            Assert.Equal(CompetencyStatuses.Verified, allowed.Competency.Status);
        }
    }

    // =====================================================================
    // Scenario G: legacy unverified grant is never treated as verified by
    // Module 05/provider; legacy verified evidence remains compatible; strict
    // production assignment mode rejects legacy grants.
    // =====================================================================
    [Fact]
    public async Task ScenarioG_Legacy_Unverified_Is_Excluded_While_Legacy_Verified_Evidence_Is_Compatible()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync("Workforce Lab G");
        await CreateRequirementAsync(lab, "legacy-op", [lab.SkillId], 1, false);
        var legacyUnverified = Guid.NewGuid();
        var legacyEvidence = Guid.NewGuid();
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.Memberships.Add(new Membership
            {
                MembershipId = legacyUnverified, UserId = Guid.NewGuid(), OrgId = lab.OrgId,
                Status = MembershipStatus.Active, CreatedAtUtc = now
            });
            db.Memberships.Add(new Membership
            {
                MembershipId = legacyEvidence, UserId = Guid.NewGuid(), OrgId = lab.OrgId,
                Status = MembershipStatus.Active, CreatedAtUtc = now
            });
            db.MemberSkills.Add(new MemberSkill
            {
                MembershipId = legacyUnverified, OrgId = lab.OrgId, SkillId = lab.SkillId,
                Status = CompetencyStatuses.LegacyUnverified, VerificationSource = CompetencyVerificationSources.LegacyGrant,
                GrantedAtUtc = now, UpdatedAtUtc = now
            });
            db.MemberSkills.Add(new MemberSkill
            {
                MembershipId = legacyEvidence, OrgId = lab.OrgId, SkillId = lab.SkillId,
                Status = CompetencyStatuses.LegacyUnverified, VerificationSource = CompetencyVerificationSources.LegacyGrant,
                GrantedAtUtc = now, UpdatedAtUtc = now
            });
            db.SkillEvidence.Add(new SkillEvidence
            {
                EvidenceId = Guid.NewGuid(), OrgId = lab.OrgId, MembershipId = legacyEvidence,
                SkillId = lab.SkillId, Kind = SkillEvidenceKind.Verified,
                Detail = "historical verified evidence", ActorMembershipId = lab.Owner.MembershipId, CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }
        using (var scope = lab.Root.CreateScope())
        {
            var provider = scope.ServiceProvider.GetRequiredService<ITechnicianQualificationProvider>();
            var roster = await provider.GetTechniciansAsync(lab.OrgId, null, DateTimeOffset.UtcNow);
            var u = Assert.Single(roster, t => t.MembershipId == legacyUnverified);
            Assert.Empty(u.Skills);
            Assert.DoesNotContain(u.Skills, s => s.SkillId == lab.SkillId);
            var e = Assert.Single(roster, t => t.MembershipId == legacyEvidence);
            var skill = Assert.Single(e.Skills, s => s.SkillId == lab.SkillId);
            Assert.Equal(1, skill.LevelOrdinal);
            Assert.Equal(CompetencyVerificationSources.LegacyEvidence, skill.VerificationSource);

            var opCtx = new EligibilityContext(OperationKey: "legacy-op", WorkcellId: lab.CellId,
                RequiredOperation: "Legacy operation");
            var uEval = await provider.EvaluateAsync(lab.OrgId, legacyUnverified, opCtx, DateTimeOffset.UtcNow);
            Assert.Equal(EligibilityDecisions.AwaitingVerification, uEval.Decision);
            var eEval = await provider.EvaluateAsync(lab.OrgId, legacyEvidence, opCtx, DateTimeOffset.UtcNow);
            Assert.Equal(EligibilityDecisions.Eligible, eEval.Decision);

            // Legacy non-strict task skill gate remains backward compatible; strict mode rejects it.
            var gate = scope.ServiceProvider.GetRequiredService<IWorkforceAssignmentGate>();
            var nonStrict = await gate.CheckAsync(new WorkforceAssignmentCheckRequest(
                lab.OrgId, legacyUnverified, Guid.Empty, lab.SkillId, null, null, null, null));
            Assert.True(nonStrict.Allowed);
            Assert.Contains("legacy-skill-grant-unverified", nonStrict.Reasons);
            var os = scope.ServiceProvider.GetRequiredService<WorkforceCatalogService>();
            var settings = Ok(await os.GetSettingsAsync(lab.Owner));
            Ok(await os.UpdateSettingsAsync(lab.Owner, new WorkforceSettingsInput(
                null, null, null, null, null, null, true, settings.RowVersion)));
            var strict = await gate.CheckAsync(new WorkforceAssignmentCheckRequest(
                lab.OrgId, legacyUnverified, Guid.Empty, lab.SkillId, null, null, null, null));
            Assert.False(strict.Allowed);
            Assert.Equal(EligibilityDecisions.AwaitingVerification, strict.Decision);
        }
    }
}
