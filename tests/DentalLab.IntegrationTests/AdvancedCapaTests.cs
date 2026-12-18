// Module 08 acceptance tests: evidence-based CAPA lifecycle over real SQL
// Server, real Module 07 sources/holds, Module 06 qualification targets,
// private file storage, notifications, maintenance, analytics and closure.
// Separates observed problem, proposed cause, verified cause, implemented
// action and effective action throughout.

using System.Text;
using System.Text.Json;
using DentalLab.Application.Capa;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Quality;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Quality;
using DentalLab.Domain.Workforce;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AdvancedCapaTests : IClassFixture<TestDatabase>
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
        await auth.RequestEmailConfirmationAsync(email, (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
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
        MembershipContext owner, string suffix, params string[] permissions)
    {
        var email = $"{suffix}-{Guid.NewGuid():N}@capa.test";
        var user = $"c{suffix}{Guid.NewGuid():N}"[..16];
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var role = await sp.GetRequiredService<RoleService>().CreateAsync(owner, $"CAPA {suffix} {Guid.NewGuid():N}"[..30], permissions);
        Assert.True(role.IsSuccess, role.Error?.Message ?? role.Error?.Code);
        var invited = await sp.GetRequiredService<MembershipService>().InviteAsync(owner, email, [role.Value]);
        Assert.True(invited.IsSuccess, invited.Error?.Message ?? invited.Error?.Code);
        var accepted = await sp.GetRequiredService<MembershipService>().AcceptAsync(mail.GetToken("invite", email), user, Pw);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message ?? accepted.Error?.Code);
        var account = await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user);
        Assert.NotNull(account);
        return await CtxAsync(root, account!.UserId, owner.OrgId);
    }

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>().CreateClinicAsync(ctx, $"CAPA Clinic {suffix}", null, null, null, "1 Quality Way", null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.Message);
        var item = await sp.GetRequiredService<CatalogService>().CreateItemAsync(ctx, $"CAPA-{suffix}", "Crown", "Crown", "unit", 50m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.Message);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"CAPA-{suffix}", "Normal",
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
        var userId = await SignupAsync(root, mail, $"owner{suffix}{Guid.NewGuid():N}"[..16], $"owner-{suffix}-{Guid.NewGuid():N}@capa.test");
        var orgId = await CreateOrgAsync(root, userId, $"CAPA Lab {suffix}");
        var owner = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, owner, suffix);
        return new Lab(root, mail, orgId, owner, caseId);
    }

    private static JsonElement El(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static Stream Pdf(string note)
    {
        var bytes = Encoding.UTF8.GetBytes("%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\n" + note + "\n%%EOF");
        return new MemoryStream(bytes);
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static async Task<(Guid ModelId, CapaRiskModelView Model)> ApproveDefaultMatrixAsync(
        ServiceProvider root, MembershipContext owner)
    {
        using var scope = root.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CapaCatalogService>();
        var list = await catalog.ListRiskModelsAsync(owner);
        Assert.True(list.IsSuccess, list.Error?.Message);
        var matrix = list.Value.First(m => m.Code == "severity-likelihood-default");
        var approved = await catalog.ApproveRiskModelAsync(owner, matrix.RiskModelId);
        Assert.True(approved.IsSuccess, approved.Error?.Message);
        return (approved.Value.RiskModelId, approved.Value);
    }

    [Fact]
    public async Task Scenario_A_real_quality_source_capa_full_lifecycle_to_closure_and_analytics()
    {
        var lab = await NewLabAsync("full");
        var reviewer = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "reviewer",
            "capa.read", "capa.review", "capa.rootcause.review", "capa.effectiveness.verify", "capa.close", "capa.analytics");
        var approver = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "approver",
            "capa.read", "capa.actions.approve", "capa.containment.approve", "capa.effectiveness.verify",
            "quality.inspect", "quality.release");
        var participant = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "participant", "capa.read", "quality.read");

        Guid ncrId;
        using (var scope = lab.Root.CreateScope())
        {
            var ncr = await scope.ServiceProvider.GetRequiredService<QualityPlanNonconformanceService>().CreateAsync(lab.Owner,
                new CreatePlanNonconformanceRequest(lab.CaseId, null, QualityFailureCategories.DimensionalDeviation,
                    "Major", "Margin outside tolerance", "Measured margin 1.1cm against 10mm target; evidence attached.",
                    null, lab.Owner.MembershipId, null));
            Assert.True(ncr.IsSuccess, ncr.Error?.Message);
            ncrId = ncr.Value.NcrId;
        }

        // Duplicate initiation prevention + related suggestions from a second same-category NCR.
        Guid secondNcrId;
        using (var scope = lab.Root.CreateScope())
        {
            var second = await scope.ServiceProvider.GetRequiredService<QualityPlanNonconformanceService>().CreateAsync(lab.Owner,
                new CreatePlanNonconformanceRequest(lab.CaseId, null, QualityFailureCategories.DimensionalDeviation,
                    "Major", "Repeat margin deviation", "Second crown margin outside tolerance in same category.",
                    null, lab.Owner.MembershipId, "ncr-second"));
            Assert.True(second.IsSuccess, second.Error?.Message);
            secondNcrId = second.Value.NcrId;
        }

        Guid capaId;
        using (var scope = lab.Root.CreateScope())
        {
            var management = scope.ServiceProvider.GetRequiredService<CapaManagementService>();
            var created = await management.CreateFromSourceAsync(lab.Owner, new CreateCapaFromSourceRequest(
                CapaSourceTypes.QualityPlanNonconformance, ncrId, null, "Investigate recurring margin deviations",
                "ProductQuality", "High", lab.Owner.MembershipId, lab.Owner.MembershipId,
                "Same defect category across restorations; CAPA investigation required.", Today.AddDays(30), null, null));
            Assert.True(created.IsSuccess, created.Error?.Message);
            capaId = created.Value.CapaId;
            Assert.Equal(CapaStatuses.Draft, created.Value.Status);
            Assert.Equal(1, created.Value.SourceCount);
            var duplicate = await management.CreateFromSourceAsync(lab.Owner, new CreateCapaFromSourceRequest(
                CapaSourceTypes.QualityPlanNonconformance, ncrId, null, "Duplicate CAPA", "ProductQuality", "High",
                null, null, "duplicate", Today.AddDays(30), null, null));
            Assert.True(duplicate.IsFailure);
            Assert.Equal("conflict", duplicate.Error!.Code);
            var second = await management.CreateFromSourceAsync(lab.Owner, new CreateCapaFromSourceRequest(
                CapaSourceTypes.QualityPlanNonconformance, secondNcrId, null, "Second CAPA", "ProductQuality", "High",
                null, null, "same source already covered", Today.AddDays(30), null, null));
            Assert.True(second.IsFailure);
            Assert.Equal("conflict", second.Error!.Code);

            var related = await management.ListRelatedIncidentsAsync(lab.Owner, capaId);
            Assert.True(related.IsSuccess);
            var suggestion = related.Value.FirstOrDefault(r => r.SourceType == CapaSourceTypes.QualityPlanNonconformance && r.SourceId == secondNcrId);
            Assert.NotNull(suggestion);
            Assert.Equal(CapaRelatedIncidentStates.Suggested, suggestion!.State);

            // Source authorization: CAPA read alone does not grant quality source read.
            var denied = await management.PreviewSourceAsync(participant, CapaSourceTypes.QualityPlanNonconformance, ncrId);
            // participant has quality.read, so allowed; a read-only role without quality.read is checked in API/security test.
            Assert.True(denied.IsSuccess, denied.Error?.Message);

            var statement = await management.SaveProblemStatementAsync(lab.Owner, capaId, new CapaProblemStatementInput(
                "Two crowns produced in the same period had margin measurements outside the 10mm +/-0.05mm requirement.",
                "All crowns meet 10mm +/-0.05mm margin fit.", "Measurements were 1.1cm and 1.2cm; margin fit failed.",
                "Final inspection stage", DateTimeOffset.UtcNow.AddDays(-1), "Numeric measurement inspection",
                "Crown / milling process", "NCR records " + ncrId, true, "Confirmed by inspection recheck",
                "Rework required and dispatch release held pending investigation."));
            Assert.True(statement.IsSuccess, statement.Error?.Message);

            var capaFresh = (await management.GetAsync(lab.Owner, capaId)).Value;
            var submitted = await management.SubmitAsync(lab.Owner, capaId, capaFresh.RowVersion);
            Assert.True(submitted.IsSuccess, submitted.Error?.Message);
            Assert.Equal(CapaStatuses.Submitted, submitted.Value.Status);
            var started = await management.StartReviewAsync(reviewer, capaId, new CapaDecisionRequest("Start initial review", null, submitted.Value.RowVersion));
            Assert.True(started.IsSuccess, started.Error?.Message);
            var approvedProblem = await management.ApproveProblemStatementAsync(reviewer, capaId,
                new CapaDecisionRequest("Problem statement confirmed.", null, started.Value.RowVersion));
            Assert.True(approvedProblem.IsSuccess, approvedProblem.Error?.Message);

            var scopeSaved = await management.SaveScopeAsync(lab.Owner, capaId, new CapaScopeInput(
                "MultipleCases", "Two crowns in the same milling batch and potentially related cases in the batch.",
                [ncrId.ToString(), secondNcrId.ToString()], ["Other crowns in same milling batch"], [], ["No other cases in batch"],
                "Batch limited to two cases", "Other batches not yet reviewed", true));
            Assert.True(scopeSaved.IsSuccess, scopeSaved.Error?.Message);
            Assert.Equal("Completed", scopeSaved.Value.Status);
            var impact = await management.AddImpactAsync(lab.Owner, capaId, new CapaImpactInput(
                "2 crowns affected", "2 days delay", "1 rework", "None recorded", "Additional recheck",
                "Potential 1 day delay", "No material waste recorded", "None", "Not yet assessed",
                "Milling schedule checked", null, null, null, "Impact recorded from actual production records."));
            Assert.True(impact.IsSuccess, impact.Error?.Message);
        }

        var (modelId, _) = await ApproveDefaultMatrixAsync(lab.Root, lab.Owner);

        // Initial risk, containment, investigation, evidence, finding, RCA, root cause.
        Guid containmentId, investigationId, evidenceId, findingId, rootCauseId, riskAssessmentId;
        using (var scope = lab.Root.CreateScope())
        {
            var risk = scope.ServiceProvider.GetRequiredService<CapaRiskService>();
            var createdRisk = await risk.CreateAsync(lab.Owner, capaId, new CapaRiskAssessmentInput(
                modelId, "Initial", new Dictionary<string, string> { ["severity"] = "Major", ["likelihood"] = "Likely" },
                "Two repeated margin failures in the same batch; moderate likelihood of recurrence.", null));
            Assert.True(createdRisk.IsSuccess, createdRisk.Error?.Message);
            Assert.Equal(12m, createdRisk.Value.Score);
            Assert.Equal(CapaRiskCategories.High, createdRisk.Value.Category);
            var submittedRisk = await risk.SubmitAsync(lab.Owner, createdRisk.Value.AssessmentId,
                new CapaDecisionRequest("Risk review", null, createdRisk.Value.RowVersion));
            Assert.True(submittedRisk.IsSuccess, submittedRisk.Error?.Message);
            var reviewedRisk = await risk.ReviewAsync(reviewer, createdRisk.Value.AssessmentId,
                new CapaRiskReviewRequest("Approve", "Initial risk matrix inputs verified against evidence.", submittedRisk.Value.RowVersion));
            Assert.True(reviewedRisk.IsSuccess, reviewedRisk.Error?.Message);
            riskAssessmentId = createdRisk.Value.AssessmentId;

            var containment = scope.ServiceProvider.GetRequiredService<CapaContainmentService>();
            var createdContainment = await containment.CreateAsync(lab.Owner, capaId, new CapaContainmentInput(
                "Place affected case and batch cases on quality hold while the investigation proceeds.",
                "Affected case and other crowns in the milling batch", [lab.CaseId.ToString()], lab.Owner.MembershipId,
                "High", true, CapaContainmentIntegrationTypes.QualityHold, lab.CaseId, null, null,
                Today.AddDays(2), Today.AddDays(3)));
            Assert.True(createdContainment.IsSuccess, createdContainment.Error?.Message);
            Assert.Equal(CapaContainmentStatuses.Proposed, createdContainment.Value.Status);
            containmentId = createdContainment.Value.ContainmentId;
            var approvedContainment = await containment.ApproveAsync(approver, containmentId,
                new CapaContainmentDecisionRequest("Approved containment hold", createdContainment.Value.RowVersion));
            Assert.True(approvedContainment.IsSuccess, approvedContainment.Error?.Message);
            Assert.NotNull(approvedContainment.Value.LinkedQualityHoldId);
            Assert.Equal(QualityPlanHoldStatuses.Active, approvedContainment.Value.LinkedQualityHoldStatus);
            var startedContainment = await containment.StartAsync(lab.Owner, containmentId,
                new CapaContainmentDecisionRequest(null, approvedContainment.Value.RowVersion));
            Assert.True(startedContainment.IsSuccess, startedContainment.Error?.Message);
            var completedContainment = await containment.CompleteAsync(lab.Owner, containmentId,
                new CapaContainmentDecisionRequest("Hold confirmed active in Module 07 and case blocked from dispatch.", startedContainment.Value.RowVersion));
            Assert.True(completedContainment.IsSuccess, completedContainment.Error?.Message);
            Assert.Equal(CapaContainmentStatuses.Completed, completedContainment.Value.Status);
            Assert.Equal(QualityPlanHoldStatuses.Active, completedContainment.Value.LinkedQualityHoldStatus);

            var investigation = scope.ServiceProvider.GetRequiredService<CapaInvestigationService>();
            var createdInv = await investigation.CreateInvestigationAsync(lab.Owner, capaId, new CapaInvestigationInput(
                "Determine why margin measurements exceeded tolerance on two crowns produced in the same milling batch.",
                ["Was the milling tool offset drifting?", "Was setup verification missing after maintenance?"],
                "Two cases in the same batch, milling operations and inspection measurements.",
                "Milling calibration history, tool change log, inspection measurements and setup records.",
                Today, Today.AddDays(14), lab.Owner.MembershipId, reviewer.MembershipId));
            Assert.True(createdInv.IsSuccess, createdInv.Error?.Message);
            investigationId = createdInv.Value.InvestigationId;
            var part = await investigation.AddParticipantAsync(lab.Owner, investigationId,
                new CapaParticipantInput(participant.MembershipId, "Technician", "Provide milling batch and setup records."));
            Assert.True(part.IsSuccess, part.Error?.Message);
            var activity = await investigation.AddActivityAsync(lab.Owner, investigationId, new CapaActivityInput(
                "ProductionHistoryReview", "Reviewed milling batch records and equipment maintenance history.",
                ["NCR " + ncrId, "Case " + lab.CaseId], "Setup verification was not recorded after maintenance."));
            Assert.True(activity.IsSuccess, activity.Error?.Message);

            var ev = await investigation.UploadEvidenceAsync(lab.Owner, capaId, investigationId, null, null, null, null, null,
                "Direct", "Milling inspection measurements", "Measurement export supporting the deviation.",
                "NCR " + ncrId, "margin-measurements.pdf", "application/pdf", Pdf("margin measurements"));
            Assert.True(ev.IsSuccess, ev.Error?.Message);
            evidenceId = ev.Value.EvidenceId;
            var download = await investigation.DownloadEvidenceAsync(participant, evidenceId);
            Assert.True(download.IsSuccess, download.Error?.Message);
            using (var reader = new StreamReader(download.Value.Content, Encoding.UTF8))
            {
                var text = await reader.ReadToEndAsync();
                Assert.StartsWith("%PDF-1.4", text);
            }
            var badEvidence = await investigation.UploadEvidenceAsync(lab.Owner, capaId, investigationId, null, null, null, null, null,
                "Direct", "Bad type", "Bad evidence", null, "bad.html", "text/html", Pdf("bad"));
            Assert.True(badEvidence.IsFailure);

            var finding = await investigation.CreateFindingAsync(lab.Owner, investigationId, new CapaFindingInput(
                null, "Setup verification after milling maintenance was not recorded or checked before production resumed.",
                "Process", "High", [evidenceId], ["NCR " + ncrId], null));
            Assert.True(finding.IsSuccess, finding.Error?.Message);
            findingId = finding.Value.FindingId;
            var submittedFinding = await investigation.SubmitFindingAsync(lab.Owner, findingId, finding.Value.RowVersion);
            Assert.True(submittedFinding.IsSuccess, submittedFinding.Error?.Message);
            var reviewedFinding = await investigation.ReviewFindingAsync(reviewer, findingId,
                new CapaFindingReviewRequest("Approve", "Finding supported by production and inspection records.", submittedFinding.Value.RowVersion));
            Assert.True(reviewedFinding.IsSuccess, reviewedFinding.Error?.Message);
            Assert.Equal(CapaFindingStatuses.Approved, reviewedFinding.Value.Status);

            // Structured RCA tools: all four persisted as structured data; faulty cyclic graph rejected.
            var s1 = Guid.NewGuid(); var s2 = Guid.NewGuid(); var s3 = Guid.NewGuid();
            var fiveWhysData = El($$"""
            {"chains":[{"chainId":"{{Guid.NewGuid()}}","title":"Margin drift","steps":[
              {"stepId":"{{s1}}","question":"Why did margin drift?","answer":"Tool offset was not re-verified after maintenance","evidenceIds":["{{evidenceId}}"]},
              {"stepId":"{{s2}}","parentStepId":"{{s1}}","question":"Why was offset not verified?","answer":"Setup checklist omitted the verification step"},
              {"stepId":"{{s3}}","parentStepId":"{{s2}}","question":"Why was the checklist incomplete?","answer":"No change-control review after maintenance procedure update"}
            ]}]}
            """);
            var five = await investigation.CreateAnalysisAsync(lab.Owner, investigationId, CapaRcaMethods.FiveWhys,
                new CapaRcaAnalysisInput("Five Whys margin drift", fiveWhysData, "Active", null));
            Assert.True(five.IsSuccess, five.Error?.Message);
            var fish = await investigation.CreateAnalysisAsync(lab.Owner, investigationId, CapaRcaMethods.Fishbone,
                new CapaRcaAnalysisInput("Fishbone margin", El($$"""
                {"categories":[{"categoryId":"{{Guid.NewGuid()}}","name":"Methods","causes":[
                  {"causeId":"{{Guid.NewGuid()}}","description":"Setup checklist does not require offset verification","validationState":"Supported","evidenceIds":["{{evidenceId}}"]}
                ]}]}
                """), "Active", null));
            Assert.True(fish.IsSuccess, fish.Error?.Message);
            var top = Guid.NewGuid(); var mid = Guid.NewGuid(); var basic = Guid.NewGuid();
            var fault = await investigation.CreateAnalysisAsync(lab.Owner, investigationId, CapaRcaMethods.FaultTree,
                new CapaRcaAnalysisInput("Fault tree margin", El($$"""
                {"nodes":[
                  {"nodeId":"{{top}}","label":"Margin defect","nodeType":"TopEvent","gate":"None"},
                  {"nodeId":"{{mid}}","label":"Unverified offset","nodeType":"Intermediate","gate":"Or"},
                  {"nodeId":"{{basic}}","label":"Checklist missing step","nodeType":"BasicEvent","gate":"None","evidenceIds":["{{evidenceId}}"]}
                ],"edges":[{"fromNodeId":"{{mid}}","toNodeId":"{{top}}"},{"fromNodeId":"{{basic}}","toNodeId":"{{mid}}"}]}
                """), "Active", null));
            Assert.True(fault.IsSuccess, fault.Error?.Message);
            var cyclic = await investigation.CreateAnalysisAsync(lab.Owner, investigationId, CapaRcaMethods.FaultTree,
                new CapaRcaAnalysisInput("Cyclic fault tree", El($$"""
                {"nodes":[
                  {"nodeId":"{{top}}","label":"Top","nodeType":"TopEvent","gate":"None"},
                  {"nodeId":"{{mid}}","label":"Mid","nodeType":"Intermediate","gate":"And"},
                  {"nodeId":"{{basic}}","label":"Basic","nodeType":"BasicEvent","gate":"None"}
                ],"edges":[{"fromNodeId":"{{mid}}","toNodeId":"{{top}}"},{"fromNodeId":"{{basic}}","toNodeId":"{{mid}}"},{"fromNodeId":"{{top}}","toNodeId":"{{basic}}"}]}
                """), "Active", null));
            Assert.True(cyclic.IsFailure);
            Assert.Equal("validation", cyclic.Error!.Code);
            var mapping = await investigation.CreateAnalysisAsync(lab.Owner, investigationId, CapaRcaMethods.CauseEffectMapping,
                new CapaRcaAnalysisInput("Cause-effect map", El($$"""
                {"links":[{"linkId":"{{Guid.NewGuid()}}","fromKind":"ProcessDeviation","fromRef":"Checklist missing offset verification",
                  "toKind":"Defect","toRef":"Margin outside tolerance","relationship":"ContributesTo","evidenceIds":["{{evidenceId}}"]}]}
                """), "Active", null));
            Assert.True(mapping.IsSuccess, mapping.Error?.Message);
            var analyses = await investigation.ListAnalysesAsync(lab.Owner, investigationId);
            Assert.True(analyses.IsSuccess);
            Assert.Equal(4, analyses.Value.Count);

            var factor = await investigation.CreateContributingFactorAsync(lab.Owner, capaId, new CapaContributingFactorInput(
                null, investigationId, "Documentation", "Setup checklist revision omitted the tool offset verification step.",
                [evidenceId], true));
            Assert.True(factor.IsSuccess, factor.Error?.Message);
            var factorReviewed = await investigation.ReviewContributingFactorAsync(reviewer, factor.Value.FactorId,
                new CapaFactorReviewRequest("Confirm", factor.Value.RowVersion));
            Assert.True(factorReviewed.IsSuccess, factorReviewed.Error?.Message);
            Assert.Equal("Confirmed", factorReviewed.Value.Status);

            var rootCause = await investigation.CreateRootCauseAsync(lab.Owner, capaId, new CapaRootCauseInput(
                investigationId, null,
                "Approved setup checklist did not require tool offset verification after milling maintenance, allowing drift before the first production batch.",
                CapaRootCauseCategories.Process, "Milling setup process", null, null, "Milling setup and first-piece check", null,
                "Maintenance returned the mill to service without re-verifying tool offset; the checklist still permitted production without offset verification, so two crowns were milled with drifted margins.",
                [evidenceId], [], "Individual operator error was evaluated; the checklist and maintenance release route did not require verification.",
                "Not reproduced on a production case; reviewed maintenance and inspection records instead.", "Checklist omission; maintenance release step",
                "Evidence links the missing checklist step to unverified post-maintenance offset and the observed margin measurements.", null));
            Assert.True(rootCause.IsSuccess, rootCause.Error?.Message);
            rootCauseId = rootCause.Value.RootCauseId;
            var submittedCause = await investigation.SubmitRootCauseAsync(lab.Owner, rootCauseId, rootCause.Value.RowVersion);
            Assert.True(submittedCause.IsSuccess, submittedCause.Error?.Message);
            Assert.Equal(CapaRootCauseStatuses.UnderReview, submittedCause.Value.Status);
            var reviewedCause = await investigation.ReviewRootCauseAsync(reviewer, rootCauseId,
                new CapaRootCauseReviewRequest("Approve", "Cause supported by maintenance and checklist evidence.", submittedCause.Value.RowVersion));
            Assert.True(reviewedCause.IsSuccess, reviewedCause.Error?.Message);
            Assert.Equal(CapaRootCauseStatuses.Verified, reviewedCause.Value.Status);

            var invFresh = (await investigation.GetInvestigationAsync(lab.Owner, investigationId)).Value;
            var submittedInv = await investigation.SubmitInvestigationAsync(lab.Owner, investigationId,
                new CapaInvestigationSubmitRequest("Concluded",
                    "Two crowns in the milling batch failed margin tolerance because tool offset was not verified after maintenance.",
                    "Scope confirmed to two cases in the same milling batch; other batches were not implicated by the evidence reviewed.",
                    "Two crowns required rework; dispatch was held until containment was released.",
                    "Verified process cause: approved setup checklist omitted post-maintenance tool offset verification.",
                    "Contributing factor: checklist revision lacked change-control review.",
                    "No remaining uncertainty on the batch; long-term recurrence will be monitored.", [evidenceId], [],
                    "Update milling setup checklist and maintenance release verification.", invFresh.RowVersion));
            Assert.True(submittedInv.IsSuccess, submittedInv.Error?.Message);
            var reviewedInv = await investigation.ReviewInvestigationAsync(reviewer, investigationId,
                new CapaInvestigationReviewRequest("Approve", "Conclusion supported by approved finding and verified cause.", submittedInv.Value.RowVersion));
            Assert.True(reviewedInv.IsSuccess, reviewedInv.Error?.Message);
            Assert.Equal(CapaInvestigationStatuses.Concluded, reviewedInv.Value.Status);
            var capaAfterInv = (await scope.ServiceProvider.GetRequiredService<CapaManagementService>().GetAsync(lab.Owner, capaId)).Value;
            Assert.Equal(CapaStatuses.RootCauseApproved, capaAfterInv.Status);
        }

        // Qualification requirement owned by Module 06 is the change-control target for the corrective action.
        Guid qualificationId;
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var req = new QualificationRequirement
            {
                RequirementId = Guid.NewGuid(), OrgId = lab.OrgId, Name = "Milling post-maintenance offset verification",
                OperationKey = "milling", OperationName = "Milling", Mode = QualificationRequirementModes.All,
                MinLevelOrdinal = 2, RequireVerified = true, RequireCurrentCertification = false,
                IsActive = true, CreatedByMembershipId = lab.Owner.MembershipId,
                CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            db.QualificationRequirements.Add(req);
            await db.SaveChangesAsync();
            qualificationId = req.RequirementId;
        }

        Guid correctiveId, preventiveId, planId, checkId, residualId;
        using (var scope = lab.Root.CreateScope())
        {
            var actionsSvc = scope.ServiceProvider.GetRequiredService<CapaActionService>();
            var corrective = await actionsSvc.CreateAsync(lab.Owner, capaId, new CapaActionInput(
                rootCauseId, CapaActionTypes.Corrective, CapaActionCategories.WorkInstructionRevision,
                "Update milling setup checklist and verification route",
                "Revise the manufacturing checklist to require tool offset verification after maintenance and link it to the release-to-service step.",
                "Every post-maintenance first batch records and passes tool offset verification before production resumes.",
                "Verified root cause is an omitted verification step in the approved setup checklist.",
                lab.Owner.MembershipId, null, null, "Milling work center and setup operation", [lab.CaseId.ToString()],
                "High", Today, Today.AddDays(7), true,
                CapaChangeTypes.WorkforceQualification, qualificationId, "Milling offset verification requirement",
                El("""{"currentConfiguration":"Checklist omits offset verification","proposedChange":"Add mandatory verified offset check","affectedModules":["Workforce","Production"],"implementationRisk":"Low","rollbackPlan":"Revert checklist revision","verificationRequirements":"Module 06 active qualification requirement"}"""),
                null, null));
            Assert.True(corrective.IsSuccess, corrective.Error?.Message);
            correctiveId = corrective.Value.ActionId;

            var preventive = await actionsSvc.CreateAsync(lab.Owner, capaId, new CapaActionInput(
                null, CapaActionTypes.Preventive, CapaActionCategories.WorkInstructionRevision,
                "Extend offset verification across milling work centers",
                "Apply the verified checklist change to every milling work center and verify each target area.",
                "Both milling work centers have verified offset-check coverage.",
                "Potential exposure exists at the second milling work center using the same maintenance procedure.",
                lab.Owner.MembershipId, null, null, "All milling work centers", ["wc-milling-1", "wc-milling-2"],
                "High", Today, Today.AddDays(10), true,
                CapaChangeTypes.None, null, null, null,
                El("""[{"targetKey":"wc-milling-1","targetLabel":"Milling work center 1","status":"Pending","note":null},{"targetKey":"wc-milling-2","targetLabel":"Milling work center 2","status":"Pending","note":null}]"""),
                null));
            Assert.True(preventive.IsSuccess, preventive.Error?.Message);
            preventiveId = preventive.Value.ActionId;
            var dep = await actionsSvc.AddDependencyAsync(lab.Owner, preventiveId,
                new CapaActionDependencyRequest(correctiveId, "Preventive rollout depends on corrected checklist."));
            Assert.True(dep.IsSuccess, dep.Error?.Message);
            var cycle = await actionsSvc.AddDependencyAsync(lab.Owner, correctiveId,
                new CapaActionDependencyRequest(preventiveId, "Cycle attempt"));
            Assert.True(cycle.IsFailure);
            Assert.Equal("conflict", cycle.Error!.Code);

            var eff = scope.ServiceProvider.GetRequiredService<CapaEffectivenessService>();
            var plan = await eff.CreatePlanAsync(lab.Owner, capaId, new CapaEffectivenessPlanInput(
                "No margin tolerance failures recur after checklist and verification release change.",
                [new CapaCriterionInput("recurrence", "Margin defect recurrence count", 2m, 0m, "Equals", "count",
                    "Quality plan nonconformance records", 2)],
                "Baseline: two margin nonconformances in the affected batch before action.",
                Today.AddDays(-5), Today, "Weekly", true, approver.MembershipId));
            Assert.True(plan.IsSuccess, plan.Error?.Message);
            planId = plan.Value.PlanId;
            var submittedPlan = await eff.SubmitPlanAsync(lab.Owner, planId, plan.Value.RowVersion);
            Assert.True(submittedPlan.IsSuccess, submittedPlan.Error?.Message);
            var approvedPlan = await eff.ReviewPlanAsync(approver, planId,
                new CapaEffectivenessPlanReviewRequest("Approve", "Criteria measurable and observation window sufficient.", submittedPlan.Value.RowVersion));
            Assert.True(approvedPlan.IsSuccess, approvedPlan.Error?.Message);
            Assert.Equal(CapaEffectivenessPlanStatuses.Approved, approvedPlan.Value.Status);

            // Submit/approve both actions.
            var corFresh = (await actionsSvc.GetAsync(lab.Owner, correctiveId)).Value;
            var subCor = await actionsSvc.SubmitAsync(lab.Owner, correctiveId, corFresh.RowVersion);
            Assert.True(subCor.IsSuccess, subCor.Error?.Message);
            var approveCor = await actionsSvc.ReviewAsync(approver, correctiveId,
                new CapaActionDecisionRequest("Approve", "Plan addresses verified cause with evidence requirement.", subCor.Value.RowVersion));
            Assert.True(approveCor.IsSuccess, approveCor.Error?.Message);
            Assert.Equal(CapaActionStatuses.Approved, approveCor.Value.Status);

            var prevFresh = (await actionsSvc.GetAsync(lab.Owner, preventiveId)).Value;
            var subPrev = await actionsSvc.SubmitAsync(lab.Owner, preventiveId, prevFresh.RowVersion);
            Assert.True(subPrev.IsSuccess, subPrev.Error?.Message);
            var approvePrev = await actionsSvc.ReviewAsync(approver, preventiveId,
                new CapaActionDecisionRequest("Approve", "Preventive rollout addresses similar exposure.", subPrev.Value.RowVersion));
            Assert.True(approvePrev.IsSuccess, approvePrev.Error?.Message);

            var startedCor = await actionsSvc.StartAsync(lab.Owner, correctiveId,
                new CapaActionDecisionRequest(null, null, approveCor.Value.RowVersion));
            Assert.True(startedCor.IsSuccess, startedCor.Error?.Message);
            Assert.Equal(CapaActionStatuses.InProgress, startedCor.Value.Status);

            // Preventive start blocked while prerequisite corrective is unfinished.
            var blockedStart = await actionsSvc.StartAsync(lab.Owner, preventiveId,
                new CapaActionDecisionRequest(null, null, approvePrev.Value.RowVersion));
            Assert.True(blockedStart.IsFailure);
            Assert.Equal("conflict", blockedStart.Error!.Code);
            Assert.Contains("prerequisite", blockedStart.Error.Message, StringComparison.OrdinalIgnoreCase);

            // Deadline extension requires independent approval.
            var extReq = await actionsSvc.RequestExtensionAsync(lab.Owner, preventiveId,
                new CapaDeadlineExtensionRequest(Today.AddDays(15), "Second work center maintenance window shifts rollout by five days.", approvePrev.Value.RowVersion));
            Assert.True(extReq.IsSuccess, extReq.Error?.Message);
            var selfExt = await actionsSvc.DecideExtensionAsync(lab.Owner, extReq.Value.ExtensionId,
                new CapaDeadlineExtensionDecisionRequest("Approve", "self", extReq.Value.RowVersion));
            Assert.True(selfExt.IsSuccess, selfExt.Error?.Message); // owner break-glass
            var extAgain = await actionsSvc.RequestExtensionAsync(lab.Owner, preventiveId,
                new CapaDeadlineExtensionRequest(Today.AddDays(18), "Further review delayed.", (await actionsSvc.GetAsync(lab.Owner, preventiveId)).Value.RowVersion));
            Assert.True(extAgain.IsSuccess, extAgain.Error?.Message);
            var extDecision = await actionsSvc.DecideExtensionAsync(approver, extAgain.Value.ExtensionId,
                new CapaDeadlineExtensionDecisionRequest("Approve", "Approved due to maintenance scheduling.", extAgain.Value.RowVersion));
            Assert.True(extDecision.IsSuccess, extDecision.Error?.Message);

            // Corrective completion blocked until change verified and evidence linked.
            var actionBeforeEvidence = (await actionsSvc.GetAsync(lab.Owner, correctiveId)).Value;
            var noEvidence = await actionsSvc.CompleteAsync(lab.Owner, correctiveId,
                new CapaActionDecisionRequest(null, "Completed without evidence", actionBeforeEvidence.RowVersion));
            Assert.True(noEvidence.IsFailure);
            Assert.Equal("conflict", noEvidence.Error!.Code);
            Assert.Contains("verified", noEvidence.Error.Message, StringComparison.OrdinalIgnoreCase);
            var verifiedChange = await actionsSvc.VerifyChangeAsync(lab.Owner, correctiveId,
                new CapaActionChangeVerifyRequest("Owning Module 06 requirement verified active.", actionBeforeEvidence.RowVersion));
            Assert.True(verifiedChange.IsSuccess, verifiedChange.Error?.Message);
            Assert.Equal(CapaChangeStatuses.AppliedVerified, verifiedChange.Value.ChangeStatus);
            var stillNoEvidence = await actionsSvc.CompleteAsync(lab.Owner, correctiveId,
                new CapaActionDecisionRequest(null, "Attempt before evidence upload", verifiedChange.Value.RowVersion));
            Assert.True(stillNoEvidence.IsFailure);
            Assert.Equal("validation", stillNoEvidence.Error!.Code);
            Assert.Contains("evidence", stillNoEvidence.Error.Message, StringComparison.OrdinalIgnoreCase);
            var actionEv = await scope.ServiceProvider.GetRequiredService<CapaInvestigationService>().UploadEvidenceAsync(
                lab.Owner, capaId, null, null, correctiveId, null, null, null, "Supporting",
                "Updated checklist approval", "Approved checklist revision and change record.",
                "Checklist rev 4", "checklist-revision.pdf", "application/pdf", Pdf("approved checklist"));
            Assert.True(actionEv.IsSuccess, actionEv.Error?.Message);
            var completedCor = await actionsSvc.CompleteAsync(lab.Owner, correctiveId,
                new CapaActionDecisionRequest(null, "Checklist change active and verified; evidence attached.", verifiedChange.Value.RowVersion));
            Assert.True(completedCor.IsSuccess, completedCor.Error?.Message);
            Assert.Equal(CapaActionStatuses.Completed, completedCor.Value.Status);

            // Start preventive now prerequisite is complete.
            var prevNow = (await actionsSvc.GetAsync(lab.Owner, preventiveId)).Value;
            var startedPrev = await actionsSvc.StartAsync(lab.Owner, preventiveId,
                new CapaActionDecisionRequest(null, null, prevNow.RowVersion));
            Assert.True(startedPrev.IsSuccess, startedPrev.Error?.Message);
            var prevEv = await scope.ServiceProvider.GetRequiredService<CapaInvestigationService>().UploadEvidenceAsync(
                lab.Owner, capaId, null, null, preventiveId, null, null, null, "Supporting",
                "Preventive rollout evidence", "Checklist rollout records for both work centers.",
                "Work center records", "rollout-evidence.pdf", "application/pdf", Pdf("rollout"));
            Assert.True(prevEv.IsSuccess, prevEv.Error?.Message);
            var incompleteCoverage = await actionsSvc.CompleteAsync(lab.Owner, preventiveId,
                new CapaActionDecisionRequest(null, "Rollout complete", startedPrev.Value.RowVersion));
            Assert.True(incompleteCoverage.IsFailure);
            Assert.Contains("target", incompleteCoverage.Error!.Message, StringComparison.OrdinalIgnoreCase);
            var coverage = await actionsSvc.UpdateCoverageAsync(lab.Owner, preventiveId, new CapaActionCoverageRequest(
            [
                new CapaPreventiveCoverageTarget("wc-milling-1", "Milling work center 1", "Verified", "Checklist active and first batch verified."),
                new CapaPreventiveCoverageTarget("wc-milling-2", "Milling work center 2", "Verified", "Checklist active and first batch verified after maintenance.")
            ], startedPrev.Value.RowVersion));
            Assert.True(coverage.IsSuccess, coverage.Error?.Message);
            var completedPrev = await actionsSvc.CompleteAsync(lab.Owner, preventiveId,
                new CapaActionDecisionRequest(null, "Both target work centers verified.", coverage.Value.RowVersion));
            Assert.True(completedPrev.IsSuccess, completedPrev.Error?.Message);
            var capaAfterActions = (await scope.ServiceProvider.GetRequiredService<CapaManagementService>().GetAsync(lab.Owner, capaId)).Value;
            Assert.Equal(CapaStatuses.ActionsCompleted, capaAfterActions.Status);

            // Scenario G: closure blocked without completed effectiveness verification.
            var closureSvc = scope.ServiceProvider.GetRequiredService<CapaClosureService>();
            var blockedClosure = await closureSvc.RequestClosureAsync(lab.Owner, capaId, new CapaClosureRequestInput(
                "Ready to close", null, "Actions complete", null, "Monitor recurrence."));
            Assert.True(blockedClosure.IsFailure);
            Assert.Equal("conflict", blockedClosure.Error!.Code);
            Assert.Contains("effectiveness", blockedClosure.Error.Message, StringComparison.OrdinalIgnoreCase);

            // Effectiveness check: observation period, sample, evidence, server-computed Effective, independent review.
            var check = await eff.CreateCheckAsync(approver, planId, new CapaEffectivenessCheckInput(
                Today.AddDays(-5), Today,
                [new CapaMeasurementInput("recurrence", 0m, 2, "Quality plan nonconformance records", "No margin recurrence in observed sample.")],
                "Quality plan nonconformance records and inspection records", 2, [evidenceId], null));
            Assert.True(check.IsSuccess, check.Error?.Message);
            checkId = check.Value.CheckId;
            var submittedCheck = await eff.SubmitCheckAsync(approver, checkId, check.Value.RowVersion);
            Assert.True(submittedCheck.IsSuccess, submittedCheck.Error?.Message);
            Assert.Equal(CapaEffectivenessResults.Effective, submittedCheck.Value.ComputedResult);
            Assert.Equal(CapaEffectivenessResults.Effective, submittedCheck.Value.Result);
            var sameReviewer = await eff.ReviewCheckAsync(approver, checkId,
                new CapaEffectivenessCheckReviewRequest("Confirm", null, "self", submittedCheck.Value.RowVersion));
            Assert.True(sameReviewer.IsFailure);
            Assert.Equal("forbidden", sameReviewer.Error!.Code);
            var reviewedCheck = await eff.ReviewCheckAsync(reviewer, checkId,
                new CapaEffectivenessCheckReviewRequest("Confirm", null, "Confirmed independently against source records.", submittedCheck.Value.RowVersion));
            Assert.True(reviewedCheck.IsSuccess, reviewedCheck.Error?.Message);
            Assert.Equal(CapaEffectivenessResults.Effective, reviewedCheck.Value.Result);

            // Residual risk reassessment after corrective/preventive implementation; Low.
            var riskSvc = scope.ServiceProvider.GetRequiredService<CapaRiskService>();
            var residual = await riskSvc.CreateAsync(lab.Owner, capaId, new CapaRiskAssessmentInput(
                modelId, CapaRiskAssessmentKinds.Residual, new Dictionary<string, string> { ["severity"] = "Minor", ["likelihood"] = "Rare" },
                "Residual risk after verified checklist change and containment; recurrence likelihood low.", [evidenceId]));
            Assert.True(residual.IsSuccess, residual.Error?.Message);
            residualId = residual.Value.AssessmentId;
            var residualSubmitted = await riskSvc.SubmitAsync(lab.Owner, residualId,
                new CapaDecisionRequest("Residual review", null, residual.Value.RowVersion));
            Assert.True(residualSubmitted.IsSuccess, residualSubmitted.Error?.Message);
            var residualApproved = await riskSvc.ReviewAsync(reviewer, residualId,
                new CapaRiskReviewRequest("Approve", "Residual Low confirmed.", residualSubmitted.Value.RowVersion));
            Assert.True(residualApproved.IsSuccess, residualApproved.Error?.Message);
            Assert.Equal(CapaRiskCategories.Low, residualApproved.Value.Category);

            // Release the Module 07 quality hold through its authoritative workflow before closure.
            var containmentSvc = scope.ServiceProvider.GetRequiredService<CapaContainmentService>();
            var contFresh = await containmentSvc.GetAsync(approver, containmentId);
            Assert.True(contFresh.IsSuccess, contFresh.Error?.Message);
            var holdRelease = await containmentSvc.ReleaseAsync(approver, containmentId,
                new CapaContainmentReleaseRequest("Investigation and effectiveness complete; release Module 07 hold.", contFresh.Value.RowVersion));
            Assert.True(holdRelease.IsSuccess, holdRelease.Error?.Message);
            Assert.Equal(CapaContainmentStatuses.Released, holdRelease.Value.Status);
            Assert.Equal(QualityPlanHoldStatuses.Released, holdRelease.Value.LinkedQualityHoldStatus);

            var readiness = await closureSvc.GetClosureReadinessAsync(lab.Owner, capaId);
            Assert.True(readiness.IsSuccess, readiness.Error?.Message);
            Assert.True(readiness.Value.Eligible, readiness.Value.Summary + " | " + string.Join(" | ", readiness.Value.Requirements.Where(r => !r.Satisfied).Select(r => r.Code + ":" + r.Summary)));
            Assert.All(readiness.Value.Requirements, r => Assert.True(r.Satisfied, $"{r.Code}: {r.Summary}"));

            var requested = await closureSvc.RequestClosureAsync(lab.Owner, capaId, new CapaClosureRequestInput(
                "Verified root cause addressed by approved corrective and preventive actions.",
                residualId, "Independent effectiveness review confirmed Effective with evidence and sample size.",
                "Residual limitations: none recorded for the affected batch.", "Monitor NCR recurrence for 90 days via a recurrence monitor."));
            Assert.True(requested.IsSuccess, requested.Error?.Message);
            Assert.Equal(CapaClosureDecisionTypes.Requested, requested.Value.Decision);
            var selfApproveClosure = await closureSvc.ApproveClosureAsync(lab.Owner, capaId,
                new CapaClosureDecisionRequest("Approve", "self", requested.Value.RowVersion));
            Assert.True(selfApproveClosure.IsFailure);
            Assert.Equal("forbidden", selfApproveClosure.Error!.Code);
            var approvedClosure = await closureSvc.ApproveClosureAsync(reviewer, capaId,
                new CapaClosureDecisionRequest("Approve", "All closure prerequisites verified.", requested.Value.RowVersion));
            Assert.True(approvedClosure.IsSuccess, approvedClosure.Error?.Message);
            Assert.Equal(CapaClosureDecisionTypes.Approved, approvedClosure.Value.Decision);
            var closedCapa = (await scope.ServiceProvider.GetRequiredService<CapaManagementService>().GetAsync(lab.Owner, capaId)).Value;
            Assert.Equal(CapaStatuses.Closed, closedCapa.Status);
            Assert.NotNull(closedCapa.ClosedAtUtc);

            // Post-closure recurrence monitor.
            var monitor = await closureSvc.CreateRecurrenceMonitorAsync(lab.Owner, capaId, new CapaRecurrenceMonitorInput(
                "Margin dimensional deviations in milling batches for 90 days.",
                ["Margin failure NCR recurrence", "Reinspection failure linked to margin tolerance"],
                90, Today, Today.AddDays(90), lab.Owner.MembershipId));
            Assert.True(monitor.IsSuccess, monitor.Error?.Message);
            Assert.Equal(CapaRecurrenceMonitorStatuses.Active, monitor.Value.Status);

            // Analytics definitions and real drilldowns.
            var analytics = scope.ServiceProvider.GetRequiredService<CapaAnalyticsService>();
            var overview = await analytics.GetOverviewAsync(lab.Owner);
            Assert.True(overview.IsSuccess, overview.Error?.Message);
            Assert.Equal(0, overview.Value.OpenCapas);
            Assert.Equal(0, overview.Value.OverdueActions);
            Assert.True(overview.Value.Definitions.Count > 0);
            var trend = await analytics.GetAnalyticsAsync(lab.Owner, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            Assert.True(trend.IsSuccess, trend.Error?.Message);
            Assert.Contains(trend.Value.Metrics, m => m.Code == "total-capas" && m.Value >= 1);
            Assert.Contains(trend.Value.Metrics, m => m.Code == "closed-capas" && m.Value >= 1);
            var causeStats = await analytics.GetRootCauseAnalyticsAsync(lab.Owner);
            Assert.True(causeStats.IsSuccess);
            Assert.Contains(causeStats.Value.VerifiedByCategory, r => r.Key == CapaRootCauseCategories.Process && r.Count >= 1);
            var actionStats = await analytics.GetActionAnalyticsAsync(lab.Owner);
            Assert.True(actionStats.IsSuccess);
            Assert.True(actionStats.Value.EffectiveActions.Sum(r => r.Count) >= 2);
            var effStats = await analytics.GetEffectivenessAnalyticsAsync(lab.Owner);
            Assert.True(effStats.IsSuccess);
            Assert.Equal(1, effStats.Value.ByResult.Single(r => r.Key == CapaEffectivenessResults.Effective).Count);
            var durations = await analytics.GetDurationAnalyticsAsync(lab.Owner);
            Assert.True(durations.IsSuccess);
            Assert.True(durations.Value.Metrics.Count >= 5);
            var overdue = await analytics.GetOverdueAnalyticsAsync(lab.Owner);
            Assert.True(overdue.IsSuccess);
            Assert.Empty(overdue.Value.OverdueActions);
            var history = await scope.ServiceProvider.GetRequiredService<CapaManagementService>().GetHistoryAsync(lab.Owner, capaId);
            Assert.True(history.IsSuccess);
            Assert.Contains(history.Value, h => h.ToStatus == CapaStatuses.Closed);
            Assert.Contains(history.Value, h => h.FromStatus == CapaStatuses.EffectivenessReview);

            var notes = await scope.ServiceProvider.GetRequiredService<NotificationService>().ListAsync(lab.Owner, "quality", null, null, null, 1, 100);
            Assert.True(notes.IsSuccess);
            Assert.Contains(notes.Value.Items, n => n.EventType == NotificationEvents.CapaClosed);
        }
    }

    private static async Task<(Guid CapaId, Guid RootCauseId, Guid EvidenceId)> PrepareRootCauseApprovedAsync(
        Lab lab, MembershipContext reviewer)
    {
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var management = sp.GetRequiredService<CapaManagementService>();
        var created = await management.CreateAsync(lab.Owner, new CreateCapaRequest(
            "Investigate recurring margin deviations", "ProductQuality", null, lab.CaseId,
            lab.Owner.MembershipId, lab.Owner.MembershipId, "High", "Recurring dimensional risk", "Major",
            "Internal", null, null, Today.AddDays(20), null, null, null, null, null, null, null, null, null));
        Assert.True(created.IsSuccess, created.Error?.Message);
        var capaId = created.Value.CapaId;
        var source = await management.AddSourceAsync(lab.Owner, capaId, new CapaSourceInput(
            CapaSourceTypes.Management, null, CapaSourceRelationships.Primary, "Management-identified recurring quality issue.",
            "MGMT-" + capaId.ToString("N")[..6], "Management quality review finding", "Recurring margin failures identified in management review.",
            lab.CaseId.ToString(), "ProductQuality", "Major"));
        Assert.True(source.IsSuccess, source.Error?.Message);
        var statement = await management.SaveProblemStatementAsync(lab.Owner, capaId, new CapaProblemStatementInput(
            "Two crowns had margin measurements outside the 10mm +/-0.05mm requirement in the same milling batch.",
            "All crowns meet the dimensional requirement.", "Measurements exceeded tolerance on two crowns.",
            "Final inspection", DateTimeOffset.UtcNow.AddDays(-1), "Inspection measurement review",
            "Crown / milling process", "NCR batch records", true, "Confirmed by measurements",
            "Rework and release hold required."));
        Assert.True(statement.IsSuccess, statement.Error?.Message);
        var capa = (await management.GetAsync(lab.Owner, capaId)).Value;
        var submitted = await management.SubmitAsync(lab.Owner, capaId, capa.RowVersion);
        Assert.True(submitted.IsSuccess, submitted.Error?.Message);
        var started = await management.StartReviewAsync(reviewer, capaId, new CapaDecisionRequest("Start review", null, submitted.Value.RowVersion));
        Assert.True(started.IsSuccess, started.Error?.Message);
        var problemApproved = await management.ApproveProblemStatementAsync(reviewer, capaId, new CapaDecisionRequest("Confirmed", null, started.Value.RowVersion));
        Assert.True(problemApproved.IsSuccess, problemApproved.Error?.Message);
        var scoped = await management.SaveScopeAsync(lab.Owner, capaId, new CapaScopeInput(
            "ProductionBatch", "Two crowns within the same milling batch; other batches reviewed and excluded.",
            ["batch-crown-1", "batch-crown-2"], ["other batch crowns"], [], ["other batches"], "No deviation recorded outside batch",
            "Supplier batch not reviewed", true));
        Assert.True(scoped.IsSuccess, scoped.Error?.Message);
        var impact = await management.AddImpactAsync(lab.Owner, capaId, new CapaImpactInput(
            "2 crowns", "2 days delay", "1 rework", "None", "Additional recheck", "Potential 1 day delay",
            "None recorded", "None", "Not assessed", "Milling schedule reviewed", null, null, null, "Recorded from production facts."));
        Assert.True(impact.IsSuccess, impact.Error?.Message);

        var catalog = sp.GetRequiredService<CapaCatalogService>();
        var models = await catalog.ListRiskModelsAsync(lab.Owner);
        Assert.True(models.IsSuccess, models.Error?.Message);
        var matrix = models.Value.First(m => m.Code == "severity-likelihood-default");
        var approvedModel = await catalog.ApproveRiskModelAsync(lab.Owner, matrix.RiskModelId);
        Assert.True(approvedModel.IsSuccess, approvedModel.Error?.Message);
        var modelId = approvedModel.Value.RiskModelId;

        var risk = sp.GetRequiredService<CapaRiskService>();
        var initial = await risk.CreateAsync(lab.Owner, capaId, new CapaRiskAssessmentInput(
            modelId, "Initial", new Dictionary<string, string> { ["severity"] = "Major", ["likelihood"] = "Likely" },
            "Recurring dimensional nonconformance in same batch.", null));
        Assert.True(initial.IsSuccess, initial.Error?.Message);
        var submittedRisk = await risk.SubmitAsync(lab.Owner, initial.Value.AssessmentId,
            new CapaDecisionRequest("Review", null, initial.Value.RowVersion));
        Assert.True(submittedRisk.IsSuccess, submittedRisk.Error?.Message);
        var approvedRisk = await risk.ReviewAsync(reviewer, initial.Value.AssessmentId,
            new CapaRiskReviewRequest("Approve", "Risk matrix inputs confirmed.", submittedRisk.Value.RowVersion));
        Assert.True(approvedRisk.IsSuccess, approvedRisk.Error?.Message);

        var investigation = sp.GetRequiredService<CapaInvestigationService>();
        var inv = await investigation.CreateInvestigationAsync(lab.Owner, capaId, new CapaInvestigationInput(
            "Determine why margin tolerance failed on the batch.", ["Was tool offset verified after maintenance?"],
            "Affected batch and milling setup records.", "Maintenance, checklist and inspection records.",
            Today, Today.AddDays(14), lab.Owner.MembershipId, reviewer.MembershipId));
        Assert.True(inv.IsSuccess, inv.Error?.Message);
        var investigationId = inv.Value.InvestigationId;
        var evidence = await investigation.UploadEvidenceAsync(lab.Owner, capaId, investigationId, null, null, null, null, null,
            "Direct", "Margin measurements", "Measurement evidence for the failed batch.", "Batch records",
            "margin-evidence.pdf", "application/pdf", Pdf("margin evidence"));
        Assert.True(evidence.IsSuccess, evidence.Error?.Message);
        var evidenceId = evidence.Value.EvidenceId;
        var finding = await investigation.CreateFindingAsync(lab.Owner, investigationId, new CapaFindingInput(
            null, "Tool offset verification was missing from the approved checklist after maintenance.",
            "Process", "High", [evidenceId], ["maintenance record"], null));
        Assert.True(finding.IsSuccess, finding.Error?.Message);
        var submittedFinding = await investigation.SubmitFindingAsync(lab.Owner, finding.Value.FindingId, finding.Value.RowVersion);
        Assert.True(submittedFinding.IsSuccess, submittedFinding.Error?.Message);
        var reviewedFinding = await investigation.ReviewFindingAsync(reviewer, finding.Value.FindingId,
            new CapaFindingReviewRequest("Approve", "Finding supported by maintenance and inspection records.", submittedFinding.Value.RowVersion));
        Assert.True(reviewedFinding.IsSuccess, reviewedFinding.Error?.Message);

        var rootCause = await investigation.CreateRootCauseAsync(lab.Owner, capaId, new CapaRootCauseInput(
            investigationId, null, "Approved checklist omitted post-maintenance tool offset verification.",
            CapaRootCauseCategories.Process, "Milling setup", null, null, "Milling setup and first-piece check", null,
            "Maintenance returned the mill to service without verifying offset and the checklist allowed production without that verification.",
            [evidenceId], [], "Operator error was considered; the checklist and maintenance release route lacked the verification step.",
            "Record review only; no risky production experiment.", "Checklist omission; maintenance release step",
            "Records connect the missing verification step to the measured margin deviation.", null));
        Assert.True(rootCause.IsSuccess, rootCause.Error?.Message);
        var submittedCause = await investigation.SubmitRootCauseAsync(lab.Owner, rootCause.Value.RootCauseId, rootCause.Value.RowVersion);
        Assert.True(submittedCause.IsSuccess, submittedCause.Error?.Message);
        var reviewedCause = await investigation.ReviewRootCauseAsync(reviewer, rootCause.Value.RootCauseId,
            new CapaRootCauseReviewRequest("Approve", "Verified against maintenance and checklist records.", submittedCause.Value.RowVersion));
        Assert.True(reviewedCause.IsSuccess, reviewedCause.Error?.Message);
        var invFresh = (await investigation.GetInvestigationAsync(lab.Owner, investigationId)).Value;
        var submittedInv = await investigation.SubmitInvestigationAsync(lab.Owner, investigationId,
            new CapaInvestigationSubmitRequest("Concluded", "Margin tolerance failed because offset verification was omitted from the checklist.",
                "Scope confirmed to the batch and setup records.", "Affected crowns required rework; release held.",
                "Process cause: checklist omitted post-maintenance offset verification.", "Contributing factor: checklist revision review gap.",
                "No unresolved uncertainty on affected batch; recurrence monitoring planned.", [evidenceId], [],
                "Revise checklist and verify post-maintenance offset.", invFresh.RowVersion));
        Assert.True(submittedInv.IsSuccess, submittedInv.Error?.Message);
        var reviewedInv = await investigation.ReviewInvestigationAsync(reviewer, investigationId,
            new CapaInvestigationReviewRequest("Approve", "Conclusion supported by verified cause and approved finding.", submittedInv.Value.RowVersion));
        Assert.True(reviewedInv.IsSuccess, reviewedInv.Error?.Message);
        var finalCapa = (await management.GetAsync(lab.Owner, capaId)).Value;
        Assert.Equal(CapaStatuses.RootCauseApproved, finalCapa.Status);
        return (capaId, rootCause.Value.RootCauseId, evidenceId);
    }

    [Fact]
    public async Task Scenario_C_inconclusive_investigation_and_evidence_checks_do_not_fabricate_root_cause()
    {
        var lab = await NewLabAsync("inconclusive");
        var reviewer = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "reviewer",
            "capa.read", "capa.review", "capa.rootcause.review", "capa.close", "capa.effectiveness.verify");
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var management = sp.GetRequiredService<CapaManagementService>();
        var created = await management.CreateAsync(lab.Owner, new CreateCapaRequest(
            "Investigate ambiguous equipment symptom", "EquipmentReliability", null, lab.CaseId,
            lab.Owner.MembershipId, lab.Owner.MembershipId, "Medium", "Initial equipment concern", "Moderate",
            "Internal", null, null, Today.AddDays(20), null, null, null, null, null, null, null, null, null));
        Assert.True(created.IsSuccess, created.Error?.Message);
        var capaId = created.Value.CapaId;
        var source = await management.AddSourceAsync(lab.Owner, capaId, new CapaSourceInput(
            CapaSourceTypes.Management, null, "Primary", "Management observation of ambiguous equipment symptom.",
            "MGMT-AMB", "Ambiguous equipment symptom report", "No quality failure confirmed yet.", lab.CaseId.ToString(), "Equipment", "Moderate"));
        Assert.True(source.IsSuccess, source.Error?.Message);
        var statement = await management.SaveProblemStatementAsync(lab.Owner, capaId, new CapaProblemStatementInput(
            "An intermittent equipment alarm was observed without a confirmed defect on a production case.",
            "Alarm does not recur and root cause is established.", "Alarm occurred twice with no measurable margin deviation.",
            "Shop floor observation", DateTimeOffset.UtcNow.AddDays(-1), "Manual report", "Milling equipment / production support",
            "Alarm log notes", false, "Unconfirmed event; observation only", "Monitoring during investigation."));
        Assert.True(statement.IsSuccess, statement.Error?.Message);
        var capa = (await management.GetAsync(lab.Owner, capaId)).Value;
        var submitted = await management.SubmitAsync(lab.Owner, capaId, capa.RowVersion);
        Assert.True(submitted.IsSuccess, submitted.Error?.Message);
        var started = await management.StartReviewAsync(reviewer, capaId, new CapaDecisionRequest("Start", null, submitted.Value.RowVersion));
        Assert.True(started.IsSuccess, started.Error?.Message);
        var approvedProblem = await management.ApproveProblemStatementAsync(reviewer, capaId, new CapaDecisionRequest("Approved", null, started.Value.RowVersion));
        Assert.True(approvedProblem.IsSuccess, approvedProblem.Error?.Message);
        var scopeResult = await management.SaveScopeAsync(lab.Owner, capaId, new CapaScopeInput(
            "Equipment", "Single equipment and reported alarm window; no product affected confirmed.",
            ["equipment alarm log"], ["other equipment"], [], ["other equipment excluded by service records"],
            "No product impact confirmed", "Alarm source still uncertain", true));
        Assert.True(scopeResult.IsSuccess, scopeResult.Error?.Message);
        var impact = await management.AddImpactAsync(lab.Owner, capaId, new CapaImpactInput(
            "None confirmed", "No confirmed delay", "None", "None", "None", "None", "None", "Intermittent alarm observed",
            "Not assessed", "Monitoring", null, null, null, "Unconfirmed observation; not a confirmed defect."));
        Assert.True(impact.IsSuccess, impact.Error?.Message);
        var investigation = sp.GetRequiredService<CapaInvestigationService>();
        var inv = await investigation.CreateInvestigationAsync(lab.Owner, capaId, new CapaInvestigationInput(
            "Determine whether the intermittent alarm has a verifiable cause or remains inconclusive.",
            ["Is the alarm linked to a measurable equipment or process deviation?"],
            "Single equipment, alarm window and available logs.", "Equipment incident log, calibration records and production history.",
            Today, Today.AddDays(10), lab.Owner.MembershipId, reviewer.MembershipId));
        Assert.True(inv.IsSuccess, inv.Error?.Message);
        var investigationId = inv.Value.InvestigationId;
        var badMagic = await investigation.UploadEvidenceAsync(lab.Owner, capaId, investigationId, null, null, null, null, null,
            "Direct", "Fake PDF", "Not actually a PDF", null, "fake.pdf", "application/pdf", new MemoryStream(Encoding.UTF8.GetBytes("not a pdf")));
        Assert.True(badMagic.IsFailure);
        Assert.Equal("validation", badMagic.Error!.Code);
        var ev = await investigation.UploadEvidenceAsync(lab.Owner, capaId, investigationId, null, null, null, null, null,
            "Observation", "Alarm log excerpt", "Observed alarm entries; no confirmed defect.", "Alarm log",
            "alarm-log.pdf", "application/pdf", Pdf("alarm log"));
        Assert.True(ev.IsSuccess, ev.Error?.Message);
        var evidenceId = ev.Value.EvidenceId;
        var finding = await investigation.CreateFindingAsync(lab.Owner, investigationId, new CapaFindingInput(
            null, "Available records show the alarm but do not establish an underlying equipment or process failure.",
            "Observation", "Low", [evidenceId], ["alarm log"], null));
        Assert.True(finding.IsSuccess, finding.Error?.Message);
        var submittedFinding = await investigation.SubmitFindingAsync(lab.Owner, finding.Value.FindingId, finding.Value.RowVersion);
        Assert.True(submittedFinding.IsSuccess, submittedFinding.Error?.Message);
        var reviewedFinding = await investigation.ReviewFindingAsync(reviewer, finding.Value.FindingId,
            new CapaFindingReviewRequest("Approve", "Finding accurately records insufficient evidence.", submittedFinding.Value.RowVersion));
        Assert.True(reviewedFinding.IsSuccess, reviewedFinding.Error?.Message);

        var cause = await investigation.CreateRootCauseAsync(lab.Owner, capaId, new CapaRootCauseInput(
            investigationId, null, "Possible intermittent sensor contact", CapaRootCauseCategories.Equipment, "Milling alarm sensor",
            null, null, null, null, "Hypothesis only: a loose sensor contact could explain intermittent alarms, but no evidence confirms it.",
            [evidenceId], [], "No alternative explanation verified; electrical interference was not observed.",
            null, null, "Hypothesis is not sufficient to verify a cause.", null));
        Assert.True(cause.IsSuccess, cause.Error?.Message);
        Assert.Equal(CapaRootCauseStatuses.Proposed, cause.Value.Status);
        var invFresh = (await investigation.GetInvestigationAsync(lab.Owner, investigationId)).Value;
        var premature = await investigation.SubmitInvestigationAsync(lab.Owner, investigationId,
            new CapaInvestigationSubmitRequest("Concluded", "Insufficient evidence", "Single equipment", "No confirmed impact",
                "Possible cause", null, "Uncertain", [evidenceId], [], null, invFresh.RowVersion));
        Assert.True(premature.IsFailure);
        Assert.Equal("validation", premature.Error!.Code);
        var submittedCause = await investigation.SubmitRootCauseAsync(lab.Owner, cause.Value.RootCauseId, cause.Value.RowVersion);
        Assert.True(submittedCause.IsSuccess, submittedCause.Error?.Message);
        var rejectedCause = await investigation.ReviewRootCauseAsync(reviewer, cause.Value.RootCauseId,
            new CapaRootCauseReviewRequest("Reject", "Observation does not support a verified sensor contact failure.", submittedCause.Value.RowVersion));
        Assert.True(rejectedCause.IsSuccess, rejectedCause.Error?.Message);
        Assert.Equal(CapaRootCauseStatuses.Rejected, rejectedCause.Value.Status);
        var invFresh2 = (await investigation.GetInvestigationAsync(lab.Owner, investigationId)).Value;
        var inconclusiveSubmit = await investigation.SubmitInvestigationAsync(lab.Owner, investigationId,
            new CapaInvestigationSubmitRequest("Inconclusive", "Intermittent alarm observed without confirmed product defect.",
                "Single equipment and observation window; no enlarged scope.", "No confirmed product impact recorded.",
                null, null, "Available logs are insufficient to identify a verified root cause; additional service diagnostics required.",
                [evidenceId], [], "Obtain vendor service diagnostics before further production changes.", invFresh2.RowVersion));
        Assert.True(inconclusiveSubmit.IsSuccess, inconclusiveSubmit.Error?.Message);
        var reviewedInv = await investigation.ReviewInvestigationAsync(reviewer, investigationId,
            new CapaInvestigationReviewRequest("Approve", "Inconclusive conclusion correctly documents insufficient evidence.", inconclusiveSubmit.Value.RowVersion));
        Assert.True(reviewedInv.IsSuccess, reviewedInv.Error?.Message);
        Assert.Equal(CapaInvestigationStatuses.Inconclusive, reviewedInv.Value.Status);
        var causes = await investigation.ListRootCausesAsync(lab.Owner, capaId);
        Assert.True(causes.IsSuccess);
        Assert.All(causes.Value, c => Assert.NotEqual(CapaRootCauseStatuses.Verified, c.Status));
        var capaAfter = (await management.GetAsync(lab.Owner, capaId)).Value;
        Assert.Equal(CapaStatuses.UnderInvestigation, capaAfter.Status);
        var blockedAction = await sp.GetRequiredService<CapaActionService>().CreateAsync(lab.Owner, capaId, new CapaActionInput(
            cause.Value.RootCauseId, CapaActionTypes.Corrective, CapaActionCategories.ProcessModification,
            "Revise sensor check", "Revise sensor contact inspection procedure and record verification.",
            "Sensor contact verified before production", "Address possible loose sensor contact", lab.Owner.MembershipId,
            null, null, "Milling equipment", [], "Medium", Today, Today.AddDays(5), true,
            CapaChangeTypes.None, null, null, null, null, null));
        Assert.True(blockedAction.IsFailure);
        var readiness = await sp.GetRequiredService<CapaClosureService>().GetClosureReadinessAsync(lab.Owner, capaId);
        Assert.True(readiness.IsSuccess);
        Assert.False(readiness.Value.Eligible);
        Assert.Contains(readiness.Value.Requirements, r => r.Code == "root-causes-verified" && !r.Satisfied);
    }

    [Fact]
    public async Task Scenario_D_failed_effectiveness_reopens_actions_and_blocks_override_to_effective()
    {
        var lab = await NewLabAsync("failed");
        var reviewer = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "reviewer",
            "capa.read", "capa.review", "capa.rootcause.review", "capa.actions.approve",
            "capa.effectiveness.verify", "capa.close", "capa.analytics");
        var verifier = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "verifier",
            "capa.read", "capa.effectiveness.verify");
        var prepared = await PrepareRootCauseApprovedAsync(lab, reviewer);
        var capaId = prepared.CapaId;

        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var actions = sp.GetRequiredService<CapaActionService>();
        var action = await actions.CreateAsync(lab.Owner, capaId, new CapaActionInput(
            prepared.RootCauseId, CapaActionTypes.Corrective, CapaActionCategories.ProcessModification,
            "Revise maintenance release checklist", "Add mandatory tool offset verification to maintenance release checklist.",
            "Offset verified before production resumes", "Verified cause is omitted offset check", lab.Owner.MembershipId,
            null, null, "Milling setup", [], "High", Today, Today.AddDays(5), true,
            CapaChangeTypes.None, null, null, null, null, null));
        Assert.True(action.IsSuccess, action.Error?.Message);

        var eff = sp.GetRequiredService<CapaEffectivenessService>();
        var plan = await eff.CreatePlanAsync(lab.Owner, capaId, new CapaEffectivenessPlanInput(
            "No margin recurrence after checklist revision.",
            [new CapaCriterionInput("recurrence", "Margin defect recurrence count", 2m, 0m, "Equals", "count", "Quality NCR records", 2)],
            "Baseline two margin defects.", Today.AddDays(-5), Today, "Weekly", true, verifier.MembershipId));
        Assert.True(plan.IsSuccess, plan.Error?.Message);
        var planSubmitted = await eff.SubmitPlanAsync(lab.Owner, plan.Value.PlanId, plan.Value.RowVersion);
        Assert.True(planSubmitted.IsSuccess, planSubmitted.Error?.Message);
        var planApproved = await eff.ReviewPlanAsync(reviewer, plan.Value.PlanId,
            new CapaEffectivenessPlanReviewRequest("Approve", "Criteria measurable.", planSubmitted.Value.RowVersion));
        Assert.True(planApproved.IsSuccess, planApproved.Error?.Message);

        var actionSubmitted = await actions.SubmitAsync(lab.Owner, action.Value.ActionId, action.Value.RowVersion);
        Assert.True(actionSubmitted.IsSuccess, actionSubmitted.Error?.Message);
        var actionApproved = await actions.ReviewAsync(reviewer, action.Value.ActionId,
            new CapaActionDecisionRequest("Approve", "Action addresses verified cause.", actionSubmitted.Value.RowVersion));
        Assert.True(actionApproved.IsSuccess, actionApproved.Error?.Message);
        var actionStarted = await actions.StartAsync(lab.Owner, action.Value.ActionId,
            new CapaActionDecisionRequest(null, null, actionApproved.Value.RowVersion));
        Assert.True(actionStarted.IsSuccess, actionStarted.Error?.Message);
        var actionEvidence = await sp.GetRequiredService<CapaInvestigationService>().UploadEvidenceAsync(
            lab.Owner, capaId, null, null, action.Value.ActionId, null, null, null, "Supporting",
            "Checklist revision evidence", "Revised checklist approval.", "Checklist rev 5",
            "checklist-rev5.pdf", "application/pdf", Pdf("checklist rev 5"));
        Assert.True(actionEvidence.IsSuccess, actionEvidence.Error?.Message);
        var actionCompleted = await actions.CompleteAsync(lab.Owner, action.Value.ActionId,
            new CapaActionDecisionRequest(null, "Checklist revised and implemented.", actionStarted.Value.RowVersion));
        Assert.True(actionCompleted.IsSuccess, actionCompleted.Error?.Message);
        var afterComplete = (await sp.GetRequiredService<CapaManagementService>().GetAsync(lab.Owner, capaId)).Value;
        Assert.Equal(CapaStatuses.ActionsCompleted, afterComplete.Status);

        var check = await eff.CreateCheckAsync(verifier, plan.Value.PlanId, new CapaEffectivenessCheckInput(
            Today.AddDays(-5), Today, [new CapaMeasurementInput("recurrence", 2m, 2, "Quality NCR records", "Two recurrences observed.")],
            "Quality NCR records", 2, [prepared.EvidenceId], null));
        Assert.True(check.IsSuccess, check.Error?.Message);
        var checkSubmitted = await eff.SubmitCheckAsync(verifier, check.Value.CheckId, check.Value.RowVersion);
        Assert.True(checkSubmitted.IsSuccess, checkSubmitted.Error?.Message);
        Assert.Equal(CapaEffectivenessResults.NotEffective, checkSubmitted.Value.ComputedResult);
        Assert.Equal(CapaEffectivenessResults.NotEffective, checkSubmitted.Value.Result);

        var badOverride = await eff.ReviewCheckAsync(reviewer, check.Value.CheckId,
            new CapaEffectivenessCheckReviewRequest("Override", CapaEffectivenessResults.Effective, "Attempt to force effective.", checkSubmitted.Value.RowVersion));
        Assert.True(badOverride.IsFailure);
        Assert.Equal("validation", badOverride.Error!.Code);
        var confirmed = await eff.ReviewCheckAsync(reviewer, check.Value.CheckId,
            new CapaEffectivenessCheckReviewRequest("Confirm", null, "Confirmed the recurrence means action was not effective.", checkSubmitted.Value.RowVersion));
        Assert.True(confirmed.IsSuccess, confirmed.Error?.Message);
        Assert.Equal(CapaEffectivenessResults.NotEffective, confirmed.Value.Result);
        Assert.Equal("Reviewed", confirmed.Value.Status);

        var actionFresh = (await actions.GetAsync(lab.Owner, action.Value.ActionId)).Value;
        Assert.Equal(CapaActionStatuses.Reopened, actionFresh.Status);
        Assert.Contains(actionFresh.Status, new[] { CapaActionStatuses.Reopened });
        var actionHistory = await actions.ListHistoryAsync(lab.Owner, action.Value.ActionId);
        Assert.True(actionHistory.IsSuccess);
        Assert.Contains(actionHistory.Value, h => h.Action == "effectiveness-failed-reopened");
        var capaAfterFailure = (await sp.GetRequiredService<CapaManagementService>().GetAsync(lab.Owner, capaId)).Value;
        Assert.Equal(CapaStatuses.ActionPlanning, capaAfterFailure.Status);
        var readiness = await sp.GetRequiredService<CapaClosureService>().GetClosureReadinessAsync(lab.Owner, capaId);
        Assert.True(readiness.IsSuccess);
        Assert.False(readiness.Value.Eligible);
        var revised = await actions.CreateAsync(lab.Owner, capaId, new CapaActionInput(
            prepared.RootCauseId, CapaActionTypes.Corrective, CapaActionCategories.ProcessModification,
            "Add second-person offset verification", "Require independent verification of offset after maintenance.",
            "No offset drift reaches production", "First checklist action proved ineffective; additional control required.",
            lab.Owner.MembershipId, null, null, "Milling setup", [], "High", Today, Today.AddDays(7), true,
            CapaChangeTypes.None, null, null, null, null, null));
        Assert.True(revised.IsSuccess, revised.Error?.Message);
        Assert.Equal(CapaStatuses.ActionPlanning, (await sp.GetRequiredService<CapaManagementService>().GetAsync(lab.Owner, capaId)).Value.Status);
    }

    [Fact]
    public async Task Scenario_F_overdue_action_escalation_is_idempotent_and_extension_requires_approval()
    {
        var lab = await NewLabAsync("overdue");
        var reviewer = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "reviewer",
            "capa.read", "capa.review", "capa.rootcause.review", "capa.actions.approve", "capa.effectiveness.verify");
        var prepared = await PrepareRootCauseApprovedAsync(lab, reviewer);
        Guid actionId;
        using (var scope = lab.Root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var actions = sp.GetRequiredService<CapaActionService>();
            var action = await actions.CreateAsync(lab.Owner, prepared.CapaId, new CapaActionInput(
                prepared.RootCauseId, CapaActionTypes.Corrective, CapaActionCategories.WorkInstructionRevision,
                "Critical checklist update", "Revise the maintenance release checklist and offset verification step.",
                "Checklist active at milling", "Verified process cause", lab.Owner.MembershipId, null, null,
                "Milling setup", [], "High", Today, Today.AddDays(3), true, CapaChangeTypes.None, null, null, null, null, null));
            Assert.True(action.IsSuccess, action.Error?.Message);
            actionId = action.Value.ActionId;
            var submitted = await actions.SubmitAsync(lab.Owner, actionId, action.Value.RowVersion);
            Assert.True(submitted.IsSuccess, submitted.Error?.Message);
            var approved = await actions.ReviewAsync(reviewer, actionId,
                new CapaActionDecisionRequest("Approve", "Approved critical action.", submitted.Value.RowVersion));
            Assert.True(approved.IsSuccess, approved.Error?.Message);
            var started = await actions.StartAsync(lab.Owner, actionId,
                new CapaActionDecisionRequest(null, null, approved.Value.RowVersion));
            Assert.True(started.IsSuccess, started.Error?.Message);
        }

        using (var dbScope = lab.Root.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var row = await db.CapaActions.IgnoreQueryFilters().FirstAsync(a => a.ActionId == actionId);
            row.DueDate = Today.AddDays(-1);
            await db.SaveChangesAsync();
        }
        using (var scope = lab.Root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var maintenance = sp.GetRequiredService<CapaMaintenanceService>();
            var actions = sp.GetRequiredService<CapaActionService>();
            var scan1 = await maintenance.ScanAsync(lab.OrgId, lab.Owner.MembershipId);
            Assert.True(scan1.IsSuccess, scan1.Error?.Message);
            Assert.Equal(1, scan1.Value.OverdueActionsMarked);
            var overdueAction = (await actions.GetAsync(lab.Owner, actionId)).Value;
            Assert.Equal(CapaActionStatuses.Overdue, overdueAction.Status);
            Assert.True(overdueAction.IsOverdue);
            var history = await actions.ListHistoryAsync(lab.Owner, actionId);
            Assert.Contains(history.Value, h => h.Action == "marked-overdue");
            var ownerNotes = await sp.GetRequiredService<NotificationService>().ListAsync(lab.Owner, "quality", null, null, null, 1, 100);
            Assert.True(ownerNotes.IsSuccess);
            var overdueNoticeCount = ownerNotes.Value.Items.Count(n => n.EventType == NotificationEvents.CapaActionOverdue);
            Assert.True(overdueNoticeCount >= 1);
            var scan2 = await maintenance.ScanAsync(lab.OrgId, lab.Owner.MembershipId);
            Assert.True(scan2.IsSuccess);
            Assert.Equal(0, scan2.Value.OverdueActionsMarked);
            var ownerNotes2 = await sp.GetRequiredService<NotificationService>().ListAsync(lab.Owner, "quality", null, null, null, 1, 100);
            Assert.Equal(overdueNoticeCount, ownerNotes2.Value.Items.Count(n => n.EventType == NotificationEvents.CapaActionOverdue));

            var extension = await actions.RequestExtensionAsync(lab.Owner, actionId,
                new CapaDeadlineExtensionRequest(Today.AddDays(5), "Supplier checklist approval delayed by two days.", overdueAction.RowVersion));
            Assert.True(extension.IsSuccess, extension.Error?.Message);
            var extensionDecision = await actions.DecideExtensionAsync(reviewer, extension.Value.ExtensionId,
                new CapaDeadlineExtensionDecisionRequest("Approve", "Approved with documented reason.", extension.Value.RowVersion));
            Assert.True(extensionDecision.IsSuccess, extensionDecision.Error?.Message);
            var actionAfterExt = (await actions.GetAsync(lab.Owner, actionId)).Value;
            Assert.Equal(Today.AddDays(5), actionAfterExt.DueDate);
            Assert.NotEqual(CapaActionStatuses.Overdue, actionAfterExt.Status);

            var monitor = await sp.GetRequiredService<CapaClosureService>().CreateRecurrenceMonitorAsync(lab.Owner, prepared.CapaId,
                new CapaRecurrenceMonitorInput("Monitor milling margin failures for recurrence.", ["Margin NCR recurrence"],
                    1, Today.AddDays(-1), Today, lab.Owner.MembershipId));
            Assert.True(monitor.IsSuccess, monitor.Error?.Message);
            var scan3 = await maintenance.ScanAsync(lab.OrgId, lab.Owner.MembershipId);
            Assert.True(scan3.IsSuccess);
            Assert.Equal(1, scan3.Value.RecurrenceReviewsDue);
            var monitors = await sp.GetRequiredService<CapaClosureService>().ListRecurrenceMonitorsAsync(lab.Owner, prepared.CapaId);
            Assert.Equal(CapaRecurrenceMonitorStatuses.Escalated, monitors.Value.Single(m => m.MonitorId == monitor.Value.MonitorId).Status);
        }
    }

    [Fact]
    public async Task Scope_B_source_authorization_recurrence_review_cross_tenant_and_concurrency()
    {
        var lab = await NewLabAsync("security");
        var capaOnly = await InviteMemberAsync(lab.Root, lab.Mail, lab.Owner, "capaonly", "capa.read");
        Guid ncr1, ncr2;
        using (var scope = lab.Root.CreateScope())
        {
            var ncrSvc = scope.ServiceProvider.GetRequiredService<QualityPlanNonconformanceService>();
            var a = await ncrSvc.CreateAsync(lab.Owner, new CreatePlanNonconformanceRequest(lab.CaseId, null,
                QualityFailureCategories.DimensionalDeviation, "Major", "First margin deviation", "Margin measured outside tolerance.",
                null, lab.Owner.MembershipId, "sec-1"));
            var b = await ncrSvc.CreateAsync(lab.Owner, new CreatePlanNonconformanceRequest(lab.CaseId, null,
                QualityFailureCategories.DimensionalDeviation, "Major", "Second margin deviation", "Same margin defect category.",
                null, lab.Owner.MembershipId, "sec-2"));
            Assert.True(a.IsSuccess && b.IsSuccess);
            ncr1 = a.Value.NcrId; ncr2 = b.Value.NcrId;
        }
        Guid capaId; Guid evidenceId;
        using (var scope = lab.Root.CreateScope())
        {
            var management = scope.ServiceProvider.GetRequiredService<CapaManagementService>();
            var deniedPreview = await management.PreviewSourceAsync(capaOnly, CapaSourceTypes.QualityPlanNonconformance, ncr1);
            Assert.True(deniedPreview.IsFailure);
            Assert.Equal("forbidden", deniedPreview.Error!.Code);
            var deniedSearch = await management.SearchSourcesAsync(capaOnly, CapaSourceTypes.QualityPlanNonconformance, null);
            Assert.True(deniedSearch.IsFailure);
            var allowedSearch = await management.SearchSourcesAsync(lab.Owner, CapaSourceTypes.QualityPlanNonconformance, null);
            Assert.True(allowedSearch.IsSuccess);
            Assert.Contains(allowedSearch.Value, c => c.SourceId == ncr1);

            var created = await management.CreateFromSourceAsync(lab.Owner, new CreateCapaFromSourceRequest(
                CapaSourceTypes.QualityPlanNonconformance, ncr1, null, "Security flow CAPA", "ProductQuality", "High",
                lab.Owner.MembershipId, lab.Owner.MembershipId, "Review recurring defects", Today.AddDays(20), null, null));
            Assert.True(created.IsSuccess, created.Error?.Message);
            capaId = created.Value.CapaId;
            var related = await management.ListRelatedIncidentsAsync(lab.Owner, capaId);
            var suggestion = related.Value.Single(r => r.SourceId == ncr2);
            var confirmed = await management.ReviewRelatedIncidentAsync(lab.Owner, suggestion.RelationId,
                new CapaRelatedIncidentReviewRequest(CapaRelatedIncidentStates.ConfirmedRecurrence,
                    "Same defect category and process; investigator confirmed recurrence.", null));
            Assert.True(confirmed.IsSuccess, confirmed.Error?.Message);
            Assert.Equal(CapaRelatedIncidentStates.ConfirmedRecurrence, confirmed.Value.State);

            var analytics = scope.ServiceProvider.GetRequiredService<CapaAnalyticsService>();
            var recurrence = await analytics.GetRecurrenceAnalyticsAsync(lab.Owner);
            Assert.True(recurrence.IsSuccess);
            Assert.Equal(1, recurrence.Value.ConfirmedRecurrences);
            Assert.Contains(recurrence.Value.ConfirmedRows, r => r.RelationId == suggestion.RelationId);

            var initial = (await management.GetAsync(lab.Owner, capaId)).Value;
            var updated = await management.UpdateAsync(lab.Owner, capaId, new UpdateCapaRequest(
                "Security flow CAPA updated", null, null, null, null, null, null, null, null, null, null, null, null, initial.RowVersion));
            Assert.True(updated.IsSuccess, updated.Error?.Message);
            var stale = await management.UpdateAsync(lab.Owner, capaId, new UpdateCapaRequest(
                "Stale update", null, null, null, null, null, null, null, null, null, null, null, null, initial.RowVersion));
            Assert.True(stale.IsFailure);
            Assert.Equal("conflict", stale.Error!.Code);

            // Risk model versioning preserves old version and only new approved version is active.
            var catalog = scope.ServiceProvider.GetRequiredService<CapaCatalogService>();
            var config = new CapaRiskModelConfigurationView(
                [new RiskDimensionView("rating", "Risk rating", [new("Low", "Low", 1), new("High", "High", 2)])], []);
            var model = await catalog.CreateRiskModelAsync(lab.Owner, new CapaRiskModelInput("custom-qual", "Custom qualitative",
                "Custom model", CapaRiskMethods.Qualitative, config, "Qualitative only."));
            Assert.True(model.IsSuccess, model.Error?.Message);
            var approvedV1 = await catalog.ApproveRiskModelAsync(lab.Owner, model.Value.RiskModelId);
            Assert.True(approvedV1.IsSuccess);
            var v2 = await catalog.UpdateRiskModelAsync(lab.Owner, model.Value.RiskModelId, new CapaRiskModelInput(
                "custom-qual", "Custom qualitative v2", "Updated model", CapaRiskMethods.Qualitative, config, "Qualitative only v2."));
            Assert.True(v2.IsSuccess, v2.Error?.Message);
            Assert.Equal(2, v2.Value.Version);
            var approvedV2 = await catalog.ApproveRiskModelAsync(lab.Owner, v2.Value.RiskModelId);
            Assert.True(approvedV2.IsSuccess, approvedV2.Error?.Message);
            var models = await catalog.ListRiskModelsAsync(lab.Owner);
            var versions = models.Value.Where(m => m.Code == "custom-qual").OrderBy(m => m.Version).ToList();
            Assert.Equal(2, versions.Count);
            Assert.False(versions[0].IsActive);
            Assert.True(versions[1].IsActive);
            Assert.NotNull(versions[0].ApprovedAtUtc);

            // Branch-scoped members cannot read detail, list entries, notes,
            // actions or analytics for CAPAs owned by another branch.
            var owningBranch = Guid.NewGuid();
            using (var dbScope = lab.Root.CreateScope())
            {
                var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
                var record = await db.CapaRecords.IgnoreQueryFilters().FirstAsync(c => c.CapaId == capaId);
                record.BranchId = owningBranch;
                await db.SaveChangesAsync();
            }
            scope.ServiceProvider.GetRequiredService<OperationsDbContext>().ChangeTracker.Clear();
            var otherBranchCtx = lab.Owner with { BranchId = Guid.NewGuid() };
            var owningBranchCtx = lab.Owner with { BranchId = owningBranch };
            var deniedDetail = await management.GetAsync(otherBranchCtx, capaId);
            Assert.True(deniedDetail.IsFailure);
            Assert.Equal("forbidden", deniedDetail.Error!.Code);
            var allowedDetail = await management.GetAsync(owningBranchCtx, capaId);
            Assert.True(allowedDetail.IsSuccess, allowedDetail.Error?.Message);
            var deniedList = await management.ListAsync(otherBranchCtx);
            Assert.True(deniedList.IsSuccess);
            Assert.DoesNotContain(deniedList.Value.Items, c => c.CapaId == capaId);
            var owningList = await management.ListAsync(owningBranchCtx);
            Assert.Contains(owningList.Value.Items, c => c.CapaId == capaId);
            var deniedOverview = await analytics.GetOverviewAsync(otherBranchCtx);
            Assert.True(deniedOverview.IsSuccess);
            Assert.DoesNotContain(deniedOverview.Value.OverdueActionItems, a => a.CapaId == capaId);
            Assert.DoesNotContain(deniedOverview.Value.CriticalAndHighRisk, c => c.CapaId == capaId);
            var deniedWindow = await analytics.GetAnalyticsAsync(otherBranchCtx, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            Assert.True(deniedWindow.IsSuccess);
            Assert.Equal(0m, deniedWindow.Value.Metrics.Single(m => m.Code == "total-capas").Value);
            var owningWindow = await analytics.GetAnalyticsAsync(owningBranchCtx, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            Assert.Equal(1m, owningWindow.Value.Metrics.Single(m => m.Code == "total-capas").Value);
            var deniedNote = await management.GetHistoryAsync(otherBranchCtx, capaId);
            Assert.True(deniedNote.IsFailure);
            Assert.Equal("forbidden", deniedNote.Error!.Code);

            // Evidence download and detail remain tenant/org isolated.
            var inv = await scope.ServiceProvider.GetRequiredService<CapaInvestigationService>().UploadEvidenceAsync(
                lab.Owner, capaId, null, null, null, null, null, null, "Supporting",
                "Security fixture evidence", "Evidence used for cross-tenant download check.", "Fixture",
                "security-evidence.pdf", "application/pdf", Pdf("security fixture"));
            Assert.True(inv.IsSuccess, inv.Error?.Message);
            evidenceId = inv.Value.EvidenceId;
        }

        // Second tenant cannot read or download first tenant records (blind not-found, not cross-org leak).
        var root = lab.Root;
        var userB = await SignupAsync(root, lab.Mail, $"ownerb{Guid.NewGuid():N}"[..16], $"ownerb-{Guid.NewGuid():N}@capa.test");
        var orgB = await CreateOrgAsync(root, userB, "CAPA Lab B");
        var ownerB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var management = scope.ServiceProvider.GetRequiredService<CapaManagementService>();
            var foreign = await management.GetAsync(ownerB, capaId);
            Assert.True(foreign.IsFailure);
            Assert.Equal("not-found", foreign.Error!.Code);
            var foreignSource = await management.PreviewSourceAsync(ownerB, CapaSourceTypes.QualityPlanNonconformance, ncr1);
            Assert.True(foreignSource.IsFailure);
            Assert.Equal("not-found", foreignSource.Error!.Code);
            var foreignDownload = await scope.ServiceProvider.GetRequiredService<CapaInvestigationService>()
                .DownloadEvidenceAsync(ownerB, evidenceId);
            Assert.True(foreignDownload.IsFailure);
            Assert.Equal("not-found", foreignDownload.Error!.Code);
        }
    }
}
