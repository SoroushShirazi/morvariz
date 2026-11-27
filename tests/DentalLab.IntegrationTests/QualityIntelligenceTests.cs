// MP26: deterministic quality analytics over isolated SQL. Synthetic records
// are seeded directly so expected counts and denominators are independent of
// the analytics code under test.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.QualityIntelligence;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class QualityIntelligenceTests : IClassFixture<TestDatabase>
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
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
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

    private sealed record SeedIds(Guid CriterionInspectionId, Guid NcrId, Guid ReworkTaskId, Guid HoldId);

    private static async Task<SeedIds> SeedAsync(Guid orgId, MembershipContext ctx)
    {
        var tenant = new AsyncLocalTenantScope();
        using var _ = tenant.BeginScope(orgId);
        await using var db = TestServices.NewDbContext(tenant);
        var now = DateTimeOffset.UtcNow;
        var clinicId = Guid.NewGuid();
        var cases = new List<Case>();
        for (var i = 0; i < 12; i++)
        {
            cases.Add(new Case
            {
                CaseId = Guid.NewGuid(), OrgId = orgId, CaseNumber = $"C-2026-Q{i + 1:000}",
                ClinicId = clinicId, PatientRef = $"P-Q{i}", Priority = CasePriority.Normal,
                Status = CaseStatus.Accepted, WorkflowVersion = 1, NumberingSystem = "FDI",
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-20 + i),
                SubmittedAtUtc = now.AddDays(-21 + i), DecidedAtUtc = now.AddDays(-20 + i),
                RowVersion = []
            });
        }
        db.Cases.AddRange(cases);

        var template = new QualityTemplate
        {
            TemplateId = Guid.NewGuid(), OrgId = orgId, Title = "Crown QC",
            Category = "Crown", Status = QualityTemplateStatus.Released,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-60), RowVersion = []
        };
        var revision = new QualityTemplateRevision
        {
            RevisionId = Guid.NewGuid(), OrgId = orgId, TemplateId = template.TemplateId,
            RevisionNumber = 1, Title = "Crown QC r1",
            ItemsJson = "[{\"text\":\"Margin\",\"requiresEvidence\":false}]",
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-60)
        };
        template.CurrentRevisionId = revision.RevisionId;
        db.QualityTemplates.Add(template);
        db.QualityTemplateRevisions.Add(revision);

        var equipment = new DentalLab.Domain.Equipment.Equipment
        {
            EquipmentId = Guid.NewGuid(), OrgId = orgId, Name = "Mill Q", Model = "Q-1",
            Serial = "Q-SN-1", Status = EquipmentStatus.Active,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-90), RowVersion = []
        };
        var workcell = new Workcell
        {
            WorkcellId = Guid.NewGuid(), OrgId = orgId, Name = "Milling Q", Category = "Milling",
            IsActive = true, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-90),
            RowVersion = []
        };
        db.Equipment.Add(equipment);
        db.Workcells.Add(workcell);
        db.WorkcellEquipmentLinks.Add(new WorkcellEquipmentLink
        {
            WorkcellEquipmentLinkId = Guid.NewGuid(), OrgId = orgId,
            WorkcellId = workcell.WorkcellId, EquipmentId = equipment.EquipmentId,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-90)
        });

        var item = new InventoryItem
        {
            ItemId = Guid.NewGuid(), OrgId = orgId, Sku = "ZIR-Q", Name = "Zirconia Q",
            Category = "Ceramic", Unit = "pc", CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now.AddDays(-90), RowVersion = []
        };
        var movement = new StockMovement
        {
            MovementId = Guid.NewGuid(), OrgId = orgId, ItemId = item.ItemId,
            Type = StockMovementType.Consume, Quantity = -1, Unit = "pc",
            CaseId = cases[1].CaseId, Lot = "LOT-Q1",
            ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-8)
        };
        db.InventoryItems.Add(item);
        db.StockMovements.Add(movement);

        var standardTasks = new List<ProductionTask>();
        var inspections = new List<QualityInspection>();
        for (var i = 0; i < 12; i++)
        {
            var task = new ProductionTask
            {
                TaskId = Guid.NewGuid(), OrgId = orgId, CaseId = cases[i].CaseId,
                Kind = ProductionTaskKind.Standard, Title = $"Standard Q{i}",
                Status = ProductionTaskStatus.Completed, Priority = ProductionTaskPriority.Normal,
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-12 + i),
                StartedAtUtc = now.AddDays(-11 + i), CompletedAtUtc = now.AddDays(-10 + i),
                RowVersion = []
            };
            standardTasks.Add(task);
            inspections.Add(new QualityInspection
            {
                InspectionId = Guid.NewGuid(), OrgId = orgId, CaseId = cases[i].CaseId,
                TaskId = task.TaskId,
                Verdict = i < 7 ? InspectionVerdict.Fail : InspectionVerdict.Pass,
                Reason = i < 7 ? "Margin open" : null,
                TemplateId = template.TemplateId, TemplateRevisionNumber = 1,
                InspectorMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-7 + i)
            });
            db.ProductionOperations.Add(new ProductionOperation
            {
                OperationId = Guid.NewGuid(), OrgId = orgId, TaskId = task.TaskId,
                Type = "Mill", Status = ProductionOperationStatus.Done,
                EquipmentId = equipment.EquipmentId, OperatorMembershipId = ctx.MembershipId,
                CreatedAtUtc = now.AddDays(-10 + i), StartedAtUtc = now.AddDays(-10 + i),
                CompletedAtUtc = now.AddDays(-9 + i), RowVersion = []
            });
        }
        db.ProductionTasks.AddRange(standardTasks);
        db.QualityInspections.AddRange(inspections);

        for (var i = 0; i < 12; i++)
        {
            db.InspectionObservations.Add(new InspectionObservation
            {
                ObservationId = Guid.NewGuid(), OrgId = orgId,
                InspectionId = inspections[i].InspectionId, Item = "Margin",
                ObservedValue = i < 7 ? "open" : "closed", Unit = "state",
                Result = i < 7 ? "Fail" : "Pass", InspectorMembershipId = ctx.MembershipId,
                CreatedAtUtc = inspections[i].CreatedAtUtc
            });
        }

        var rework = new List<ProductionTask>();
        for (var i = 0; i < 7; i++)
        {
            rework.Add(new ProductionTask
            {
                TaskId = Guid.NewGuid(), OrgId = orgId, CaseId = cases[i].CaseId,
                Kind = ProductionTaskKind.Rework, SourceInspectionId = inspections[i].InspectionId,
                Title = $"Rework Q{i}", Status = ProductionTaskStatus.Open,
                Priority = ProductionTaskPriority.Normal,
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-5 + i),
                RowVersion = []
            });
        }
        db.ProductionTasks.AddRange(rework);

        var ncrs = new List<Nonconformance>();
        for (var i = 0; i < 7; i++)
        {
            ncrs.Add(new Nonconformance
            {
                NcrId = Guid.NewGuid(), OrgId = orgId, CaseId = cases[i].CaseId,
                InspectionId = inspections[i].InspectionId, TaskId = standardTasks[i].TaskId,
                OperationId = i == 0 ? db.ProductionOperations.Local.First().OperationId : null,
                EquipmentId = i == 0 ? equipment.EquipmentId : null,
                MaterialMovementId = i == 1 ? movement.MovementId : null,
                Category = "Seal", Title = $"Seal issue Q{i}", Description = "Recorded seal finding",
                ReporterMembershipId = ctx.MembershipId, Status = NonconformanceStatus.Open,
                ReworkTaskId = rework[i].TaskId, CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = now.AddDays(-6 + i), RowVersion = []
            });
        }
        db.Nonconformances.AddRange(ncrs);

        var hold = new QualityHold
        {
            HoldId = Guid.NewGuid(), OrgId = orgId, ScopeKind = HoldScopeKind.Case,
            ScopeId = cases[0].CaseId, Reason = "Awaiting seal review",
            Status = QualityHoldStatus.Active, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now.AddDays(-3), RowVersion = []
        };
        db.QualityHolds.Add(hold);
        db.QualityHolds.Add(new QualityHold
        {
            HoldId = Guid.NewGuid(), OrgId = orgId, ScopeKind = HoldScopeKind.Case,
            ScopeId = cases[1].CaseId, Reason = "Released seal review",
            Status = QualityHoldStatus.Released, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now.AddDays(-4), ReleasedByMembershipId = ctx.MembershipId,
            ReleasedAtUtc = now.AddDays(-2), RowVersion = []
        });
        await db.SaveChangesAsync();
        return new SeedIds(inspections[0].InspectionId, ncrs[0].NcrId,
            rework[0].TaskId, hold.HoldId);
    }

    [Fact]
    public async Task Report_Uses_Explicit_Denominators_Distinct_Incidents_And_No_Causal_Claims()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "qiowner", "qiowner@lab.test");
        var org = await CreateOrgAsync(root, user, "Quality Intelligence Lab");
        var ctx = await CtxAsync(root, user, org);
        var ids = await SeedAsync(org, ctx);

        using var scope = root.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<QualityPatternService>()
            .GetReportAsync(ctx, 90);
        Assert.True(report.IsSuccess, report.Error?.ToString());
        var r = report.Value;
        Assert.Equal(12, r.Overview.Inspections);
        Assert.Equal(7, r.Overview.Failed);
        Assert.Equal(0.5833, r.Overview.FailedRate.Value);
        Assert.Equal(7, r.Overview.NcrTotal);
        Assert.Equal(1, r.Overview.ActiveHolds);
        Assert.Equal(7, r.Overview.ReworkTasks);
        Assert.Equal(12, r.Overview.TemplatedInspections);

        var criterion = Assert.Single(r.CriterionPatterns);
        Assert.Equal("Margin", criterion.Item);
        Assert.Equal(12, criterion.Applicable);
        Assert.Equal(7, criterion.Failed);
        Assert.Equal(7, criterion.DistinctCases);
        Assert.Equal(0.5833, criterion.FailedRate.Value);
        Assert.Equal(5, criterion.Passed);

        var ncr = Assert.Single(r.NcrPatterns);
        Assert.Equal("Seal", ncr.Category);
        Assert.Equal(7, ncr.Count);
        Assert.Equal(7, ncr.DistinctCases);
        Assert.Equal(1, ncr.EquipmentLinked);
        Assert.Equal(1, ncr.MaterialLinked);
        Assert.Equal(7, ncr.ReworkLinked);

        var rework = Assert.Single(r.ReworkPatterns);
        Assert.Equal(7, rework.Count);
        Assert.Equal(7, rework.NcrLinked);
        Assert.Equal(0, rework.Unlinked);

        var cell = Assert.Single(r.Workcells);
        Assert.Equal(12, cell.AssociatedInspections);
        Assert.Equal(7, cell.Failed);
        Assert.Equal(7, cell.DistinctCases);

        var equipment = Assert.Single(r.Equipment);
        Assert.Equal(1, equipment.NcrCount);
        Assert.Equal(12, equipment.OperationsUsingEquipment);

        var material = Assert.Single(r.Materials);
        Assert.Equal("LOT-Q1", material.Lot);
        Assert.Equal("ZIR-Q", material.ItemSku);
        Assert.Equal(1, material.NcrCount);

        Assert.Contains(r.Insights, i => i.Kind == QualityInsightKinds.CriterionRecurrence);
        Assert.Contains(r.Insights, i => i.Kind == QualityInsightKinds.NcrRecurrence);
        Assert.Contains(r.Insights, i => i.Kind == QualityInsightKinds.ReworkRecurrence);
        Assert.Contains(r.Insights, i => i.Kind == QualityInsightKinds.WorkcellFailure);
        Assert.DoesNotContain(r.Insights, i => i.Kind == QualityInsightKinds.EquipmentNcr);
        Assert.All(r.Insights, i => Assert.True(i.Limitations.Any(x =>
            x is "qualityAssociationNotCause" or "qualityCategoryFreeText"
                or "qualityReworkReasonsNotStructured"
                or "qualityWorkcellAssociationNotCause")));
        Assert.False(r.PChart.Eligible);
        Assert.Contains("qualityPChartInsufficientWeeks", r.PChart.Reasons);
        Assert.Contains("qualityNoCausation", r.Limitations);
        Assert.Contains("qualityObservationItemNotTemplateCriterion", r.Limitations);
        Assert.Contains(r.NcrOptions, o => o.Id == ids.NcrId);
        _ = ids.CriterionInspectionId;
    }

    [Fact]
    public async Task Insight_Review_Preserves_Human_State_And_Never_Changes_Quality_State()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "qireview", "qireview@lab.test");
        var org = await CreateOrgAsync(root, user, "Quality Insight Lab");
        var ctx = await CtxAsync(root, user, org);
        var ids = await SeedAsync(org, ctx);

        using var scope = root.CreateScope();
        var patterns = scope.ServiceProvider.GetRequiredService<QualityPatternService>();
        var report = await patterns.GetReportAsync(ctx, 90);
        Assert.True(report.IsSuccess);
        var insight = report.Value.Insights.First(i =>
            i.Kind == QualityInsightKinds.CriterionRecurrence);

        var review = scope.ServiceProvider.GetRequiredService<QualityInsightReviewService>();
        var dismissedWithoutNote = await review.ReviewAsync(ctx, new QualityInsightReviewRequest(
            insight.InsightKey, "Dismissed", null, null, null));
        Assert.True(dismissedWithoutNote.IsFailure);

        var saved = await review.ReviewAsync(ctx, new QualityInsightReviewRequest(
            insight.InsightKey, "Reviewed", "Checked with quality lead", ids.NcrId, null));
        Assert.True(saved.IsSuccess, saved.Error?.ToString());
        Assert.Equal("Reviewed", saved.Value.State);

        var after = await patterns.GetReportAsync(ctx, 90);
        Assert.True(after.IsSuccess);
        var stored = after.Value.Insights.First(i => i.InsightKey == insight.InsightKey);
        Assert.Equal("Reviewed", stored.ReviewState);
        Assert.Equal("Checked with quality lead", stored.Note);
        Assert.Equal(ids.NcrId, stored.LinkedNcrId);
        Assert.Equal(1, after.Value.StoredInsightCount);

        var tenant = new AsyncLocalTenantScope();
        using var _ = tenant.BeginScope(org);
        await using var db = TestServices.NewDbContext(tenant);
        Assert.Equal(1, await db.QualityInsights.CountAsync());
        Assert.Equal(QualityHoldStatus.Active,
            (await db.QualityHolds.FirstAsync(h => h.HoldId == ids.HoldId)).Status);
        Assert.Equal(NonconformanceStatus.Open,
            (await db.Nonconformances.FirstAsync(n => n.NcrId == ids.NcrId)).Status);
        Assert.Equal(ProductionTaskStatus.Open,
            (await db.ProductionTasks.FirstAsync(t => t.TaskId == ids.ReworkTaskId)).Status);
        Assert.Equal(12, await db.QualityInspections.CountAsync());
    }

    [Fact]
    public async Task Report_And_Review_Are_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "qitenanta", "qitenanta@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Quality Tenant A");
        var ctxA = await CtxAsync(root, userA, orgA);
        await SeedAsync(orgA, ctxA);
        var userB = await SignupAsync(root, mail, "qitenantb", "qitenantb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Quality Tenant B");
        var ctxB = await CtxAsync(root, userB, orgB);

        using var scope = root.CreateScope();
        var patterns = scope.ServiceProvider.GetRequiredService<QualityPatternService>();
        var reportA = await patterns.GetReportAsync(ctxA, 90);
        Assert.True(reportA.IsSuccess);
        var insight = reportA.Value.Insights.First();
        var reportB = await patterns.GetReportAsync(ctxB, 90);
        Assert.True(reportB.IsSuccess);
        Assert.Equal(0, reportB.Value.Overview.Inspections);
        Assert.Empty(reportB.Value.Insights);

        var review = scope.ServiceProvider.GetRequiredService<QualityInsightReviewService>();
        var cross = await review.ReviewAsync(ctxB, new QualityInsightReviewRequest(
            insight.InsightKey, "Reviewed", null, null, null));
        Assert.True(cross.IsFailure);
        Assert.Equal("conflict", cross.Error!.Code);
        var listB = await scope.ServiceProvider
            .GetRequiredService<DentalLab.Application.QualityIntelligence.Ports.IQualityInsightStore>()
            .ListAsync(orgB, 10);
        Assert.Empty(listB);
    }
}
