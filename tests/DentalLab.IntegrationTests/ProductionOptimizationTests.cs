// Module 05: advanced production optimization integration & security scenarios
// (real application services + real SQL Server test database).
// Scenario A: routing -> run -> review -> publish -> supersede + queries.
// Scenario B: equipment downtime simulation and re-plan while active intact.
// Scenario C: technician absence simulation and leave-driven re-plan.
// Scenario D: material shortage simulation and cumulative shortage without reservation.
// Scenario E: stale proposal rejection and concurrent publication prevention.
// Scenario F: validated manual moves/reassignments, delegation hold, permissions & isolation.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Notifications;
using DentalLab.Application.Scheduling;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductionOptimizationTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private sealed record Lab(
        ServiceProvider Root, MembershipContext Owner, Guid OrgId, Guid BranchId,
        Guid CellId, Guid? EquipmentId, Guid SkillId, Guid Tech1, Guid? Tech2,
        Guid? ItemId, Guid? LocationId);

    private static async Task<(ServiceProvider Root, TestMailBox Mail)> NewAsync()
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

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static MembershipContext Approver(Guid orgId) => new(
        Guid.NewGuid(), Guid.NewGuid(), orgId, null, false,
        ["scheduling.manage", "scheduling.approve", "scheduling.publish", "scheduling.read",
         "tasks.update", "tasks.create", "cases.read"], 1);

    private static async Task<Lab> SetupLabAsync(
        bool withEquipment = true, int techCount = 1, int cellCapacity = 1, decimal stockQuantity = 0m)
    {
        var (root, mail) = await NewAsync();
        var userId = await SignupAsync(root, mail, "advowner", "advowner@optimization.test");
        Guid orgId;
        using (var scope = root.CreateScope())
        {
            var org = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateAsync(userId, "Optimization Lab", "UTC");
            Assert.True(org.IsSuccess, org.Error?.ToString());
            orgId = org.Value;
        }
        var owner = await CtxAsync(root, userId, orgId);
        Guid branchId;
        using (var scope = root.CreateScope())
        {
            var branch = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateBranchAsync(owner, "Main Branch");
            Assert.True(branch.IsSuccess, branch.Error?.ToString());
            branchId = branch.Value;
        }
        using (var scope = root.CreateScope())
        {
            var setup = scope.ServiceProvider.GetRequiredService<ProductionPlanningSetupService>();
            var shifts = Enumerable.Range(0, 7).Select(d => new CalendarShiftInput(d, 0, 1440, null, null)).ToList();
            var calendar = await setup.UpsertCalendarAsync(owner, null, new CalendarUpsertInput(
                null, CalendarScopeKinds.Organization, null, "24x7 UTC Test", "UTC", true, shifts, []));
            Assert.True(calendar.IsSuccess, calendar.Error?.ToString());
        }
        var cellId = Guid.NewGuid();
        var equipmentId = withEquipment ? Guid.NewGuid() : (Guid?)null;
        var skillId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            db.Workcells.Add(new Workcell
            {
                WorkcellId = cellId, OrgId = orgId, BranchId = branchId, Name = "Milling Cell",
                Code = "MILL", Category = "Milling", IsActive = true,
                CreatedByMembershipId = owner.MembershipId, CreatedAtUtc = now
            });
            db.Skills.Add(new Skill { SkillId = skillId, OrgId = orgId, Name = "CAM Milling", CreatedAtUtc = now });
            if (equipmentId is { } eqId)
            {
                db.Equipment.Add(new Equipment
                {
                    EquipmentId = eqId, OrgId = orgId, Name = "5-Axis Mill", Serial = $"SN-{eqId:N}",
                    BranchId = branchId, Category = "Milling", Lifecycle = EquipmentLifecycle.Commissioned,
                    CommissionedAtUtc = now, Status = EquipmentStatus.Active,
                    CalibrationApplicability = CalibrationApplicability.NotRequired,
                    CreatedByMembershipId = owner.MembershipId, CreatedAtUtc = now
                });
                db.WorkcellEquipmentLinks.Add(new WorkcellEquipmentLink
                {
                    WorkcellEquipmentLinkId = Guid.NewGuid(), OrgId = orgId, WorkcellId = cellId,
                    EquipmentId = eqId, CreatedByMembershipId = owner.MembershipId, CreatedAtUtc = now
                });
            }
            await db.SaveChangesAsync();
        }
        if (cellCapacity != 1)
        {
            using var scope = root.CreateScope();
            var setup = scope.ServiceProvider.GetRequiredService<ProductionPlanningSetupService>();
            var profile = await setup.SetWorkcellProfileAsync(owner, cellId,
                new WorkcellProfileInput(cellCapacity, "parallel-slots", "Test capacity"));
            Assert.True(profile.IsSuccess, profile.Error?.ToString());
        }
        var tech1 = await SeedTechnicianAsync(root, orgId, owner.MembershipId, "Dr. Tech One", skillId);
        Guid? tech2 = techCount > 1
            ? await SeedTechnicianAsync(root, orgId, owner.MembershipId, "Dr. Tech Two", skillId)
            : null;
        Guid? itemId = null;
        Guid? locationId = null;
        if (stockQuantity > 0m)
        {
            using var scope = root.CreateScope();
            var inventory = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var item = await inventory.CreateItemAsync(owner, "ZIR-DISC", "Zirconia Disc", null,
                "Raw material", "pc", null, null);
            Assert.True(item.IsSuccess, item.Error?.ToString());
            var loc = await inventory.CreateLocationFullAsync(owner, "Main Rack", "RACK1", null);
            Assert.True(loc.IsSuccess, loc.Error?.ToString());
            var open = await inventory.OpenBalanceAsync(owner, item.Value.ItemId, loc.Value.LocationId,
                stockQuantity, "ADV-OPEN");
            Assert.True(open.IsSuccess, open.Error?.ToString());
            itemId = item.Value.ItemId;
            locationId = loc.Value.LocationId;
        }
        return new Lab(root, owner, orgId, branchId, cellId, equipmentId, skillId, tech1, tech2, itemId, locationId);
    }

    private static async Task<Guid> SeedTechnicianAsync(
        ServiceProvider root, Guid orgId, Guid actorMembershipId, string name, Guid skillId)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        db.Memberships.Add(new Membership
        {
            MembershipId = id, UserId = Guid.NewGuid(), OrgId = orgId,
            Status = MembershipStatus.Active, CreatedAtUtc = now
        });
        db.MemberSkills.Add(new MemberSkill
        {
            MembershipId = id, OrgId = orgId, SkillId = skillId, GrantedAtUtc = now
        });
        db.SkillEvidence.Add(new SkillEvidence
        {
            EvidenceId = Guid.NewGuid(), OrgId = orgId, MembershipId = id, SkillId = skillId,
            Kind = SkillEvidenceKind.Verified, Detail = $"Verified profile for {name}",
            ActorMembershipId = actorMembershipId, CreatedAtUtc = now
        });
        await db.SaveChangesAsync();
        return id;
    }

    private static async Task<Guid> CreateAcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Opt Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"OPT-{suffix}", "Crown", "Crown", "pc", 100m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"P-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static async Task<Guid> CreateTaskAsync(
        ServiceProvider root, MembershipContext ctx, Guid orgId, Guid caseId, string title, int minutes,
        Guid? skillId = null, Guid? cellId = null, Guid? equipmentId = null, string priority = "Normal",
        DateOnly? dueDate = null)
    {
        Guid taskId;
        using (var scope = root.CreateScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .CreateTaskAsync(ctx, caseId, new TaskInput(title, null, null, dueDate, skillId, priority));
            Assert.True(created.IsSuccess, created.Error?.ToString());
            taskId = created.Value.TaskId;
        }
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.TaskPlanningDetails.Add(new TaskPlanningDetail
            {
                TaskId = taskId, OrgId = orgId, CaseId = caseId, RequiredSkillId = skillId,
                RequiredWorkcellId = cellId, RequiredEquipmentId = equipmentId, PlannedMinutes = minutes,
                SetupMinutes = 0, CleanupMinutes = 0, CanInterrupt = false, RequiresTechnician = true,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }
        return taskId;
    }

    private static async Task<Guid> RequestAndExecuteAsync(
        ServiceProvider root, MembershipContext ctx, Guid orgId, string? idempotencyKey = null)
    {
        Guid runId;
        using (var scope = root.CreateScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
                .CreateRunAsync(ctx, new OptimizationRunRequest(null, 3, null, 60,
                    OptimizationPolicies.DueDateFirst, null, idempotencyKey));
            Assert.True(created.IsSuccess, created.Error?.ToString());
            runId = created.Value.RunId;
        }
        using (var scope = root.CreateScope())
        {
            var executed = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationExecutor>()
                .ExecuteRunAsync(orgId, runId);
            Assert.True(executed.IsSuccess, executed.Error?.ToString());
        }
        return runId;
    }

    private static async Task<OptimizationRunView> GetRunAsync(
        ServiceProvider root, MembershipContext ctx, Guid runId)
    {
        using var scope = root.CreateScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
            .GetRunAsync(ctx, runId);
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        return outcome.Value;
    }

    private static async Task<ScheduleDetailView> GetScheduleAsync(
        ServiceProvider root, MembershipContext ctx, Guid runId)
    {
        using var scope = root.CreateScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
            .GetScheduleAsync(ctx, runId);
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        return outcome.Value;
    }

    private static async Task<OptimizationResult> GetResultAsync(
        ServiceProvider root, MembershipContext ctx, Guid runId)
    {
        using var scope = root.CreateScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
            .GetRunResultAsync(ctx, runId);
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        Assert.NotNull(outcome.Value.Result);
        return outcome.Value.Result!;
    }

    private static async Task<OptimizationRunView> SubmitApprovePublishAsync(
        ServiceProvider root, MembershipContext owner, Guid orgId, Guid runId)
    {
        using (var scope = root.CreateScope())
        {
            var submitted = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
                .SubmitAsync(owner, runId, null);
            Assert.True(submitted.IsSuccess, submitted.Error?.ToString());
        }
        var submittedView = await GetRunAsync(root, owner, runId);
        var approver = Approver(orgId);
        using (var scope = root.CreateScope())
        {
            var approved = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
                .ApproveAsync(approver, runId, new OptimizationDecisionRequest("Approved by production manager", submittedView.RowVersion));
            Assert.True(approved.IsSuccess, approved.Error?.ToString());
        }
        var approvedView = await GetRunAsync(root, owner, runId);
        using (var scope = root.CreateScope())
        {
            var published = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
                .PublishAsync(approver, runId, approvedView.RowVersion);
            Assert.True(published.IsSuccess, published.Error?.ToString());
            return published.Value;
        }
    }

    private static async Task DrainOutboxAsync(ServiceProvider root)
    {
        using var scope = root.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
    }

    private static async Task<List<string>> AuditActionsAsync(ServiceProvider root, Guid orgId, string resourceKind)
    {
        await DrainOutboxAsync(root);
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        return await db.AuditEvents.IgnoreQueryFilters()
            .Where(a => a.TenantId == orgId && a.ResourceKind == resourceKind)
            .Select(a => a.Action).ToListAsync();
    }

    // =====================================================================
    // Scenario A: routing, optimization, review, publication, versioning, queries
    // =====================================================================

    [Fact]
    public async Task ScenarioA_Route_Optimize_Review_Publish_Supersede_And_Planning_Queries()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync(withEquipment: true, techCount: 1, stockQuantity: 5m);
        var caseId = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "A");
        Guid routingId;
        Guid version1Id;
        Guid v1SnapshotId;
        using (var scope = lab.Root.CreateScope())
        {
            var routingService = scope.ServiceProvider.GetRequiredService<ProductionRoutingService>();
            var created = await routingService.CreateAsync(lab.Owner, new RoutingCreateInput(
                "CROWN-A", "Crown A", "Crown", "Test crown routing",
                [
                    new RoutingOperationInput("scan", "Optical scan", null, lab.CellId, null, null,
                        lab.SkillId, 45, 5, 0, false, true, "Normal", false, [], null),
                    new RoutingOperationInput("mill", "Milling", null, lab.CellId, null, lab.EquipmentId,
                        lab.SkillId, 45, 5, 5, false, true, "High", false, ["scan"],
                        [new RoutingMaterialRequirementInput(lab.ItemId!.Value, 1m, "pc", "Any")])
                ]));
            Assert.True(created.IsSuccess, created.Error?.ToString());
            routingId = created.Value.RoutingId;
            version1Id = created.Value.Draft!.VersionId;
            var published = await routingService.PublishAsync(lab.Owner, routingId, "Initial release");
            Assert.True(published.IsSuccess, published.Error?.ToString());
            Assert.Equal("Published", published.Value.Status);

            var applied = await routingService.ApplyRoutingAsync(lab.Owner, caseId,
                new ApplyRoutingRequest(null, null, null));
            Assert.True(applied.IsSuccess, applied.Error?.ToString());
            Assert.False(applied.Value.Reused);
            Assert.Equal(2, applied.Value.TaskIds.Count);
            v1SnapshotId = applied.Value.SnapshotId;

            var appliedAgain = await routingService.ApplyRoutingAsync(lab.Owner, caseId,
                new ApplyRoutingRequest(routingId, version1Id, null));
            Assert.True(appliedAgain.IsSuccess, appliedAgain.Error?.ToString());
            Assert.True(appliedAgain.Value.Reused);
            Assert.Equal(v1SnapshotId, appliedAgain.Value.SnapshotId);
            Assert.Equal(applied.Value.TaskIds, appliedAgain.Value.TaskIds);
        }

        var taskIds = (await GetScheduleTaskIdsFromDb(lab.Root, caseId));
        Assert.Equal(2, taskIds.Count);

        // Idempotent run creation + background execution idempotency.
        var run1 = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId, "scenario-a-run-1");
        using (var scope = lab.Root.CreateScope())
        {
            var repeated = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>()
                .CreateRunAsync(lab.Owner, new OptimizationRunRequest(null, 3, null, 60,
                    OptimizationPolicies.DueDateFirst, null, "scenario-a-run-1"));
            Assert.True(repeated.IsSuccess);
            Assert.Equal(run1, repeated.Value.RunId);
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.Equal(1, await db.JobQueueItems.IgnoreQueryFilters()
                .CountAsync(j => j.TenantId == lab.OrgId && j.JobType == ProductionOptimizationJobTypes.Run
                    && j.IdempotencyKey == $"production-optimization-run:{run1:N}"));
        }
        var run1View = await GetRunAsync(lab.Root, lab.Owner, run1);
        Assert.Equal(OptimizationRunStatuses.Proposed, run1View.Status);
        Assert.Equal(ProductionOptimizationEngine.AlgorithmVersion, run1View.AlgorithmVersion);
        Assert.Equal(2, run1View.ScheduledCount);
        Assert.NotNull(run1View.ProposalPlanId);
        Assert.Equal("Draft", run1View.ProposalPlanStatus);
        using (var scope = lab.Root.CreateScope())
        {
            var executedAgain = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationExecutor>()
                .ExecuteRunAsync(lab.OrgId, run1);
            Assert.True(executedAgain.IsSuccess);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.Equal(1, await db.SchedulePlans.IgnoreQueryFilters()
                .CountAsync(p => p.OrgId == lab.OrgId && p.PlanId == run1View.ProposalPlanId));
        }
        var result1 = await GetResultAsync(lab.Root, lab.Owner, run1);
        Assert.Equal("Feasible", result1.Status);
        Assert.Equal(2, result1.Allocations.Count);
        Assert.Empty(result1.Unscheduled);
        Assert.Contains("not proven", result1.Metrics.OptimalityNote, StringComparison.OrdinalIgnoreCase);
        var scan = result1.Allocations.Single(a => a.OperationKey == "scan");
        var mill = result1.Allocations.Single(a => a.OperationKey == "mill");
        Assert.True(mill.StartUtc >= scan.EndUtc);
        Assert.Equal(lab.Tech1, scan.TechnicianMembershipId);
        Assert.Equal(lab.EquipmentId, mill.EquipmentId);
        Assert.Equal(lab.CellId, scan.WorkcellId);
        Assert.Contains("heuristic", result1.Metrics.OptimalityNote, StringComparison.OrdinalIgnoreCase);

        // Review lifecycle: submit -> approve -> publish.
        var published1 = await SubmitApprovePublishAsync(lab.Root, lab.Owner, lab.OrgId, run1);
        Assert.Equal(OptimizationRunStatuses.Published, published1.Status);
        Assert.NotNull(published1.PublishedAtUtc);
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var plan = await db.SchedulePlans.IgnoreQueryFilters().SingleAsync(p => p.PlanId == run1View.ProposalPlanId);
            var version = await db.ScheduleVersions.IgnoreQueryFilters()
                .SingleAsync(v => v.VersionId == run1View.ProposalVersionId);
            var allocations = await db.ScheduleAllocations.IgnoreQueryFilters()
                .Where(a => a.VersionId == version.VersionId).ToListAsync();
            Assert.Equal("Published", plan.Status);
            Assert.Equal("Published", version.Status);
            Assert.Equal(2, allocations.Count);
            var activation = await db.ProductionScheduleActivations.IgnoreQueryFilters()
                .SingleAsync(a => a.OrgId == lab.OrgId && a.BranchKey == Guid.Empty);
            Assert.Equal(run1, activation.ActiveRunId);
            var notifications = await db.Notifications.IgnoreQueryFilters()
                .Where(n => n.OrgId == lab.OrgId && n.RecipientUserId == lab.Owner.UserId)
                .Select(n => n.EventType).ToListAsync();
            Assert.Contains(NotificationEvents.ProductionScheduleApproved, notifications);
            Assert.Contains(NotificationEvents.ProductionSchedulePublished, notifications);
        }

        // Planning workspace read models reflect the live/published state.
        using (var scope = lab.Root.CreateScope())
        {
            var queries = scope.ServiceProvider.GetRequiredService<ProductionPlanningQueryService>();
            var overview = await queries.GetOverviewAsync(lab.Owner, null);
            Assert.True(overview.IsSuccess, overview.Error?.ToString());
            Assert.Equal(run1, overview.Value.ActiveScheduleRunId);
            Assert.Equal(2, overview.Value.ActiveScheduledTasks);
            Assert.Equal(0, overview.Value.ActiveUnscheduledTasks);
            Assert.Single(overview.Value.Capacity);
            Assert.NotEmpty(overview.Value.Insights);
            var backlog = await queries.GetBacklogAsync(lab.Owner, null);
            Assert.True(backlog.IsSuccess);
            Assert.Equal(2, backlog.Value.Total);
            Assert.All(backlog.Value.Items, item => Assert.True(item.MaterialReadiness is "ready" or "none"));
            var resources = await queries.GetResourcesAsync(lab.Owner, null, null, null);
            Assert.True(resources.IsSuccess);
            Assert.Single(resources.Value.Workcells);
            Assert.Single(resources.Value.Equipment);
            Assert.Contains(resources.Value.Technicians, t => t.MembershipId == lab.Tech1);
            Assert.Single(resources.Value.Calendars);
            var capacity = await queries.GetCapacityAsync(lab.Owner, null, null, null);
            Assert.True(capacity.IsSuccess);
            Assert.Single(capacity.Value.Workcells);
            Assert.Contains(capacity.Value.Technicians, t => t.ResourceId == lab.Tech1);
            Assert.Single(capacity.Value.Equipment);
            var insights = await queries.GetInsightsAsync(lab.Owner, null, null, null);
            Assert.True(insights.IsSuccess);
        }

        // Second publication supersedes the previous active schedule atomically.
        var run2 = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        await SubmitApprovePublishAsync(lab.Root, lab.Owner, lab.OrgId, run2);
        var run2View = await GetRunAsync(lab.Root, lab.Owner, run2);
        var run1ViewAfter = await GetRunAsync(lab.Root, lab.Owner, run1);
        Assert.Equal(OptimizationRunStatuses.Superseded, run1ViewAfter.Status);
        Assert.Equal(run2, run1ViewAfter.SupersededByRunId);
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var plan1 = await db.SchedulePlans.IgnoreQueryFilters().SingleAsync(p => p.PlanId == run1View.ProposalPlanId);
            var plan2 = await db.SchedulePlans.IgnoreQueryFilters().SingleAsync(p => p.PlanId == run2View.ProposalPlanId);
            var activation = await db.ProductionScheduleActivations.IgnoreQueryFilters()
                .SingleAsync(a => a.OrgId == lab.OrgId && a.BranchKey == Guid.Empty);
            Assert.Equal("Superseded", plan1.Status);
            Assert.Equal("Published", plan2.Status);
            Assert.Equal(run2, activation.ActiveRunId);
            var versions = await db.ScheduleVersions.IgnoreQueryFilters()
                .Where(v => v.VersionId == run1View.ProposalVersionId).ToListAsync();
            Assert.Equal("Superseded", versions.Single().Status);
        }
        var schedule = await GetScheduleAsync(lab.Root, lab.Owner, run2);
        Assert.True(schedule.IsActiveSchedule);
        Assert.All(schedule.ExecutionStates, s => Assert.Equal("Open", s.TaskStatus));
        Assert.Contains(schedule.PriorVersions, v => v.RunId == run1);

        // Scenario E part 1: stale input blocks publication; active schedule stays intact.
        var run3 = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var submitted = await svc.SubmitAsync(lab.Owner, run3, null);
            Assert.True(submitted.IsSuccess, submitted.Error?.ToString());
        }
        var run3Submitted = await GetRunAsync(lab.Root, lab.Owner, run3);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var approved = await svc.ApproveAsync(Approver(lab.OrgId), run3,
                new OptimizationDecisionRequest("Approve before input change", run3Submitted.RowVersion));
            Assert.True(approved.IsSuccess, approved.Error?.ToString());
        }
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var task = await db.ProductionTasks.IgnoreQueryFilters().FirstAsync(t => t.TaskId == taskIds[0]);
            task.DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
            await db.SaveChangesAsync();
        }
        var run3Approved = await GetRunAsync(lab.Root, lab.Owner, run3);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var stale = await svc.PublishAsync(Approver(lab.OrgId), run3, run3Approved.RowVersion);
            Assert.True(stale.IsFailure);
            Assert.Equal("proposal.stale", stale.Error!.Code);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var activeRun = await db.OptimizationRuns.IgnoreQueryFilters().SingleAsync(r => r.RunId == run2);
            var staleRun = await db.OptimizationRuns.IgnoreQueryFilters().SingleAsync(r => r.RunId == run3);
            Assert.Equal(OptimizationRunStatuses.Published, activeRun.Status);
            Assert.Equal(OptimizationRunStatuses.Approved, staleRun.Status);
            var plan2 = await db.SchedulePlans.IgnoreQueryFilters().SingleAsync(p => p.PlanId == run2View.ProposalPlanId);
            Assert.Equal("Published", plan2.Status);
        }
        var actions = await AuditActionsAsync(lab.Root, lab.OrgId, "optimization-run");
        Assert.Contains("production.optimization.completed", actions);
        Assert.Contains("production.optimization.published", actions);
        Assert.Contains("production.optimization.publish-rejected", actions);
        Assert.Contains("production.schedule.superseded", actions);
    }

    private static async Task<List<Guid>> GetScheduleTaskIdsFromDb(ServiceProvider root, Guid caseId)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        return await db.ProductionTasks.IgnoreQueryFilters()
            .Where(t => t.CaseId == caseId).OrderBy(t => t.CreatedAtUtc).ThenBy(t => t.TaskId)
            .Select(t => t.TaskId).ToListAsync();
    }

    // =====================================================================
    // Scenario B: equipment downtime simulation + re-plan with active intact
    // =====================================================================

    [Fact]
    public async Task ScenarioB_EquipmentDowntime_Simulation_And_Replan_Preserve_Active_Until_Publish()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync(withEquipment: true, techCount: 1);
        var caseId = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "B");
        var scanTask = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Optical scan", 60,
            lab.SkillId, lab.CellId, null);
        var millTask = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Mill crown", 60,
            lab.SkillId, lab.CellId, lab.EquipmentId);
        var baselineRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        await SubmitApprovePublishAsync(lab.Root, lab.Owner, lab.OrgId, baselineRun);
        var baselineResult = await GetResultAsync(lab.Root, lab.Owner, baselineRun);
        Assert.Equal(2, baselineResult.Allocations.Count);

        // What-if: scheduled equipment downtime in the future.
        SimulationDetailsView simulation;
        using (var scope = lab.Root.CreateScope())
        {
            var sim = scope.ServiceProvider.GetRequiredService<ProductionSimulationService>();
            var outcome = await sim.RunAsync(lab.Owner, new SimulationRequest(
                "Mill downtime what-if", SimulationScenarioTypes.EquipmentDowntime, baselineRun, null,
                null, null, null, null, null,
                [lab.EquipmentId!.Value], null, null, null, null));
            Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
            simulation = outcome.Value;
        }
        Assert.NotNull(simulation.Result);
        Assert.Equal(2, simulation.Result!.BaselineResult.Allocations.Count);
        Assert.Single(simulation.Result.ScenarioResult.Allocations);
        Assert.Contains(simulation.Result.ScenarioResult.Unscheduled,
            u => u.TaskId == millTask && u.Code == "equipment-unavailable");
        Assert.Contains(simulation.Result.Comparison.AffectedTasks,
            t => t.TaskId == millTask && t.ChangeType == "NoLongerScheduled");
        Assert.Contains(simulation.Result.Comparison.ResourceConflicts, r => r.Contains("Equipment", StringComparison.Ordinal));
        Assert.True(simulation.Summary.MakespanDelta <= 0);

        // Simulation never mutates tasks, schedules, equipment or inventory.
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.Equal(0, await db.EquipmentDowntimeIntervals.IgnoreQueryFilters().CountAsync(d => d.OrgId == lab.OrgId));
            var tasks = await db.ProductionTasks.IgnoreQueryFilters().Where(t => t.CaseId == caseId).ToListAsync();
            Assert.All(tasks, t => Assert.Equal(ProductionTaskStatus.Open, t.Status));
            Assert.Equal(1, await db.SchedulePlans.IgnoreQueryFilters().CountAsync(p => p.OrgId == lab.OrgId));
            Assert.Equal(0, await db.Reservations.IgnoreQueryFilters().CountAsync(r => r.OrgId == lab.OrgId));
            var activeRun = await db.OptimizationRuns.IgnoreQueryFilters().SingleAsync(r => r.RunId == baselineRun);
            Assert.Equal(OptimizationRunStatuses.Published, activeRun.Status);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var simSvc = scope.ServiceProvider.GetRequiredService<ProductionSimulationService>();
            var listed = await simSvc.ListAsync(lab.Owner, null, 10);
            Assert.True(listed.IsSuccess);
            var found = Assert.Single(listed.Value, s => s.SimulationId == simulation.Summary.SimulationId);
            Assert.Equal(SimulationScenarioTypes.EquipmentDowntime, found.ScenarioType);
            var details = await simSvc.GetAsync(lab.Owner, simulation.Summary.SimulationId);
            Assert.True(details.IsSuccess);
            Assert.NotNull(details.Value.Result);
            var envelope = await simSvc.GetResultAsync(lab.Owner, simulation.Summary.SimulationId);
            Assert.True(envelope.IsSuccess);
        }

        // Record authoritative open downtime, then create a new proposal while
        // the previous active schedule remains published and intact.
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            db.EquipmentDowntimeIntervals.Add(new EquipmentDowntimeInterval
            {
                DowntimeId = Guid.NewGuid(), OrgId = lab.OrgId, EquipmentId = lab.EquipmentId!.Value,
                StartedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-5), ExpectedEndAtUtc = DateTimeOffset.UtcNow.AddDays(2),
                Reason = "Spindle failure", StartSource = "Manual",
                RecordedByMembershipId = lab.Owner.MembershipId, RecordedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }
        var replanRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        var replanView = await GetRunAsync(lab.Root, lab.Owner, replanRun);
        Assert.Equal(OptimizationRunStatuses.Proposed, replanView.Status);
        var replanResult = await GetResultAsync(lab.Root, lab.Owner, replanRun);
        var scanAllocation = Assert.Single(replanResult.Allocations);
        Assert.Equal(scanTask, scanAllocation.TaskId);
        Assert.Contains(replanResult.Unscheduled, u => u.TaskId == millTask && u.Code == "equipment-unavailable");

        // Active schedule still points at baseline until the new proposal publishes.
        var activeBefore = await GetRunAsync(lab.Root, lab.Owner, baselineRun);
        Assert.Equal(OptimizationRunStatuses.Published, activeBefore.Status);
        var baselineSchedule = await GetScheduleAsync(lab.Root, lab.Owner, baselineRun);
        Assert.True(baselineSchedule.IsActiveSchedule);

        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            Assert.True((await svc.SubmitAsync(lab.Owner, replanRun, null)).IsSuccess);
        }
        var submitted = await GetRunAsync(lab.Root, lab.Owner, replanRun);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var approved = await svc.ApproveAsync(Approver(lab.OrgId), replanRun,
                new OptimizationDecisionRequest("Continue with alternate work", submitted.RowVersion));
            Assert.True(approved.IsSuccess, approved.Error?.ToString());
        }
        var approvedView = await GetRunAsync(lab.Root, lab.Owner, replanRun);
        Assert.Equal(OptimizationRunStatuses.Published,
            (await GetRunAsync(lab.Root, lab.Owner, baselineRun)).Status);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var published = await svc.PublishAsync(Approver(lab.OrgId), replanRun, approvedView.RowVersion);
            Assert.True(published.IsSuccess, published.Error?.ToString());
        }
        Assert.Equal(OptimizationRunStatuses.Superseded,
            (await GetRunAsync(lab.Root, lab.Owner, baselineRun)).Status);
        var replanSchedule = await GetScheduleAsync(lab.Root, lab.Owner, replanRun);
        Assert.True(replanSchedule.IsActiveSchedule);
        Assert.Equal(OptimizationRunStatuses.Published, replanSchedule.Run.Status);
    }

    // =====================================================================
    // Scenario C: technician absence simulation and leave-driven re-plan
    // =====================================================================

    [Fact]
    public async Task ScenarioC_TechnicianAbsence_Simulation_And_Leave_Replan()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync(withEquipment: false, techCount: 2);
        Assert.NotNull(lab.Tech2);
        var caseId = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "C");
        var task1 = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Milling unit 1", 60,
            lab.SkillId, lab.CellId, null);
        var task2 = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Milling unit 2", 60,
            lab.SkillId, lab.CellId, null);
        var baselineRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        await SubmitApprovePublishAsync(lab.Root, lab.Owner, lab.OrgId, baselineRun);
        var baselineResult = await GetResultAsync(lab.Root, lab.Owner, baselineRun);
        Assert.Equal(2, baselineResult.Allocations.Count);
        Assert.Contains(baselineResult.Allocations, a => a.TechnicianMembershipId == lab.Tech1);
        Assert.Contains(baselineResult.Allocations, a => a.TechnicianMembershipId == lab.Tech2);

        // Both technicians absent: unscheduled with technician-unavailable.
        using (var scope = lab.Root.CreateScope())
        {
            var sim = scope.ServiceProvider.GetRequiredService<ProductionSimulationService>();
            var absentSim = await sim.RunAsync(lab.Owner, new SimulationRequest(
                "Both techs absent", SimulationScenarioTypes.TechnicianAbsence, baselineRun, null,
                null, null, null, null, null, null, null,
                [lab.Tech1, lab.Tech2!.Value], null, null));
            Assert.True(absentSim.IsSuccess, absentSim.Error?.ToString());
            var scenario = absentSim.Value.Result!.ScenarioResult;
            Assert.Empty(scenario.Allocations);
            Assert.Equal(2, scenario.Unscheduled.Count);
            Assert.All(scenario.Unscheduled, u => Assert.Equal("technician-unavailable", u.Code));
            Assert.Equal(-2, absentSim.Value.Result.Comparison.ScheduledDelta);
            Assert.Contains(absentSim.Value.Result.Comparison.ResourceConflicts,
                r => r.Contains("Technician", StringComparison.Ordinal));
        }

        // Only Tech1 absent via simulation: Tech2 covers both tasks sequentially.
        using (var scope = lab.Root.CreateScope())
        {
            var sim = scope.ServiceProvider.GetRequiredService<ProductionSimulationService>();
            var oneAbsent = await sim.RunAsync(lab.Owner, new SimulationRequest(
                "Tech one absent", SimulationScenarioTypes.TechnicianAbsence, null, null,
                null, null, null, null, null, null, null, [lab.Tech1], null, null));
            Assert.True(oneAbsent.IsSuccess, oneAbsent.Error?.ToString());
            var scenario = oneAbsent.Value.Result!.ScenarioResult;
            Assert.Equal(2, scenario.Allocations.Count);
            Assert.All(scenario.Allocations, a => Assert.Equal(lab.Tech2!.Value, a.TechnicianMembershipId));
            Assert.StartsWith("published-run:", oneAbsent.Value.Result.BaselineSource);
        }

        // Live approved leave for Tech1: new proposal uses Tech2 while active remains intact.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            db.LeaveRequests.Add(new LeaveRequest
            {
                RequestId = Guid.NewGuid(), OrgId = lab.OrgId, MembershipId = lab.Tech1,
                Kind = LeaveKind.Leave, FromDate = today.AddDays(-1), ToDate = today.AddDays(6),
                Reason = "Approved absence", Status = LeaveRequestStatus.Approved,
                CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }
        var replanRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        var replan = await GetResultAsync(lab.Root, lab.Owner, replanRun);
        Assert.Equal(2, replan.Allocations.Count);
        Assert.All(replan.Allocations, a => Assert.Equal(lab.Tech2!.Value, a.TechnicianMembershipId));
        Assert.Equal(OptimizationRunStatuses.Published,
            (await GetRunAsync(lab.Root, lab.Owner, baselineRun)).Status);

        using (var scope = lab.Root.CreateScope())
        {
            var resources = scope.ServiceProvider.GetRequiredService<ProductionPlanningQueryService>();
            var view = await resources.GetResourcesAsync(lab.Owner, null, null, null);
            Assert.True(view.IsSuccess);
            var tech1 = view.Value.Technicians.Single(t => t.MembershipId == lab.Tech1);
            Assert.True(tech1.UnavailableNow);
            Assert.Contains(tech1.UnavailabilityReasons, r => r.Contains("leave", StringComparison.OrdinalIgnoreCase));
        }

        await SubmitApprovePublishAsync(lab.Root, lab.Owner, lab.OrgId, replanRun);
        var publishedReplan = await GetScheduleAsync(lab.Root, lab.Owner, replanRun);
        Assert.True(publishedReplan.IsActiveSchedule);
        Assert.Equal(2, publishedReplan.Result!.Allocations.Count);
        Assert.NotEqual(Guid.Empty, task1);
        Assert.NotEqual(Guid.Empty, task2);
    }

    // =====================================================================
    // Scenario D: material shortage simulation and cumulative shortage
    // =====================================================================

    [Fact]
    public async Task ScenarioD_MaterialShortage_Simulation_And_Actual_Shortage_Without_Reservation()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync(withEquipment: false, techCount: 1, stockQuantity: 5m);
        var caseId = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "D");
        var task1 = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Milling unit A", 60,
            lab.SkillId, lab.CellId, null);
        using (var scope = lab.Root.CreateScope())
        {
            var reqs = scope.ServiceProvider.GetRequiredService<MaterialRequirementService>();
            var req = await reqs.CreateAsync(lab.Owner, task1,
                new CreateMaterialRequirementInput(lab.ItemId!.Value, 5m, "pc", "Any", "Zirconia disc"));
            Assert.True(req.IsSuccess, req.Error?.ToString());
        }
        var baselineRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        await SubmitApprovePublishAsync(lab.Root, lab.Owner, lab.OrgId, baselineRun);
        var baselineResult = await GetResultAsync(lab.Root, lab.Owner, baselineRun);
        Assert.Single(baselineResult.Allocations);

        // What-if material shortage: simulated availability 2 < required 5.
        using (var scope = lab.Root.CreateScope())
        {
            var sim = scope.ServiceProvider.GetRequiredService<ProductionSimulationService>();
            var outcome = await sim.RunAsync(lab.Owner, new SimulationRequest(
                "Resin shortage", SimulationScenarioTypes.MaterialShortage, baselineRun, null,
                null, null, null, null, null, null, null, null,
                [new SimulationMaterialShortageInput(lab.ItemId!.Value, 2m)], null));
            Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
            var scenario = outcome.Value.Result!.ScenarioResult;
            Assert.Empty(scenario.Allocations);
            var unscheduled = Assert.Single(scenario.Unscheduled);
            Assert.Equal("material-shortage", unscheduled.Code);
            Assert.Contains(outcome.Value.Result.Comparison.ResourceConflicts,
                r => r.Contains("Material shortage", StringComparison.Ordinal));
        }

        // No live mutation or reservation from simulation.
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.Equal(0, await db.Reservations.IgnoreQueryFilters().CountAsync(r => r.OrgId == lab.OrgId));
        }
        using (var scope = lab.Root.CreateScope())
        {
            var inventory = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var planning = await inventory.GetPlanningAvailabilityAsync(lab.OrgId, [lab.ItemId!.Value]);
            Assert.Equal(5m, planning[lab.ItemId.Value].Available);
            Assert.Equal(0m, planning[lab.ItemId.Value].Reserved);
        }

        // Real cumulative shortage: second task also needs 3 units (total 8 > 5).
        var task2 = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Milling unit B", 60,
            lab.SkillId, lab.CellId, null);
        using (var scope = lab.Root.CreateScope())
        {
            var reqs = scope.ServiceProvider.GetRequiredService<MaterialRequirementService>();
            var req = await reqs.CreateAsync(lab.Owner, task2,
                new CreateMaterialRequirementInput(lab.ItemId!.Value, 3m, "pc", "Any", "Extra disc"));
            Assert.True(req.IsSuccess, req.Error?.ToString());
        }
        var shortageRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        var shortageResult = await GetResultAsync(lab.Root, lab.Owner, shortageRun);
        Assert.Single(shortageResult.Allocations);
        var shortTask = Assert.Single(shortageResult.Unscheduled);
        Assert.Equal("material-shortage", shortTask.Code);
        Assert.Contains("Zirconia Disc", shortTask.Detail, StringComparison.Ordinal);

        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.Equal(0, await db.Reservations.IgnoreQueryFilters().CountAsync(r => r.OrgId == lab.OrgId));
            var backlog = await scope.ServiceProvider.GetRequiredService<ProductionPlanningQueryService>()
                .GetBacklogAsync(lab.Owner, null);
            Assert.True(backlog.IsSuccess);
            Assert.Contains(backlog.Value.Items,
                i => i.TaskId == task2 && i.MaterialReadiness == "shortage");
            Assert.Equal(OptimizationRunStatuses.Published,
                (await db.OptimizationRuns.IgnoreQueryFilters().SingleAsync(r => r.RunId == baselineRun)).Status);
        }

        // Restock resolves the shortage in a fresh run without reserving inventory.
        using (var scope = lab.Root.CreateScope())
        {
            var inventory = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var open = await inventory.AdjustAsync(lab.Owner, lab.ItemId!.Value, lab.LocationId!.Value,
                5m, "Restock after shortage", "ADV-RESTOCK");
            Assert.True(open.IsSuccess, open.Error?.ToString());
        }
        var restockedRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        var restocked = await GetResultAsync(lab.Root, lab.Owner, restockedRun);
        Assert.Equal(2, restocked.Allocations.Count);
        Assert.Empty(restocked.Unscheduled);
        using (var scope = lab.Root.CreateScope())
        {
            var inventory = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var planning = await inventory.GetPlanningAvailabilityAsync(lab.OrgId, [lab.ItemId!.Value]);
            Assert.Equal(10m, planning[lab.ItemId.Value].Available);
            Assert.Equal(0m, planning[lab.ItemId.Value].Reserved);
        }
    }

    // =====================================================================
    // Scenario E: outdated proposal + concurrent publication prevention
    // =====================================================================

    [Fact]
    public async Task ScenarioE_Concurrent_Publication_Is_Serialized_Single_Active_Schedule()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync(withEquipment: false, techCount: 1);
        var caseId = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "E");
        var taskId = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Milling unit", 60,
            lab.SkillId, lab.CellId, null);
        Assert.NotEqual(Guid.Empty, taskId);
        var baselineRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        await SubmitApprovePublishAsync(lab.Root, lab.Owner, lab.OrgId, baselineRun);

        var concurrentRun = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var submitted = await svc.SubmitAsync(lab.Owner, concurrentRun, null);
            Assert.True(submitted.IsSuccess, submitted.Error?.ToString());
        }
        var submittedView = await GetRunAsync(lab.Root, lab.Owner, concurrentRun);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var badApprove = await svc.ApproveAsync(Approver(lab.OrgId), concurrentRun,
                new OptimizationDecisionRequest("Wrong version", "AAAA"));
            Assert.True(badApprove.IsFailure);
            Assert.Equal("conflict", badApprove.Error!.Code);
            var approved = await svc.ApproveAsync(Approver(lab.OrgId), concurrentRun,
                new OptimizationDecisionRequest("Approved", submittedView.RowVersion));
            Assert.True(approved.IsSuccess, approved.Error?.ToString());
        }

        using var scopeA = lab.Root.CreateScope();
        using var scopeB = lab.Root.CreateScope();
        var svcA = scopeA.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
        var svcB = scopeB.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
        var outcomes = await Task.WhenAll(
            Task.Run(() => svcA.PublishAsync(Approver(lab.OrgId), concurrentRun, null)),
            Task.Run(() => svcB.PublishAsync(Approver(lab.OrgId), concurrentRun, null)));
        Assert.Equal(1, outcomes.Count(o => o.IsSuccess));
        var loser = Assert.Single(outcomes, o => o.IsFailure);
        Assert.True(loser.Error!.Code is "conflict" or "production.publish-conflict", loser.Error.Code);

        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.Equal(1, await db.OptimizationRuns.IgnoreQueryFilters()
                .CountAsync(r => r.OrgId == lab.OrgId && r.Status == OptimizationRunStatuses.Published));
            Assert.Equal(1, await db.SchedulePlans.IgnoreQueryFilters()
                .CountAsync(p => p.OrgId == lab.OrgId && p.Status == "Published"));
            var activation = await db.ProductionScheduleActivations.IgnoreQueryFilters()
                .SingleAsync(a => a.OrgId == lab.OrgId && a.BranchKey == Guid.Empty);
            Assert.Equal(concurrentRun, activation.ActiveRunId);
            Assert.Equal(OptimizationRunStatuses.Superseded,
                (await db.OptimizationRuns.IgnoreQueryFilters().SingleAsync(r => r.RunId == baselineRun)).Status);
        }
    }

    // =====================================================================
    // Scenario F: manual moves/reassignments, delegated hold, permissions
    // =====================================================================

    [Fact]
    public async Task ScenarioF_Manual_Adjustments_Are_Validated_Audited_And_Permission_Gated()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync(withEquipment: false, techCount: 2);
        Assert.NotNull(lab.Tech2);
        var caseId = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "F");
        var task1 = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Milling first", 60,
            lab.SkillId, lab.CellId, null);
        var task2 = await CreateTaskAsync(lab.Root, lab.Owner, lab.OrgId, caseId, "Milling second", 60,
            lab.SkillId, lab.CellId, null);
        var unqualifiedSkill = await SeedEmptySkillAsync(lab.Root, lab.OrgId);
        var unqualified = await SeedTechnicianAsync(lab.Root, lab.OrgId, lab.Owner.MembershipId,
            "Unqualified Tech", unqualifiedSkill);
        var runId = await RequestAndExecuteAsync(lab.Root, lab.Owner, lab.OrgId);
        var schedule = await GetScheduleAsync(lab.Root, lab.Owner, runId);
        Assert.Equal(OptimizationRunStatuses.Proposed, schedule.Run.Status);
        Assert.Equal(2, schedule.Result!.Allocations.Count);
        var first = schedule.Result.Allocations.OrderBy(a => a.StartUtc).First();
        var second = schedule.Result.Allocations.OrderBy(a => a.StartUtc).Last();

        // Valid manual move on the proposed schedule.
        var newStart = second.StartUtc.AddMinutes(120);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var moved = await svc.MoveAllocationAsync(lab.Owner, runId, second.TaskId,
                new ProposalAllocationMoveRequest(lab.CellId, newStart, second.TechnicianMembershipId, false,
                    second.EquipmentId, false, true, "Reserve an urgent slot", schedule.Run.RowVersion));
            Assert.True(moved.IsSuccess, moved.Error?.ToString());
            var updated = moved.Value.Result!.Allocations.Single(a => a.TaskId == second.TaskId);
            Assert.Equal(newStart, updated.StartUtc);
            Assert.True(updated.IsManual);
            Assert.True(updated.Locked);
            Assert.Equal("Reserve an urgent slot", updated.ManualReason);
            Assert.NotNull(moved.Value.Result.Metrics.OptimalityNote);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var mirror = await db.ScheduleAllocations.IgnoreQueryFilters()
                .SingleAsync(a => a.TaskId == second.TaskId && a.OrgId == lab.OrgId);
            Assert.Equal(newStart, mirror.StartUtc);
            Assert.True(mirror.IsManual);
            Assert.Equal("Reserve an urgent slot", mirror.ManualReason);
        }
        var afterMove = await GetScheduleAsync(lab.Root, lab.Owner, runId);
        Assert.NotEqual(schedule.Run.RowVersion, afterMove.Run.RowVersion);

        // Invalid move: capacity/overlap conflict on the single-slot workcell.
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var rejected = await svc.MoveAllocationAsync(lab.Owner, runId, second.TaskId,
                new ProposalAllocationMoveRequest(lab.CellId, first.StartUtc, second.TechnicianMembershipId, false,
                    null, false, null, "Overlap attempt", afterMove.Run.RowVersion));
            Assert.True(rejected.IsFailure);
            Assert.Equal("proposal.manual-conflict", rejected.Error!.Code);
            Assert.Contains("rejected", rejected.Error.Message, StringComparison.OrdinalIgnoreCase);
        }
        var stillMoved = await GetResultAsync(lab.Root, lab.Owner, runId);
        Assert.Equal(newStart, stillMoved.Allocations.Single(a => a.TaskId == second.TaskId).StartUtc);

        // Invalid reassignment: technician present in the snapshot but unqualified.
        var currentSchedule = await GetScheduleAsync(lab.Root, lab.Owner, runId);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var rejected = await svc.ReassignAllocationAsync(lab.Owner, runId, second.TaskId,
                new ProposalAllocationReassignRequest(unqualified, false, "Try unqualified tech",
                    currentSchedule.Run.RowVersion));
            Assert.True(rejected.IsFailure);
            Assert.Equal("proposal.manual-conflict", rejected.Error!.Code);
            Assert.Contains("skill", rejected.Error.Message, StringComparison.OrdinalIgnoreCase);
        }

        // Valid reassignment to the other qualified technician.
        var otherTech = second.TechnicianMembershipId == lab.Tech1 ? lab.Tech2!.Value : lab.Tech1;
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var reassigned = await svc.ReassignAllocationAsync(lab.Owner, runId, second.TaskId,
                new ProposalAllocationReassignRequest(otherTech, false, "Balance qualified staff",
                    currentSchedule.Run.RowVersion));
            Assert.True(reassigned.IsSuccess, reassigned.Error?.ToString());
            var updated = reassigned.Value.Result!.Allocations.Single(a => a.TaskId == second.TaskId);
            Assert.Equal(otherTech, updated.TechnicianMembershipId);
            Assert.Equal("Balance qualified staff", updated.ManualReason);
        }

        // Move into the past is rejected.
        var movedSchedule = await GetScheduleAsync(lab.Root, lab.Owner, runId);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var past = await svc.MoveAllocationAsync(lab.Owner, runId, second.TaskId,
                new ProposalAllocationMoveRequest(lab.CellId, DateTimeOffset.UtcNow.AddMinutes(-120),
                    otherTech, false, null, false, null, "Past move", movedSchedule.Run.RowVersion));
            Assert.True(past.IsFailure);
            Assert.Equal("proposal.manual-conflict", past.Error!.Code);
        }

        // Delegated hold through ProductionService.
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var held = await svc.HoldTaskAsync(lab.Owner, task2,
                new ProposalHoldRequest("Waiting for patient shade approval", null));
            Assert.True(held.IsSuccess, held.Error?.ToString());
            Assert.Equal("Blocked", held.Value.Status);
            Assert.Equal("Waiting for patient shade approval", held.Value.StatusNote);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var task = await db.ProductionTasks.IgnoreQueryFilters().SingleAsync(t => t.TaskId == task2);
            Assert.Equal(ProductionTaskStatus.Blocked, task.Status);
            var caseEvents = await db.CaseEvents.IgnoreQueryFilters()
                .Where(e => e.CaseId == caseId && e.Action == "case.task-blocked").ToListAsync();
            Assert.Single(caseEvents);
            var backlog = await scope.ServiceProvider.GetRequiredService<ProductionPlanningQueryService>()
                .GetBacklogAsync(lab.Owner, null);
            Assert.True(backlog.IsSuccess);
            var blocked = Assert.Single(backlog.Value.Items, i => i.TaskId == task2);
            Assert.Equal("task-blocked", blocked.BlockedCode);
            var overview = await scope.ServiceProvider.GetRequiredService<ProductionPlanningQueryService>()
                .GetOverviewAsync(lab.Owner, null);
            Assert.True(overview.IsSuccess);
            Assert.Contains(overview.Value.BlockedTaskPreviews, p => p.TaskId == task2);
            Assert.Contains(overview.Value.Insights, i => i.Code == "blocked-tasks");
        }

        // Audit trail includes previous/new/user/timestamp/reason for manual moves
        // and explicit rejected attempts + delegated hold.
        var actions = await AuditActionsAsync(lab.Root, lab.OrgId, "optimization-run");
        Assert.Contains("production.proposal.manual-moved", actions);
        Assert.Contains("production.proposal.manual-move-rejected", actions);
        Assert.Contains("production.proposal.manual-reassign-rejected", actions);
        Assert.Contains("production.proposal.manual-reassigned", actions);
        using (var scope = lab.Root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var movedAudit = await db.AuditEvents.IgnoreQueryFilters().FirstAsync(a =>
                a.TenantId == lab.OrgId && a.Action == "production.proposal.manual-moved");
            Assert.Contains("before=", movedAudit.Detail);
            Assert.Contains("after=", movedAudit.Detail);
            Assert.Contains("by=", movedAudit.Detail);
            Assert.Contains("at=", movedAudit.Detail);
            Assert.Equal("Reserve an urgent slot", movedAudit.Reason);
            Assert.Equal(lab.Owner.MembershipId.ToString(), movedAudit.ActorId);
            var rejectedAudit = await db.AuditEvents.IgnoreQueryFilters().FirstAsync(a =>
                a.TenantId == lab.OrgId && a.Action == "production.proposal.manual-move-rejected");
            Assert.Equal("denied", rejectedAudit.Outcome);
            Assert.Equal("Overlap attempt", rejectedAudit.Reason);
        }
        var taskActions = await AuditActionsAsync(lab.Root, lab.OrgId, "task");
        Assert.Contains("production.planning.task-held", taskActions);

        // Permissions and tenant/branch isolation (fail closed).
        var readOnly = new MembershipContext(lab.Owner.UserId, lab.Owner.MembershipId, lab.OrgId, null,
            false, ["scheduling.read"], 1);
        var manageOnly = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), lab.OrgId, null,
            false, ["scheduling.manage", "scheduling.read"], 1);
        var approveOnly = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), lab.OrgId, null,
            false, ["scheduling.approve", "scheduling.read"], 1);
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionOptimizationService>();
            var createDenied = await svc.CreateRunAsync(readOnly, new OptimizationRunRequest(
                null, 2, null, 60, null, null, null));
            Assert.Equal("forbidden", createDenied.Error!.Code);
            var moveDenied = await svc.MoveAllocationAsync(readOnly, runId, second.TaskId,
                new ProposalAllocationMoveRequest(lab.CellId, newStart, null, false, null, false, null,
                    "Denied move", null));
            Assert.Equal("forbidden", moveDenied.Error!.Code);
            var submitDenied = await svc.SubmitAsync(readOnly, runId, null);
            Assert.Equal("forbidden", submitDenied.Error!.Code);
            var approveDenied = await svc.ApproveAsync(manageOnly, runId,
                new OptimizationDecisionRequest("No approve", null));
            Assert.Equal("forbidden", approveDenied.Error!.Code);
            var publishDenied = await svc.PublishAsync(approveOnly, runId, null);
            Assert.Equal("forbidden", publishDenied.Error!.Code);
            var holdDenied = await svc.HoldTaskAsync(readOnly, task1,
                new ProposalHoldRequest("Denied hold", null));
            Assert.Equal("forbidden", holdDenied.Error!.Code);
            var foreignTenant = readOnly with { OrgId = Guid.NewGuid(), Permissions = ["scheduling.read"] };
            var hidden = await svc.GetRunAsync(foreignTenant, runId);
            Assert.Equal("not-found", hidden.Error!.Code);
            var foreignMove = await svc.MoveAllocationAsync(
                foreignTenant with { Permissions = ["scheduling.manage"] }, runId, second.TaskId,
                new ProposalAllocationMoveRequest(lab.CellId, newStart, null, false, null, false, null,
                    "Cross tenant", null));
            Assert.Equal("not-found", foreignMove.Error!.Code);
            var branchScoped = readOnly with { BranchId = Guid.NewGuid() };
            var branchHidden = await svc.GetRunAsync(branchScoped, runId);
            Assert.Equal("not-found", branchHidden.Error!.Code);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var setup = scope.ServiceProvider.GetRequiredService<ProductionPlanningSetupService>();
            var foreign = readOnly with { OrgId = Guid.NewGuid() };
            var calendars = await setup.ListCalendarsAsync(foreign);
            Assert.True(calendars.IsSuccess);
            Assert.Empty(calendars.Value);
        }
    }

    private static async Task<Guid> SeedEmptySkillAsync(ServiceProvider root, Guid orgId)
    {
        var id = Guid.NewGuid();
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        db.Skills.Add(new Skill { SkillId = id, OrgId = orgId, Name = $"Unused {id:N}", CreatedAtUtc = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return id;
    }

    // =====================================================================
    // Routing versioning, calendars, capacity profiles and unavailability
    // =====================================================================

    [Fact]
    public async Task Routing_Versions_Are_Immutable_And_Calendars_Profiles_Unavailability_Validate()
    {
        await TestDatabaseSetup.ResetAsync();
        var lab = await SetupLabAsync(withEquipment: true, techCount: 1, stockQuantity: 5m);
        var caseId = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "R1");
        var case2 = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "R2");
        var case3 = await CreateAcceptedCaseAsync(lab.Root, lab.Owner, "R3");

        using var scope = lab.Root.CreateScope();
        var routing = scope.ServiceProvider.GetRequiredService<ProductionRoutingService>();
        var invalidCycle = await routing.CreateAsync(lab.Owner, new RoutingCreateInput(
            "CYCLE", "Cycle routing", "Crown", null,
            [
                new RoutingOperationInput("a", "Op A", null, null, null, null, null, 30, 0, 0,
                    false, true, "Normal", false, ["b"], null),
                new RoutingOperationInput("b", "Op B", null, null, null, null, null, 30, 0, 0,
                    false, true, "Normal", false, ["a"], null)
            ]));
        Assert.True(invalidCycle.IsFailure);
        Assert.Contains("cycle", invalidCycle.Error!.Message, StringComparison.OrdinalIgnoreCase);

        var unknownCell = await routing.CreateAsync(lab.Owner, new RoutingCreateInput(
            "BADCELL", "Bad cell", "Crown", null,
            [new RoutingOperationInput("a", "Op A", null, Guid.NewGuid(), null, null, null, 30, 0, 0,
                false, true, null, false, [], null)]));
        Assert.True(unknownCell.IsFailure);
        Assert.Contains("workcell", unknownCell.Error!.Message, StringComparison.OrdinalIgnoreCase);

        var badUnit = await routing.CreateAsync(lab.Owner, new RoutingCreateInput(
            "BADUNIT", "Bad unit", "Crown", null,
            [new RoutingOperationInput("a", "Op A", null, lab.CellId, null, null, null, 30, 0, 0,
                false, true, null, false, [], [new RoutingMaterialRequirementInput(lab.ItemId!.Value, 1m, "g", "Any")])]));
        Assert.True(badUnit.IsFailure);
        Assert.Contains("pc", badUnit.Error!.Message, StringComparison.OrdinalIgnoreCase);

        var draft = await routing.CreateAsync(lab.Owner, new RoutingCreateInput(
            "CROWN-V", "Crown versioned", "Crown", "Versioned routing",
            [
                new RoutingOperationInput("scan", "Scan", null, lab.CellId, null, null, lab.SkillId,
                    45, 5, 0, false, true, "Normal", false, [], null),
                new RoutingOperationInput("mill", "Mill", null, lab.CellId, null, lab.EquipmentId,
                    lab.SkillId, 45, 5, 5, false, true, "High", false, ["scan"],
                    [new RoutingMaterialRequirementInput(lab.ItemId!.Value, 1m, "pc", "Any")])
            ]));
        Assert.True(draft.IsSuccess, draft.Error?.ToString());
        var routingId = draft.Value.RoutingId;
        var v1Id = draft.Value.Draft!.VersionId;
        var duplicateCode = await routing.CreateAsync(lab.Owner, new RoutingCreateInput(
            "CROWN-V", "Duplicate", "Crown", null,
            [new RoutingOperationInput("a", "Op", null, null, null, null, null, 10, 0, 0, false, false, null, false, [], null)]));
        Assert.True(duplicateCode.IsFailure);
        Assert.Equal("conflict", duplicateCode.Error!.Code);

        var published1 = await routing.PublishAsync(lab.Owner, routingId, "v1");
        Assert.True(published1.IsSuccess, published1.Error?.ToString());
        Assert.Equal(v1Id, published1.Value.Published!.VersionId);
        var applied1 = await routing.ApplyRoutingAsync(lab.Owner, caseId, new ApplyRoutingRequest(null, null, null));
        Assert.True(applied1.IsSuccess, applied1.Error?.ToString());
        var snapshotId = applied1.Value.SnapshotId;

        // Update draft -> v2, publish archives v1 but its snapshot JSON is immutable.
        var updated = await routing.UpdateDraftAsync(lab.Owner, routingId, new RoutingDraftUpdateInput(
            "Crown versioned v2", "Crown", "Changed estimate",
            [
                new RoutingOperationInput("scan", "Scan", null, lab.CellId, null, null, lab.SkillId,
                    30, 5, 0, false, true, "Normal", false, [], null),
                new RoutingOperationInput("mill", "Mill", null, lab.CellId, null, lab.EquipmentId,
                    lab.SkillId, 30, 5, 5, false, true, "High", false, ["scan"], null)
            ]));
        Assert.True(updated.IsSuccess, updated.Error?.ToString());
        var v2Id = updated.Value.Draft!.VersionId;
        Assert.NotEqual(v1Id, v2Id);
        Assert.Equal(2, updated.Value.Draft!.VersionNumber);
        var published2 = await routing.PublishAsync(lab.Owner, routingId, "v2");
        Assert.True(published2.IsSuccess, published2.Error?.ToString());
        Assert.Equal(v2Id, published2.Value.Published!.VersionId);
        Assert.Equal(30, published2.Value.Published!.Operations[0].EstimatedMinutes);
        var v1 = await routing.GetVersionAsync(lab.Owner, routingId, v1Id);
        Assert.True(v1.IsSuccess);
        Assert.Equal("Archived", v1.Value.Status);
        Assert.Equal(45, v1.Value.Operations[0].EstimatedMinutes);
        Assert.Equal("Normal", v1.Value.Operations[0].Priority);

        // Existing case snapshot stays on v1; re-applying v2 to it is rejected.
        var reapplyDifferent = await routing.ApplyRoutingAsync(lab.Owner, caseId,
            new ApplyRoutingRequest(routingId, v2Id, true));
        Assert.True(reapplyDifferent.IsFailure);
        Assert.Equal("conflict", reapplyDifferent.Error!.Code);
        using (var dbScope = lab.Root.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var snapshot = await db.CaseRoutingSnapshots.IgnoreQueryFilters().SingleAsync(s => s.CaseId == caseId);
            Assert.Equal(snapshotId, snapshot.SnapshotId);
            Assert.Equal(v1Id, snapshot.RoutingVersionId);
            Assert.Equal(1, snapshot.VersionNumber);
            var details = await db.TaskPlanningDetails.IgnoreQueryFilters()
                .Where(d => d.CaseId == caseId).ToListAsync();
            Assert.Equal(2, details.Count);
            Assert.All(details, d => Assert.Equal(45, d.PlannedMinutes));
        }
        var applied2 = await routing.ApplyRoutingAsync(lab.Owner, case2, new ApplyRoutingRequest(null, null, null));
        Assert.True(applied2.IsSuccess, applied2.Error?.ToString());
        using (var dbScope = lab.Root.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var details = await db.TaskPlanningDetails.IgnoreQueryFilters()
                .Where(d => d.CaseId == case2).ToListAsync();
            Assert.Equal(2, details.Count);
            Assert.All(details, d => Assert.Equal(30, d.PlannedMinutes));
        }
        var archived = await routing.ArchiveAsync(lab.Owner, routingId);
        Assert.True(archived.IsSuccess && archived.Value.Status == "Archived");
        var afterArchive = await routing.ApplyRoutingAsync(lab.Owner, case3, new ApplyRoutingRequest(routingId, v2Id, true));
        Assert.True(afterArchive.IsFailure);
        var publishArchived = await routing.PublishAsync(lab.Owner, routingId, null);
        Assert.True(publishArchived.IsFailure);

        // Calendars, capacity profiles and manual unavailability validation.
        var setup = scope.ServiceProvider.GetRequiredService<ProductionPlanningSetupService>();
        var duplicateCalendar = await setup.UpsertCalendarAsync(lab.Owner, null, new CalendarUpsertInput(
            null, CalendarScopeKinds.Organization, null, "Duplicate default", "UTC", true,
            [new CalendarShiftInput(1, 480, 1020, null, null)], []));
        Assert.True(duplicateCalendar.IsFailure);
        Assert.Equal("conflict", duplicateCalendar.Error!.Code);
        var badCalendar = await setup.UpsertCalendarAsync(lab.Owner, null, new CalendarUpsertInput(
            null, CalendarScopeKinds.Organization, null, "Bad shift", "UTC", true,
            [new CalendarShiftInput(1, 600, 500, null, null)], []));
        Assert.True(badCalendar.IsFailure);
        Assert.Equal("validation", badCalendar.Error!.Code);

        var profile = await setup.SetWorkcellProfileAsync(lab.Owner, lab.CellId,
            new WorkcellProfileInput(2, "parallel-slots", "Two chairs"));
        Assert.True(profile.IsSuccess, profile.Error?.ToString());
        Assert.Equal(2, profile.Value.Capacity);
        var badProfile = await setup.SetWorkcellProfileAsync(lab.Owner, lab.CellId,
            new WorkcellProfileInput(0, "parallel-slots", null));
        Assert.True(badProfile.IsFailure);

        var block = await setup.AddUnavailabilityAsync(lab.Owner, new ResourceUnavailabilityInput(
            UnavailabilityResourceKinds.Workcell, lab.CellId, DateTimeOffset.UtcNow.AddHours(1),
            DateTimeOffset.UtcNow.AddHours(2), "Deep cleaning"));
        Assert.True(block.IsSuccess, block.Error?.ToString());
        var badBlock = await setup.AddUnavailabilityAsync(lab.Owner, new ResourceUnavailabilityInput(
            UnavailabilityResourceKinds.Workcell, lab.CellId, DateTimeOffset.UtcNow.AddHours(2),
            DateTimeOffset.UtcNow.AddHours(1), "Backwards"));
        Assert.True(badBlock.IsFailure);
        var listed = await setup.ListUnavailabilityAsync(lab.Owner, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));
        Assert.True(listed.IsSuccess);
        Assert.Single(listed.Value);
        var removed = await setup.RemoveUnavailabilityAsync(lab.Owner, block.Value.BlockId);
        Assert.True(removed.IsSuccess);
        var listedAfter = await setup.ListUnavailabilityAsync(lab.Owner, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));
        Assert.True(listedAfter.IsSuccess);
        Assert.Empty(listedAfter.Value);
    }

    private static Guid G(int kind, int n) => Guid.Parse($"{kind:D8}-0000-0000-0000-{n:D12}");
}
