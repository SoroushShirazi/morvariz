// Module 07: inspection execution lifecycle (generate/create -> assign ->
// start/draft -> submit with server decision -> independent review / conditional
// acceptance -> reinspection), evidence storage via existing private IFileStore,
// Module 06 inspector qualification checks and same-transaction NCR/hold creation.

using System.Security.Cryptography;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed class QualityPlanInspectionService(
    IAdvancedQualityStore store,
    IQualityHoldStore legacyHolds,
    QualityPlanService plans,
    IQualityInspectorQualificationProvider inspectors,
    IFileStore files,
    ICaseStore cases,
    IProductionTaskStore tasks,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    QualityPlanNonconformanceService ncrs,
    QualityPlanHoldService holds,
    IUnitOfWork uow,
    IAuditWriter audit,
    IClock clock)
{
    private const long MaxEvidenceBytes = 10_000_000;
    private static readonly HashSet<string> AllowedEvidenceTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg"
    };

    // ---- Queries ----
    public async Task<Result<PlanInspectionPageView>> ListAsync(
        MembershipContext ctx, Guid? caseId = null, Guid? assignedTo = null, Guid? planVersionId = null,
        string? status = null, string? stageCode = null, DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<PlanInspectionPageView>.Fail(Errors.Forbidden());
        pageSize = pageSize is < 1 or > 200 ? 25 : pageSize;
        page = page < 1 ? 1 : page;
        var (rows, total) = await store.SearchInspectionsAsync(ctx.OrgId, caseId, assignedTo, planVersionId,
            status, stageCode, fromUtc, toUtc, page, pageSize, ct);
        var map = await LoadMapAsync(ctx.OrgId, rows, ct);
        return Result<PlanInspectionPageView>.Ok(new PlanInspectionPageView(
            rows.Select(r => ToListItem(r, map)).ToList(), total, page, pageSize));
    }

    public async Task<Result<PlanInspectionDetailView>> GetAsync(
        MembershipContext ctx, Guid inspectionId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, row.CaseId, ct);
        if (branchDenial is not null) return Result<PlanInspectionDetailView>.Fail(branchDenial);
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<InspectionHistoryView>> GetHistoryAsync(
        MembershipContext ctx, Guid inspectionId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<InspectionHistoryView>.Fail(Errors.Forbidden());
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<InspectionHistoryView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var assignmentRows = await store.ListAssignmentsAsync(ctx.OrgId, inspectionId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, assignmentRows.SelectMany(a => new[] { a.MembershipId, a.ActorMembershipId }).ToList(), ct);
        var ncrViews = await ncrs.ToViewsAsync(ctx.OrgId, await store.ListNcrsForInspectionAsync(ctx.OrgId, inspectionId, ct), ct);
        var caseHolds = await store.ListBlockingHoldsForCaseAsync(ctx.OrgId, row.CaseId, ct);
        var hc = await store.GetCaseNumbersAsync(ctx.OrgId, [row.CaseId], ct);
        var hn = await store.GetMemberNamesAsync(ctx.OrgId, caseHolds.SelectMany(h => new[] { h.AssignedToMembershipId ?? Guid.Empty, h.CreatedByMembershipId }).ToList(), ct);
        var holdViews = caseHolds.Where(h => h.InspectionId == inspectionId).Select(h => QualityPlanHoldService.ToView(h, hc, hn)).ToList();
        return Result<InspectionHistoryView>.Ok(new InspectionHistoryView(
            assignmentRows.Select(a => new QualityInspectionAssignmentView(a.AssignmentId, a.InspectionId,
                a.MembershipId, names.GetValueOrDefault(a.MembershipId), a.Role, a.Action, a.Reason,
                a.ActorMembershipId, a.OccurredAtUtc)).ToList(), ncrViews, holdViews));
    }

    // ---- Generate from applicability ----
    public async Task<Result<PlanInspectionBatchView>> GenerateFromApplicabilityAsync(
        MembershipContext ctx, GeneratePlanInspectionsRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<PlanInspectionBatchView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionBatchView>.Fail(writable.Error);
        var kase = await cases.GetAsync(input.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<PlanInspectionBatchView>.Fail(Errors.NotFound("case", input.CaseId.ToString()));
        if (ctx.BranchId.HasValue && kase.BranchId.HasValue && ctx.BranchId != kase.BranchId)
            return Result<PlanInspectionBatchView>.Fail(Errors.Forbidden());
        if (kase.Status is not (CaseStatus.Accepted or CaseStatus.Completed))
            return Result<PlanInspectionBatchView>.Fail(Errors.Conflict(
                $"Quality plan inspections require an accepted or completed case (current: {kase.Status})."));
        var applicability = await plans.EvaluateApplicabilityAsync(ctx, input.CaseId, ct);
        if (applicability.IsFailure) return Result<PlanInspectionBatchView>.Fail(applicability.Error);
        var eval = applicability.Value;
        if (eval.Decision is ApplicabilityDecisions.Conflict or ApplicabilityDecisions.MissingPlan)
            return Result<PlanInspectionBatchView>.Fail(Errors.Conflict(eval.Summary + " " +
                string.Join(" ", eval.Conflicts.Select(c => c.Message))));
        var now = clock.UtcNow;
        int created = 0, existing = 0;
        var touched = new List<QualityPlanInspection>();
        if (eval.Decision == ApplicabilityDecisions.Applicable)
        {
            foreach (var plan in eval.Plans)
            {
                var version = await store.GetPlanVersionAsync(ctx.OrgId, plan.PlanVersionId, ct);
                if (version is null || version.Status != QualityPlanStatus.Published)
                    return Result<PlanInspectionBatchView>.Fail(Errors.Conflict("An applicable plan version is no longer published."));
                foreach (var stage in plan.Stages.Where(QualityPlanGateRules.RequiresReleaseGate))
                {
                    var opKey = $"plan:{input.CaseId:N}:{plan.PlanVersionId:N}:{stage.StageCode}";
                    var already = await store.FindInspectionByOpKeyAsync(ctx.OrgId, opKey, ct);
                    if (already is not null)
                    {
                        touched.Add(already);
                        existing++;
                        continue;
                    }
                    var templateVersion = await store.GetTemplateVersionAsync(ctx.OrgId, stage.TemplateVersionId, ct);
                    if (templateVersion is null || templateVersion.Status != QualityInspectionTemplateStatus.Published)
                        return Result<PlanInspectionBatchView>.Fail(Errors.Conflict($"Template version for stage '{stage.StageCode}' is no longer published."));
                    var schema = QualityTemplateSchemaValidator.Parse(templateVersion.SchemaJson);
                    if (schema.IsFailure) return Result<PlanInspectionBatchView>.Fail(schema.Error);
                    var row = NewInspectionRow(ctx.OrgId, kase.CaseId, kase.BranchId, plan.PlanId, version,
                        stage, templateVersion, schema.Value, input.TaskId, input.OperationKey, input.WorkcellId,
                        input.DueDateUtc, null, opKey, ctx.MembershipId, now);
                    await store.AddInspectionAsync(row, ct);
                    touched.Add(row);
                    created++;
                }
            }
        }
        if (created > 0)
        {
            try { await uow.SaveChangesAsync(ct); }
            catch (UniqueIndexConflictException)
            {
                // Concurrent generation: re-read existing rows idempotently.
                touched.Clear();
                created = 0; existing = 0;
                foreach (var plan in eval.Plans)
                    foreach (var stage in plan.Stages.Where(QualityPlanGateRules.RequiresReleaseGate))
                    {
                        var opKey = $"plan:{input.CaseId:N}:{plan.PlanVersionId:N}:{stage.StageCode}";
                        var already = await store.FindInspectionByOpKeyAsync(ctx.OrgId, opKey, ct);
                        if (already is not null) { touched.Add(already); existing++; }
                    }
            }
            if (created > 0)
                await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspections.generated",
                    "case", input.CaseId, $"created={created}", ct);
        }
        var map = await LoadMapAsync(ctx.OrgId, touched, ct);
        return Result<PlanInspectionBatchView>.Ok(new PlanInspectionBatchView(input.CaseId, eval,
            touched.Select(r => ToListItem(r, map)).ToList(), created, existing));
    }

    public async Task<Result<PlanInspectionDetailView>> CreateManualAsync(
        MembershipContext ctx, CreatePlanInspectionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var kase = await cases.GetAsync(input.CaseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("case", input.CaseId.ToString()));
        if (ctx.BranchId.HasValue && kase.BranchId.HasValue && ctx.BranchId != kase.BranchId)
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        if (kase.Status is not (CaseStatus.Accepted or CaseStatus.Completed))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict(
                $"Quality plan inspections require an accepted or completed case (current: {kase.Status})."));
        var opKey = QualityPlanSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 200 }) return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Idempotency key is limited to 200 characters."));
        if (opKey is not null && await store.FindInspectionByOpKeyAsync(ctx.OrgId, opKey, ct) is { } duplicate)
            return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, duplicate, ct));
        var version = await store.GetPlanVersionAsync(ctx.OrgId, input.PlanVersionId, ct);
        if (version is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-version", input.PlanVersionId.ToString()));
        if (version.Status != QualityPlanStatus.Published)
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspections can only be created from a published plan version."));
        var planRow = await store.GetPlanAsync(ctx.OrgId, version.PlanId, ct);
        if (planRow is null || planRow.Status != QualityPlanStatus.Published)
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("The quality plan is not published."));
        var definition = QualityPlanSupport.ParseDefinition(version.DefinitionJson);
        var stage = definition.Stages.FirstOrDefault(s => string.Equals(s.StageCode, input.StageCode, StringComparison.OrdinalIgnoreCase));
        if (stage is null) return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Stage code is not bound in this plan version."));
        var templateVersion = await store.GetTemplateVersionAsync(ctx.OrgId, stage.TemplateVersionId, ct);
        if (templateVersion is null || templateVersion.Status != QualityInspectionTemplateStatus.Published)
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("The stage template version is not published."));
        var schema = QualityTemplateSchemaValidator.Parse(templateVersion.SchemaJson);
        if (schema.IsFailure) return Result<PlanInspectionDetailView>.Fail(schema.Error);
        Guid? assigned = input.AssignedInspectorMembershipId;
        if (assigned.HasValue)
        {
            var eligible = await CheckInspectorAsync(ctx, assigned.Value, stage, now: clock.UtcNow, ct);
            if (eligible.IsFailure) return Result<PlanInspectionDetailView>.Fail(eligible.Error);
        }
        if (input.TaskId is { } taskId)
        {
            var task = await tasks.GetAsync(taskId, ct);
            if (task is null || task.OrgId != ctx.OrgId || task.CaseId != input.CaseId)
                return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Task does not belong to this case."));
        }
        Guid? originalId = null;
        if (input.OriginalInspectionId is { } original)
        {
            var orig = await store.GetInspectionAsync(ctx.OrgId, original, ct);
            if (orig is null || orig.CaseId != input.CaseId)
                return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Original inspection does not belong to this case."));
            originalId = original;
        }
        var now = clock.UtcNow;
        var row = NewInspectionRow(ctx.OrgId, kase.CaseId, kase.BranchId, planRow.PlanId, version, stage,
            templateVersion, schema.Value, input.TaskId, input.OperationKey, input.WorkcellId,
            input.DueDateUtc, originalId, opKey, ctx.MembershipId, now);
        row.Priority = NormalizePriority(input.Priority);
        if (assigned.HasValue)
        {
            row.AssignedInspectorMembershipId = assigned;
            row.Status = QualityInspectionStatus.Assigned;
        }
        await store.AddInspectionAsync(row, ct);
        if (assigned.HasValue)
            await AddAssignmentAsync(ctx.OrgId, row.InspectionId, assigned.Value, QualityInspectorRoles.Inspector,
                QualityAssignmentActions.Assigned, null, ctx.MembershipId, now, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException) when (opKey is not null)
        {
            var existing = await store.FindInspectionByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (existing is not null) return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, existing, ct));
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection creation conflicted concurrently; retry."));
        }
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.created",
            "quality-plan-inspection", row.InspectionId, $"case={row.CaseId};stage={row.StageCode};plan={planRow.Code};v={version.VersionNumber}", ct);
        if (assigned.HasValue)
            await NotifyMembershipAsync(row, assigned.Value, NotificationEvents.QualityInspectionAssigned, "assigned", ct);
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    private static QualityPlanInspection NewInspectionRow(
        Guid orgId, Guid caseId, Guid? branchId, Guid planId, QualityPlanVersion version,
        QualityPlanStageBindingView stage, QualityInspectionTemplateVersion templateVersion,
        QualityTemplateSchema schema, Guid? taskId, string? operationKey, Guid? workcellId,
        DateTimeOffset? dueDateUtc, Guid? originalInspectionId, string? opKey, Guid actor, DateTimeOffset now)
    {
        var snapshot = new QualityPlanInspectionSnapshot(stage, schema);
        return new QualityPlanInspection
        {
            InspectionId = Guid.NewGuid(), OrgId = orgId, BranchId = branchId, CaseId = caseId,
            TaskId = taskId, OperationKey = QualityPlanSupport.BlankToNull(operationKey), WorkcellId = workcellId,
            PlanId = planId, PlanVersionId = version.PlanVersionId, PlanVersionNumber = version.VersionNumber,
            TemplateId = stage.TemplateId, TemplateVersionId = templateVersion.TemplateVersionId,
            TemplateVersionNumber = templateVersion.VersionNumber, StageCode = stage.StageCode,
            StageName = stage.StageName, StageSequence = 0, Status = QualityInspectionStatus.Draft,
            DecisionOutcome = string.Empty, SnapshotJson = JsonSerializer.Serialize(snapshot, QualityPlanSupport.Json),
            Priority = "Normal", DueDateUtc = dueDateUtc, OriginalInspectionId = originalInspectionId,
            OpKey = opKey, CreatedByMembershipId = actor, CreatedAtUtc = now, UpdatedAtUtc = now
        };
    }

    // ---- Assignment ----
    public async Task<Result<PlanInspectionDetailView>> AssignAsync(
        MembershipContext ctx, Guid inspectionId, AssignPlanInspectionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.review")) return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, row.CaseId, ct);
        if (branchDenial is not null) return Result<PlanInspectionDetailView>.Fail(branchDenial);
        if (row.Status is not (QualityInspectionStatus.Draft or QualityInspectionStatus.Assigned or QualityInspectionStatus.InProgress))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict($"Only a draft/assigned/in-progress inspection can be assigned (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection changed concurrently; refresh and retry."));
        var snapshot = ParseSnapshot(row);
        if (input.MembershipId != (row.AssignedInspectorMembershipId ?? Guid.Empty))
        {
            var eligible = await CheckInspectorAsync(ctx, input.MembershipId, snapshot.Binding, clock.UtcNow, ct);
            if (eligible.IsFailure) return Result<PlanInspectionDetailView>.Fail(eligible.Error);
        }
        var previous = row.AssignedInspectorMembershipId;
        if (previous == input.MembershipId && input.DueDateUtc is null)
            return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
        var now = clock.UtcNow;
        row.AssignedInspectorMembershipId = input.MembershipId;
        if (input.DueDateUtc.HasValue) row.DueDateUtc = input.DueDateUtc;
        if (row.Status == QualityInspectionStatus.Draft) row.Status = QualityInspectionStatus.Assigned;
        row.UpdatedAtUtc = now;
        await store.UpdateInspectionAsync(row, ct);
        await AddAssignmentAsync(ctx.OrgId, row.InspectionId, input.MembershipId, QualityInspectorRoles.Inspector,
            previous.HasValue ? QualityAssignmentActions.Reassigned : QualityAssignmentActions.Assigned,
            QualityPlanSupport.BlankToNull(input.Reason), ctx.MembershipId, now, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.assigned",
            "quality-plan-inspection", row.InspectionId, $"member={input.MembershipId};previous={previous}", ct);
        await NotifyMembershipAsync(row, input.MembershipId, NotificationEvents.QualityInspectionAssigned,
            "assigned" + (previous.HasValue ? "-re" : ""), ct);
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    // ---- Start / draft / evidence ----
    public async Task<Result<PlanInspectionDetailView>> StartAsync(
        MembershipContext ctx, Guid inspectionId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, row.CaseId, ct);
        if (branchDenial is not null) return Result<PlanInspectionDetailView>.Fail(branchDenial);
        if (row.Status == QualityInspectionStatus.InProgress && row.InspectorMembershipId == ctx.MembershipId)
            return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
        if (row.Status is not (QualityInspectionStatus.Draft or QualityInspectionStatus.Assigned))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict($"Inspection cannot be started in status {row.Status}."));
        var snapshot = ParseSnapshot(row);
        if (row.AssignedInspectorMembershipId is { } assigned && assigned != ctx.MembershipId)
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden("This inspection is assigned to another inspector."));
        var eligible = await CheckInspectorAsync(ctx, ctx.MembershipId, snapshot.Binding, clock.UtcNow, ct);
        if (eligible.IsFailure) return Result<PlanInspectionDetailView>.Fail(eligible.Error);
        var now = clock.UtcNow;
        row.AssignedInspectorMembershipId ??= ctx.MembershipId;
        row.InspectorMembershipId = ctx.MembershipId;
        row.Status = QualityInspectionStatus.InProgress;
        row.StartedAtUtc ??= now;
        row.UpdatedAtUtc = now;
        await store.UpdateInspectionAsync(row, ct);
        if (row.AssignedInspectorMembershipId == ctx.MembershipId && row.StartedAtUtc == now)
            await AddAssignmentAsync(ctx.OrgId, row.InspectionId, ctx.MembershipId, QualityInspectorRoles.Inspector,
                QualityAssignmentActions.Assigned, "Started inspection", ctx.MembershipId, now, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.started",
            "quality-plan-inspection", row.InspectionId, null, ct);
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<PlanInspectionDetailView>> SaveDraftAsync(
        MembershipContext ctx, Guid inspectionId, SaveInspectionValuesRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, row.CaseId, ct);
        if (branchDenial is not null) return Result<PlanInspectionDetailView>.Fail(branchDenial);
        if (row.Status is not (QualityInspectionStatus.Draft or QualityInspectionStatus.Assigned or QualityInspectionStatus.InProgress))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict($"Inspection is {row.Status}; submitted/final inspections are immutable."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection changed concurrently; refresh and retry."));
        if (row.AssignedInspectorMembershipId is { } assigned && assigned != ctx.MembershipId)
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden("This inspection is assigned to another inspector."));
        var snapshot = ParseSnapshot(row);
        var values = input.Values ?? [];
        var unknown = values.Keys.Where(k => snapshot.Schema.Sections.All(s => s.Fields.All(f => !string.Equals(f.Code, k, StringComparison.OrdinalIgnoreCase)))).ToList();
        if (unknown.Count > 0)
            return Result<PlanInspectionDetailView>.Fail(Errors.Validation($"Unknown inspection field(s): {string.Join(", ", unknown.Take(5))}."));
        if (input.Note is { Length: > 2000 }) return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Note is limited to 2000 characters."));
        var json = JsonSerializer.Serialize(values, QualityPlanSupport.Json);
        if (json.Length > 200_000) return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Inspection values payload is too large."));
        var eligible = await CheckInspectorAsync(ctx, ctx.MembershipId, snapshot.Binding, clock.UtcNow, ct);
        if (eligible.IsFailure) return Result<PlanInspectionDetailView>.Fail(eligible.Error);
        var now = clock.UtcNow;
        row.AssignedInspectorMembershipId ??= ctx.MembershipId;
        row.InspectorMembershipId ??= ctx.MembershipId;
        row.Status = QualityInspectionStatus.InProgress;
        row.StartedAtUtc ??= now;
        row.ResultValuesJson = json;
        if (input.Note is not null) row.EvidenceNote = QualityPlanSupport.BlankToNull(input.Note);
        row.UpdatedAtUtc = now;
        await store.UpdateInspectionAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.draft-saved",
            "quality-plan-inspection", row.InspectionId, null, ct);
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<QualityInspectionEvidenceView>> UploadEvidenceAsync(
        MembershipContext ctx, Guid inspectionId, string? fieldCode, string? description,
        string fileName, string contentType, Stream content, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<QualityInspectionEvidenceView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityInspectionEvidenceView>.Fail(writable.Error);
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<QualityInspectionEvidenceView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, row.CaseId, ct);
        if (branchDenial is not null) return Result<QualityInspectionEvidenceView>.Fail(branchDenial);
        if (row.Status is not (QualityInspectionStatus.Draft or QualityInspectionStatus.Assigned or QualityInspectionStatus.InProgress))
            return Result<QualityInspectionEvidenceView>.Fail(Errors.Conflict(
                "Evidence on a submitted or finalized inspection is immutable; request evidence or create a reinspection."));
        if (row.AssignedInspectorMembershipId is { } assigned && assigned != ctx.MembershipId)
            return Result<QualityInspectionEvidenceView>.Fail(Errors.Forbidden("This inspection is assigned to another inspector."));
        var snapshot = ParseSnapshot(row);
        var code = QualityPlanSupport.BlankToNull(fieldCode);
        if (code is not null && snapshot.Schema.Sections.All(s => s.Fields.All(f => !string.Equals(f.Code, code, StringComparison.OrdinalIgnoreCase))))
            return Result<QualityInspectionEvidenceView>.Fail(Errors.Validation($"Unknown evidence field '{code}'."));
        var ctValue = (contentType ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        if (!AllowedEvidenceTypes.Contains(ctValue))
            return Result<QualityInspectionEvidenceView>.Fail(Errors.Validation("Only PDF, PNG and JPEG evidence files are accepted."));
        var safeName = FileNameSanitizer.Sanitize(fileName);
        if (safeName == "file" || string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(safeName)))
            return Result<QualityInspectionEvidenceView>.Fail(Errors.Validation("A valid evidence file name is required."));
        if (QualityPlanSupport.BlankToNull(description) is { Length: > 1000 })
            return Result<QualityInspectionEvidenceView>.Fail(Errors.Validation("Evidence description is limited to 1000 characters."));
        byte[] bytes;
        using (var ms = new MemoryStream())
        {
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
            {
                total += read;
                if (total > MaxEvidenceBytes)
                    return Result<QualityInspectionEvidenceView>.Fail(Errors.Validation("Evidence exceeds the 10 MB size limit."));
                await ms.WriteAsync(buffer.AsMemory(0, read), ct);
            }
            if (total == 0) return Result<QualityInspectionEvidenceView>.Fail(Errors.Validation("Evidence file is empty."));
            bytes = ms.ToArray();
        }
        var magicOk = ctValue switch
        {
            "application/pdf" => bytes.Length >= 5 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46 && bytes[4] == 0x2D,
            "image/png" => bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
                && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A,
            "image/jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            _ => false
        };
        if (!magicOk) return Result<QualityInspectionEvidenceView>.Fail(Errors.Validation("File content does not match the declared evidence type."));
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var stored = await files.StoreAsync(new MemoryStream(bytes), ctValue, safeName, ctx.OrgId, ct);
        if (stored.IsFailure) return Result<QualityInspectionEvidenceView>.Fail(stored.Error);
        var now = clock.UtcNow;
        var evidence = new QualityPlanInspectionEvidence
        {
            EvidenceId = Guid.NewGuid(), OrgId = ctx.OrgId, InspectionId = inspectionId, FieldCode = code,
            Description = QualityPlanSupport.BlankToNull(description), FileName = safeName,
            ContentType = ctValue, SizeBytes = bytes.Length, Sha256 = sha, StorageKey = stored.Value.Key,
            UploadedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        await store.AddEvidenceAsync(evidence, ct);
        row.AssignedInspectorMembershipId ??= ctx.MembershipId;
        row.InspectorMembershipId ??= ctx.MembershipId;
        if (row.Status is QualityInspectionStatus.Draft or QualityInspectionStatus.Assigned)
            row.Status = QualityInspectionStatus.InProgress;
        row.StartedAtUtc ??= now;
        row.UpdatedAtUtc = now;
        await store.UpdateInspectionAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.evidence-uploaded",
            "quality-plan-inspection", inspectionId, $"evidence={evidence.EvidenceId};field={code};size={evidence.SizeBytes};sha256={sha}", ct);
        return Result<QualityInspectionEvidenceView>.Ok(new QualityInspectionEvidenceView(
            evidence.EvidenceId, evidence.InspectionId, evidence.FieldCode, evidence.Description,
            evidence.FileName, evidence.ContentType, evidence.SizeBytes, evidence.Sha256,
            evidence.UploadedByMembershipId, evidence.CreatedAtUtc));
    }

    public async Task<Result<QualityEvidenceFile>> DownloadEvidenceAsync(
        MembershipContext ctx, Guid evidenceId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityEvidenceFile>.Fail(Errors.Forbidden());
        var evidence = await store.GetEvidenceAsync(ctx.OrgId, evidenceId, ct);
        if (evidence is null) return Result<QualityEvidenceFile>.Fail(Errors.NotFound("quality-evidence", evidenceId.ToString()));
        var inspection = await store.GetInspectionAsync(ctx.OrgId, evidence.InspectionId, ct);
        if (inspection is null) return Result<QualityEvidenceFile>.Fail(Errors.NotFound("quality-plan-inspection", evidence.InspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, inspection.CaseId, ct);
        if (branchDenial is not null) return Result<QualityEvidenceFile>.Fail(branchDenial);
        var opened = await files.OpenReadAsync(evidence.StorageKey, ctx.OrgId, ct);
        if (opened.IsFailure) return Result<QualityEvidenceFile>.Fail(Errors.NotFound("quality-evidence", evidenceId.ToString()));
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.evidence-downloaded",
            "quality-plan-inspection", evidence.InspectionId, $"evidence={evidenceId};sha256={evidence.Sha256}", ct);
        return Result<QualityEvidenceFile>.Ok(new QualityEvidenceFile(evidence.EvidenceId, evidence.FileName,
            evidence.ContentType, evidence.SizeBytes, opened.Value.Content));
    }

    // ---- Submit + server decision ----
    public async Task<Result<PlanInspectionDetailView>> SubmitAsync(
        MembershipContext ctx, Guid inspectionId, SubmitPlanInspectionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, row.CaseId, ct);
        if (branchDenial is not null) return Result<PlanInspectionDetailView>.Fail(branchDenial);
        if (row.Status is not (QualityInspectionStatus.Draft or QualityInspectionStatus.Assigned or QualityInspectionStatus.InProgress))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict(
                $"Inspection is {row.Status}; duplicate submission is rejected (no duplicate NCR/hold/notification)."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection changed concurrently; refresh and retry."));
        if (row.AssignedInspectorMembershipId is { } assignedTo && assignedTo != ctx.MembershipId)
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden("Only the assigned inspector may submit this inspection."));
        if (row.InspectorMembershipId is { } inspector && inspector != ctx.MembershipId)
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden("Only the performing inspector may submit this inspection."));
        var snapshot = ParseSnapshot(row);
        var eligible = await CheckInspectorAsync(ctx, ctx.MembershipId, snapshot.Binding, clock.UtcNow, ct);
        if (eligible.IsFailure)
        {
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.inspection.submit-denied",
                "quality-plan-inspection", row.InspectionId.ToString(), "denied", detail: eligible.Error.Message, ct: ct);
            return Result<PlanInspectionDetailView>.Fail(eligible.Error);
        }
        Dictionary<string, JsonElement> values;
        if (input.Values is not null) values = input.Values;
        else if (!string.IsNullOrWhiteSpace(row.ResultValuesJson))
        {
            try { values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(row.ResultValuesJson, QualityPlanSupport.Json) ?? []; }
            catch (JsonException) { return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Stored draft values are not valid JSON.")); }
        }
        else values = [];
        var unknown = values.Keys.Where(k => snapshot.Schema.Sections.All(s => s.Fields.All(f => !string.Equals(f.Code, k, StringComparison.OrdinalIgnoreCase)))).ToList();
        if (unknown.Count > 0)
            return Result<PlanInspectionDetailView>.Fail(Errors.Validation($"Unknown inspection field(s): {string.Join(", ", unknown.Take(5))}."));
        if (input.Note is { Length: > 2000 }) return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Note is limited to 2000 characters."));

        var evidenceRows = await store.ListEvidenceAsync(ctx.OrgId, inspectionId, ct);
        var evidenceCounts = evidenceRows.Where(e => !string.IsNullOrWhiteSpace(e.FieldCode))
            .GroupBy(e => e.FieldCode!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        var reviewRequired = snapshot.Binding.RequiresReview;
        var decision = QualityDecisionEngine.Evaluate(snapshot.Schema, values, evidenceCounts, reviewRequired,
            snapshot.Binding.AllowConditionalAcceptance, settings?.AllowConditionalAcceptance ?? false, true);
        if (decision.Outcome == QualityInspectionDecisions.Incomplete)
        {
            var blockers = new List<string>();
            if (decision.MissingFields.Count > 0) blockers.Add("missing: " + string.Join(", ", decision.MissingFields));
            if (decision.InvalidFields.Count > 0) blockers.Add("invalid: " + string.Join(", ", decision.InvalidFields));
            if (decision.MissingEvidenceFields.Count > 0) blockers.Add("evidence: " + string.Join(", ", decision.MissingEvidenceFields));
            return Result<PlanInspectionDetailView>.Fail(Errors.Validation(
                $"{decision.Summary} {string.Join("; ", blockers)}"));
        }

        var now = clock.UtcNow;
        var reviewRequiredNow = decision.Outcome == QualityInspectionDecisions.RequiresReview;
        var failed = decision.Outcome == QualityInspectionDecisions.Fail;
        row.AssignedInspectorMembershipId ??= ctx.MembershipId;
        row.InspectorMembershipId = ctx.MembershipId;
        row.StartedAtUtc ??= now;
        row.SubmittedAtUtc = now;
        row.UpdatedAtUtc = now;
        row.ResultValuesJson = JsonSerializer.Serialize(values, QualityPlanSupport.Json);
        if (input.Note is not null) row.EvidenceNote = QualityPlanSupport.BlankToNull(input.Note);
        row.DecisionOutcome = decision.Outcome;
        row.DecisionSummary = decision.Summary;
        row.DecisionJson = JsonSerializer.Serialize(ToExplanation(decision, values), QualityPlanSupport.Json);
        row.Status = failed ? QualityInspectionStatus.Failed
            : reviewRequiredNow ? QualityInspectionStatus.UnderReview
            : QualityInspectionStatus.Passed;
        if (!reviewRequiredNow)
        {
            row.DecidedAtUtc = now;
            row.CompletedAtUtc = now;
            row.ReviewerMembershipId = null;
            row.ReviewNote = null;
        }

        await store.RemoveResultsAsync(ctx.OrgId, inspectionId, ct);
        foreach (var f in decision.Fields)
        {
            await store.AddResultAsync(new QualityPlanInspectionResult
            {
                ResultId = Guid.NewGuid(), OrgId = ctx.OrgId, InspectionId = inspectionId,
                FieldCode = f.FieldCode, FieldLabel = f.FieldLabel, FieldType = f.FieldType,
                RawValue = f.RawValue, NumericValue = f.NumericValue, EnteredUnit = f.EnteredUnit,
                NormalizedUnit = f.NormalizedUnit, NormalizedValue = f.NormalizedValue,
                MinSnapshot = f.Min, MaxSnapshot = f.Max, MinInclusive = f.MinInclusive,
                MaxInclusive = f.MaxInclusive, Status = f.Status, Message = f.Message,
                Criticality = f.Criticality,
                EvaluationJson = JsonSerializer.Serialize(new
                {
                    f.FieldCode, f.FieldLabel, f.FieldType, f.Status, f.Active, f.Required, f.Criticality,
                    f.Message, f.RawValue, f.NumericValue, f.EnteredUnit, f.NormalizedUnit,
                    f.NormalizedValue, f.Min, f.Max, f.MinInclusive, f.MaxInclusive, f.EvidenceRule,
                    f.EvidenceCount, f.EvidenceSatisfied, f.EvidenceRuleDetail
                }, QualityPlanSupport.Json),
                RecordedByMembershipId = ctx.MembershipId, RecordedAtUtc = now, UpdatedAtUtc = now
            }, ct);
        }

        if (failed)
        {
            var failedFields = decision.Fields.Where(f => f.Status == QualityDecisionEngine.FieldFail
                && (f.Required || f.Criticality == QualityCriticalities.Critical)).ToList();
            var ncr = await ncrs.CreateAutoForInspectionAsync(ctx.OrgId, ctx.MembershipId, row.CaseId,
                row.BranchId, inspectionId, failedFields, null, now, ct);
            row.NonconformanceId = ncr.NcrId;
            if (row.HoldId is null)
            {
                var hold = await holds.CreateCoreAsync(ctx.OrgId, ctx.MembershipId, row.CaseId, row.BranchId,
                    inspectionId, ncr.NcrId, "Case", row.CaseId,
                    $"{row.StageName} inspection failed: {decision.Summary}",
                    "inspection-failed", "Review and disposition the nonconformance, complete any rework and pass reinspection.",
                    null, now, ct);
                hold.Status = QualityPlanHoldStatus.AwaitingReview;
                await store.UpdateHoldAsync(hold, ct);
                row.HoldId = hold.HoldId;
            }
        }
        await store.UpdateInspectionAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection changed concurrently; refresh and retry."));
        }
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.submitted",
            "quality-plan-inspection", row.InspectionId, $"outcome={decision.Outcome};status={row.Status}", ct);
        if (failed)
        {
            await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.review",
                NotificationEvents.QualityInspectionFailed, "quality-plan-inspection", row.InspectionId,
                row.CaseId, ctx.MembershipId, "failed", ct, uow);
            await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.inspect",
                NotificationEvents.QualityNonconformanceCreated, "quality-plan-ncr",
                row.NonconformanceId, row.CaseId, ctx.MembershipId, "auto", ct, uow);
            await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.release",
                NotificationEvents.QualityHoldCreated, "quality-plan-hold", row.HoldId,
                row.CaseId, ctx.MembershipId, "auto", ct, uow);
        }
        else if (reviewRequiredNow)
        {
            await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.review",
                NotificationEvents.QualityReviewRequired, "quality-plan-inspection", row.InspectionId,
                row.CaseId, ctx.MembershipId, "review", ct, uow);
        }
        else
        {
            await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.inspect",
                NotificationEvents.QualityInspectionPassed, "quality-plan-inspection", row.InspectionId,
                row.CaseId, ctx.MembershipId, "passed", ct, uow);
        }
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    // ---- Review / conditional acceptance / cancel / reinspect ----
    public async Task<Result<PlanInspectionDetailView>> ReviewAsync(
        MembershipContext ctx, Guid inspectionId, ReviewPlanInspectionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.review")) return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, row.CaseId, ct);
        if (branchDenial is not null) return Result<PlanInspectionDetailView>.Fail(branchDenial);
        if (row.Status != QualityInspectionStatus.UnderReview)
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict($"Only an under-review inspection can be reviewed (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection changed concurrently; refresh and retry."));
        if (row.InspectorMembershipId == ctx.MembershipId || row.AssignedInspectorMembershipId == ctx.MembershipId)
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden("Independent review requires a reviewer other than the inspector."));
        var decision = input.Decision ?? string.Empty;
        var note = QualityPlanSupport.BlankToNull(input.Note);
        if (note is { Length: > 2000 }) return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Review note is limited to 2000 characters."));
        var now = clock.UtcNow;
        if (string.Equals(decision, QualityInspectionReviewDecisions.Approve, StringComparison.OrdinalIgnoreCase))
        {
            row.Status = QualityInspectionStatus.Passed;
            row.DecisionOutcome = QualityInspectionDecisions.Pass;
            row.DecisionSummary = "All mandatory criteria passed; independent review approved.";
            row.ReviewerMembershipId = ctx.MembershipId;
            row.DecidedAtUtc = now;
            row.CompletedAtUtc = now;
            row.ReviewNote = note;
            row.UpdatedAtUtc = now;
            await store.UpdateInspectionAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.approved",
                "quality-plan-inspection", row.InspectionId, note, ct);
            await QualityPlanSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
                [row.InspectorMembershipId ?? Guid.Empty, row.CreatedByMembershipId],
                NotificationEvents.QualityInspectionPassed, "quality-plan-inspection", row.InspectionId,
                row.CaseId, ctx.MembershipId, "approved", ct, uow);
        }
        else if (string.Equals(decision, QualityInspectionReviewDecisions.Reject, StringComparison.OrdinalIgnoreCase)
            || string.Equals(decision, QualityInspectionReviewDecisions.RequestReinspection, StringComparison.OrdinalIgnoreCase))
        {
            if (note is null || note.Length < 3)
                return Result<PlanInspectionDetailView>.Fail(Errors.Validation("A rejection/reinspection note is required (min 3 characters)."));
            var reinspectionRequested = string.Equals(decision, QualityInspectionReviewDecisions.RequestReinspection, StringComparison.OrdinalIgnoreCase);
            row.Status = QualityInspectionStatus.Failed;
            row.DecisionOutcome = QualityInspectionDecisions.Fail;
            row.DecisionSummary = reinspectionRequested
                ? $"Reinspection requested during review: {note}"
                : $"Rejected in independent review: {note}";
            row.ReviewerMembershipId = ctx.MembershipId;
            row.DecidedAtUtc = now;
            row.CompletedAtUtc = now;
            row.ReviewNote = note;
            row.UpdatedAtUtc = now;
            if (row.NonconformanceId is null)
            {
                var ncr = await ncrs.CreateAutoForInspectionAsync(ctx.OrgId, ctx.MembershipId, row.CaseId,
                    row.BranchId, inspectionId, [], $"Review: {note}", now, ct);
                row.NonconformanceId = ncr.NcrId;
            }
            if (row.HoldId is null)
            {
                var hold = await holds.CreateCoreAsync(ctx.OrgId, ctx.MembershipId, row.CaseId, row.BranchId,
                    inspectionId, row.NonconformanceId, "Case", row.CaseId,
                    reinspectionRequested ? $"Reinspection requested: {note}" : $"Inspection rejected in review: {note}",
                    reinspectionRequested ? "review-reinspection-requested" : "review-rejected",
                    "Resolve the nonconformance, complete any required rework and pass reinspection.", null, now, ct);
                hold.Status = QualityPlanHoldStatus.AwaitingReview;
                await store.UpdateHoldAsync(hold, ct);
                row.HoldId = hold.HoldId;
            }
            await store.UpdateInspectionAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId,
                reinspectionRequested ? "quality.inspection.reinspection-requested" : "quality.inspection.rejected",
                "quality-plan-inspection", row.InspectionId, note, ct);
            await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.inspect",
                reinspectionRequested ? NotificationEvents.QualityReinspectionRequested : NotificationEvents.QualityInspectionFailed,
                "quality-plan-inspection", row.InspectionId, row.CaseId, ctx.MembershipId, "review-fail", ct, uow);
        }
        else if (string.Equals(decision, QualityInspectionReviewDecisions.RequestEvidence, StringComparison.OrdinalIgnoreCase))
        {
            if (note is null || note.Length < 3)
                return Result<PlanInspectionDetailView>.Fail(Errors.Validation("An evidence request note is required (min 3 characters)."));
            row.Status = QualityInspectionStatus.Draft;
            row.ReviewerMembershipId = ctx.MembershipId;
            row.DecidedAtUtc = null;
            row.CompletedAtUtc = null;
            row.ReviewNote = note;
            row.DecisionOutcome = QualityInspectionDecisions.Incomplete;
            row.DecisionSummary = "Additional evidence requested: " + note;
            row.UpdatedAtUtc = now;
            await store.UpdateInspectionAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.evidence-requested",
                "quality-plan-inspection", row.InspectionId, note, ct);
            await QualityPlanSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
                [row.InspectorMembershipId ?? row.AssignedInspectorMembershipId ?? Guid.Empty],
                NotificationEvents.QualityEvidenceRequested, "quality-plan-inspection", row.InspectionId,
                row.CaseId, ctx.MembershipId, "evidence-request", ct, uow);
        }
        else
        {
            return Result<PlanInspectionDetailView>.Fail(Errors.Validation(
                "Review decision must be Approve, Reject, RequestEvidence or RequestReinspection."));
        }
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<PlanInspectionDetailView>> ConditionalAcceptAsync(
        MembershipContext ctx, Guid inspectionId, ConditionalAcceptRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.release") && !ctx.Has("quality.override"))
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, row.CaseId, ct);
        if (branchDenial is not null) return Result<PlanInspectionDetailView>.Fail(branchDenial);
        if (row.Status is not (QualityInspectionStatus.UnderReview or QualityInspectionStatus.Failed))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict(
                $"Only an under-review or failed inspection can be conditionally accepted (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection changed concurrently; refresh and retry."));
        if (row.InspectorMembershipId == ctx.MembershipId)
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden("Independent conditional acceptance requires a decision-maker other than the inspector."));
        var now = clock.UtcNow;
        if (input.ValidUntilUtc <= now)
            return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Conditional acceptance validity must be in the future."));
        var reason = (input.Reason ?? string.Empty).Trim();
        var restrictions = (input.Restrictions ?? string.Empty).Trim();
        if (reason.Length is < 10 or > 1000)
            return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Conditional acceptance reason is required (10-1000 characters)."));
        if (restrictions.Length is < 3 or > 1000)
            return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Conditional acceptance restrictions are required (3-1000 characters)."));
        var snapshot = ParseSnapshot(row);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (!snapshot.Binding.AllowConditionalAcceptance || !(settings?.AllowConditionalAcceptance ?? false))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict(
                "Conditional acceptance is not enabled by both the organization policy and the applicable plan version."));
        var explanation = DeserializeExplanation(row.DecisionJson);
        if (explanation is null)
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection has no server decision to conditionally accept."));
        if (explanation.Fields.Any(f => f.Status == QualityDecisionEngine.FieldFail && f.Criticality == QualityCriticalities.Critical))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Critical failed criteria cannot be conditionally accepted."));
        var failedFields = explanation.Fields.Where(f => f.Status == QualityDecisionEngine.FieldFail).ToList();
        if (failedFields.Count == 0)
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection has no failed criteria requiring conditional acceptance."));
        var failedDefinition = snapshot.Schema.Sections.SelectMany(s => s.Fields)
            .Where(f => failedFields.Any(ff => string.Equals(ff.FieldCode, f.Code, StringComparison.OrdinalIgnoreCase))).ToList();
        if (failedDefinition.Any(f => !f.AllowConditional || string.Equals(f.Criticality, QualityCriticalities.Critical, StringComparison.OrdinalIgnoreCase)))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict(
                "One or more failed criteria are not eligible for conditional acceptance."));
        row.Status = QualityInspectionStatus.ConditionallyAccepted;
        row.DecisionOutcome = QualityInspectionDecisions.ConditionallyAccepted;
        row.DecisionSummary = $"Conditionally accepted until {input.ValidUntilUtc:O}: {reason}";
        row.ConditionalReason = reason;
        row.ConditionalRestrictions = restrictions;
        row.ConditionalValidUntilUtc = input.ValidUntilUtc;
        row.ReviewerMembershipId = ctx.MembershipId;
        row.DecidedAtUtc = now;
        row.CompletedAtUtc = now;
        row.ReviewNote = reason;
        row.UpdatedAtUtc = now;
        if (row.NonconformanceId is { } ncrId)
        {
            var ncr = await store.GetNcrAsync(ctx.OrgId, ncrId, ct);
            if (ncr is not null && ncr.Status != QualityPlanNonconformanceStatus.Closed)
            {
                ncr.Disposition = QualityPlanDisposition.Other;
                ncr.DispositionNote = $"Conditionally accepted: {reason}";
                ncr.Status = QualityPlanNonconformanceStatus.Closed;
                ncr.ResolutionNote = $"Conditionally accepted until {input.ValidUntilUtc:O}; restrictions: {restrictions}";
                ncr.ClosedAtUtc = now;
                ncr.UpdatedAtUtc = now;
                await store.UpdateNcrAsync(ncr, ct);
            }
        }
        if (row.HoldId is { } holdId)
        {
            var hold = await store.GetHoldAsync(ctx.OrgId, holdId, ct);
            if (hold is not null && QualityPlanHoldStatuses.IsBlocking(hold.Status.ToString()))
            {
                hold.Status = QualityPlanHoldStatus.Released;
                hold.ReleasedByMembershipId = ctx.MembershipId;
                hold.ReleasedAtUtc = now;
                hold.ReleaseNote = $"Released by conditional acceptance until {input.ValidUntilUtc:O}: {reason}";
                hold.UpdatedAtUtc = now;
                await store.UpdateHoldAsync(hold, ct);
                if (hold.LegacyHoldId is { } legacyId)
                {
                    var legacy = await legacyHolds.GetAsync(legacyId, ct);
                    if (legacy is not null && legacy.OrgId == ctx.OrgId && legacy.Status == QualityHoldStatus.Active)
                    {
                        legacy.Status = QualityHoldStatus.Released;
                        legacy.ReleasedByMembershipId = ctx.MembershipId;
                        legacy.ReleasedAtUtc = now;
                        legacy.ReleaseNote = hold.ReleaseNote;
                        await legacyHolds.UpdateAsync(legacy, ct);
                    }
                }
            }
        }
        await store.UpdateInspectionAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.conditionally-accepted",
            "quality-plan-inspection", row.InspectionId, $"until={input.ValidUntilUtc:O};{reason}", ct);
        await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.inspect",
            NotificationEvents.QualityInspectionPassed, "quality-plan-inspection", row.InspectionId,
            row.CaseId, ctx.MembershipId, "conditional", ct, uow);
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<PlanInspectionDetailView>> CancelAsync(
        MembershipContext ctx, Guid inspectionId, CancelPlanInspectionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.review") && !ctx.Has("quality.plans.manage"))
            return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var row = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
        if (row is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", inspectionId.ToString()));
        if (row.Status is QualityInspectionStatus.Passed or QualityInspectionStatus.Failed
            or QualityInspectionStatus.ConditionallyAccepted or QualityInspectionStatus.Cancelled
            or QualityInspectionStatus.Superseded or QualityInspectionStatus.OnHold)
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict($"Inspection cannot be cancelled in status {row.Status}."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Inspection changed concurrently; refresh and retry."));
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000) return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Cancellation reason is required (3-1000 characters)."));
        row.Status = QualityInspectionStatus.Cancelled;
        row.DecisionOutcome = "Cancelled";
        row.DecisionSummary = "Cancelled: " + reason;
        row.ReviewNote = reason;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateInspectionAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.cancelled",
            "quality-plan-inspection", row.InspectionId, reason, ct);
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<PlanInspectionDetailView>> ReinspectAsync(
        MembershipContext ctx, Guid originalInspectionId, ReinspectRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<PlanInspectionDetailView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PlanInspectionDetailView>.Fail(writable.Error);
        var original = await store.GetInspectionAsync(ctx.OrgId, originalInspectionId, ct);
        if (original is null) return Result<PlanInspectionDetailView>.Fail(Errors.NotFound("quality-plan-inspection", originalInspectionId.ToString()));
        var branchDenial = await BranchDenialAsync(ctx, original.CaseId, ct);
        if (branchDenial is not null) return Result<PlanInspectionDetailView>.Fail(branchDenial);
        if (original.Status is not (QualityInspectionStatus.Failed or QualityInspectionStatus.ConditionallyAccepted))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Reinspection requires a failed or conditionally accepted inspection."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, original.RowVersion))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Original inspection changed concurrently; refresh and retry."));
        var opKey = QualityPlanSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 200 }) return Result<PlanInspectionDetailView>.Fail(Errors.Validation("Idempotency key is limited to 200 characters."));
        if (opKey is not null && await store.FindInspectionByOpKeyAsync(ctx.OrgId, opKey, ct) is { } duplicate)
            return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, duplicate, ct));
        var existingReinspections = await store.ListInspectionsByOriginalAsync(ctx.OrgId, originalInspectionId, ct);
        if (existingReinspections.Any(r => r.Status != QualityInspectionStatus.Cancelled && r.Status != QualityInspectionStatus.Superseded))
            return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("An active reinspection already exists for this inspection."));
        var snapshot = ParseSnapshot(original);
        var templateVersion = await store.GetTemplateVersionAsync(ctx.OrgId, original.TemplateVersionId, ct);
        if (templateVersion is null) return Result<PlanInspectionDetailView>.Fail(Errors.Conflict("Original template version no longer resolves."));
        Guid? assigned = input.AssignedInspectorMembershipId;
        if (assigned.HasValue)
        {
            var eligible = await CheckInspectorAsync(ctx, assigned.Value, snapshot.Binding, clock.UtcNow, ct);
            if (eligible.IsFailure) return Result<PlanInspectionDetailView>.Fail(eligible.Error);
        }
        var now = clock.UtcNow;
        var row = NewInspectionRow(ctx.OrgId, original.CaseId, original.BranchId, original.PlanId,
            new QualityPlanVersion { PlanVersionId = original.PlanVersionId, VersionNumber = original.PlanVersionNumber },
            snapshot.Binding, templateVersion, snapshot.Schema, original.TaskId, original.OperationKey,
            original.WorkcellId, input.DueDateUtc, originalInspectionId,
            opKey ?? $"reinspect:{originalInspectionId:N}:{now.UtcTicks}", ctx.MembershipId, now);
        row.Priority = NormalizePriority(input.Priority) ?? original.Priority;
        if (assigned.HasValue)
        {
            row.AssignedInspectorMembershipId = assigned;
            row.Status = QualityInspectionStatus.Assigned;
        }
        await store.AddInspectionAsync(row, ct);
        if (assigned.HasValue)
            await AddAssignmentAsync(ctx.OrgId, row.InspectionId, assigned.Value, QualityInspectorRoles.Inspector,
                QualityAssignmentActions.Assigned, "Reinspection", ctx.MembershipId, now, ct);
        // Link NCR(s) and update hold state to AwaitingReinspection.
        var ncrsForOriginal = await store.ListNcrsForInspectionAsync(ctx.OrgId, originalInspectionId, ct);
        foreach (var ncr in ncrsForOriginal.Where(n => n.Status is not (QualityPlanNonconformanceStatus.Closed or QualityPlanNonconformanceStatus.Cancelled)))
        {
            ncr.ReinspectionId = row.InspectionId;
            if (ncr.Status == QualityPlanNonconformanceStatus.ReworkRequired)
                ncr.Status = QualityPlanNonconformanceStatus.RetestRequired;
            ncr.UpdatedAtUtc = now;
            await store.UpdateNcrAsync(ncr, ct);
        }
        if (original.HoldId is { } holdId)
        {
            var hold = await store.GetHoldAsync(ctx.OrgId, holdId, ct);
            if (hold is not null && QualityPlanHoldStatuses.IsBlocking(hold.Status.ToString()))
            {
                hold.Status = QualityPlanHoldStatus.AwaitingReinspection;
                hold.UpdatedAtUtc = now;
                await store.UpdateHoldAsync(hold, ct);
            }
        }
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.inspection.reinspection-created",
            "quality-plan-inspection", row.InspectionId, $"original={originalInspectionId}", ct);
        if (assigned.HasValue)
            await NotifyMembershipAsync(row, assigned.Value, NotificationEvents.QualityReinspectionRequested, "reinspect", ct);
        else
            await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.inspect",
                NotificationEvents.QualityReinspectionRequested, "quality-plan-inspection", row.InspectionId,
                row.CaseId, ctx.MembershipId, "reinspection", ct, uow);
        return Result<PlanInspectionDetailView>.Ok(await BuildDetailAsync(ctx.OrgId, row, ct));
    }

    // Use a tiny adapter over the injected store dependency (resolved via store? no) —

    // ---- Internal helpers ----
    private async Task<Result> CheckInspectorAsync(
        MembershipContext ctx, Guid membershipId, QualityPlanStageBindingView binding,
        DateTimeOffset now, CancellationToken ct)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active)
            return Result.Fail(Errors.Forbidden("Inspector must be an active member of this organization."));
        var requirement = binding.InspectorRequirements;
        if (requirement is null) return Result.Ok();
        if (!string.IsNullOrWhiteSpace(requirement.RequiredPermission)
            && !PermissionCatalog.All.Contains(requirement.RequiredPermission))
            return Result.Fail(Errors.Forbidden($"Inspector permission requirement '{requirement.RequiredPermission}' is not configured."));
        if (!string.IsNullOrWhiteSpace(requirement.RequiredPermission)
            && !ctx.Has(requirement.RequiredPermission))
            return Result.Fail(Errors.Forbidden($"Inspector lacks required permission '{requirement.RequiredPermission}'."));
        var eligibility = await inspectors.EvaluateAsync(ctx.OrgId, membershipId, new QualityInspectorRequirement(
            requirement.SkillId, requirement.MinLevelOrdinal, requirement.CertificationTypeId,
            requirement.WorkcenterRequirementId, requirement.RequiredPermission), now, ct);
        return eligibility.Eligible
            ? Result.Ok()
            : Result.Fail(Errors.Forbidden(eligibility.Summary + " " + string.Join(" ", eligibility.ReasonCodes)));
    }

    private async Task<Error?> BranchDenialAsync(MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        if (!ctx.BranchId.HasValue) return null;
        var facts = await store.LoadCaseContextAsync(ctx.OrgId, caseId, ct);
        if (facts is null) return Errors.NotFound("case", caseId.ToString());
        return facts.BranchId.HasValue && facts.BranchId != ctx.BranchId ? Errors.Forbidden() : null;
    }

    private async Task AddAssignmentAsync(Guid orgId, Guid inspectionId, Guid membershipId, string role,
        string action, string? reason, Guid actorId, DateTimeOffset now, CancellationToken ct)
    {
        await store.AddAssignmentHistoryAsync(new QualityInspectionAssignmentHistory
        {
            AssignmentId = Guid.NewGuid(), OrgId = orgId, InspectionId = inspectionId,
            MembershipId = membershipId, Role = role, Action = action, Reason = reason,
            ActorMembershipId = actorId, OccurredAtUtc = now
        }, ct);
    }

    private async Task NotifyMembershipAsync(QualityPlanInspection inspection, Guid membershipId, string eventType,
        string dedupeSuffix, CancellationToken ct)
    {
        await QualityPlanSupport.NotifyMembershipAsync(notifications, memberships, inspection.OrgId, membershipId,
            eventType, "quality-plan-inspection", inspection.InspectionId, inspection.CaseId,
            inspection.CreatedByMembershipId, dedupeSuffix, ct, uow);
    }

    private static string? NormalizePriority(string? priority)
    {
        if (string.IsNullOrWhiteSpace(priority)) return null;
        return new[] { "Low", "Normal", "High", "Urgent" }
            .FirstOrDefault(p => string.Equals(p, priority.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Normal";
    }

    private static QualityPlanInspectionSnapshot ParseSnapshot(QualityPlanInspection row)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<QualityPlanInspectionSnapshot>(row.SnapshotJson, QualityPlanSupport.Json);
            if (parsed is not null && parsed.Schema is not null && parsed.Binding is not null) return parsed;
        }
        catch (JsonException) { /* fall through */ }
        return new QualityPlanInspectionSnapshot(
            new QualityPlanStageBindingView(row.StageCode, row.StageName, Guid.Empty, row.TemplateId, "?", "?",
                row.TemplateVersionId, row.TemplateVersionNumber, true, false, QualityStageGateBehaviors.BeforeRelease,
                false, null),
            new QualityTemplateSchema([new QualityTemplateSection("invalid", "Invalid snapshot", null, 0, [])]));
    }

    private static QualityDecisionExplanationView ToExplanation(
        QualityDecisionResult d, IReadOnlyDictionary<string, JsonElement> values) => new(
        d.Outcome, d.Summary, d.PassedFields, d.FailedFields, d.MissingFields, d.InvalidFields,
        d.MissingEvidenceFields, d.Warnings, d.AppliedPolicyCodes, d.ReviewRequired, false,
        null, null,
        d.Fields.Select(f => new QualityFieldExplanationView(f.FieldCode, f.FieldLabel, f.FieldType,
            f.Status, f.Active, f.Required, f.Criticality, f.Message, f.RawValue, f.NormalizedValue,
            f.NormalizedUnit, f.Min, f.Max, f.MinInclusive, f.MaxInclusive, f.EvidenceRule,
            f.EvidenceCount, f.EvidenceSatisfied)).ToList());

    private static QualityDecisionExplanationView? DeserializeExplanation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<QualityDecisionExplanationView>(json, QualityPlanSupport.Json); }
        catch (JsonException) { return null; }
    }

    private sealed class MappingCache
    {
        public Dictionary<Guid, string> Names { get; } = [];
        public Dictionary<Guid, string> Cases { get; } = [];
        public Dictionary<Guid, QualityPlan> Plans { get; } = [];
        public Dictionary<Guid, QualityInspectionTemplate> Templates { get; } = [];
    }

    internal async Task<IReadOnlyList<PlanInspectionListItemView>> MapListItemsAsync(
        Guid orgId, IReadOnlyList<QualityPlanInspection> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var map = await LoadMapAsync(orgId, rows, ct);
        return rows.Select(r => ToListItem(r, map)).ToList();
    }

    private async Task<MappingCache> LoadMapAsync(Guid orgId, IReadOnlyList<QualityPlanInspection> rows, CancellationToken ct)
    {
        var cache = new MappingCache();
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r => new[]
        {
            r.AssignedInspectorMembershipId ?? Guid.Empty, r.InspectorMembershipId ?? Guid.Empty,
            r.ReviewerMembershipId ?? Guid.Empty, r.CreatedByMembershipId
        }).ToList(), ct);
        foreach (var (k, v) in names) cache.Names[k] = v;
        var cases = await store.GetCaseNumbersAsync(orgId, rows.Select(r => r.CaseId).ToList(), ct);
        foreach (var (k, v) in cases) cache.Cases[k] = v;
        foreach (var planId in rows.Select(r => r.PlanId).Distinct())
        {
            var plan = await store.GetPlanAsync(orgId, planId, ct);
            if (plan is not null) cache.Plans[planId] = plan;
        }
        foreach (var templateId in rows.Select(r => r.TemplateId).Distinct())
        {
            var tpl = await store.GetTemplateAsync(orgId, templateId, ct);
            if (tpl is not null) cache.Templates[templateId] = tpl;
        }
        return cache;
    }

    private static PlanInspectionListItemView ToListItem(QualityPlanInspection r, MappingCache cache) => new(
        r.InspectionId, r.CaseId, cache.Cases.GetValueOrDefault(r.CaseId), r.TaskId,
        r.PlanId, cache.Plans.GetValueOrDefault(r.PlanId)?.Code, cache.Plans.GetValueOrDefault(r.PlanId)?.Name,
        r.PlanVersionId, r.PlanVersionNumber, r.TemplateId,
        cache.Templates.GetValueOrDefault(r.TemplateId)?.Code, cache.Templates.GetValueOrDefault(r.TemplateId)?.Name,
        r.TemplateVersionId, r.TemplateVersionNumber, r.StageCode, r.StageName, r.StageSequence,
        r.Status.ToString(), r.DecisionOutcome, r.DecisionSummary, r.Priority, r.DueDateUtc,
        r.AssignedInspectorMembershipId,
        r.AssignedInspectorMembershipId.HasValue ? cache.Names.GetValueOrDefault(r.AssignedInspectorMembershipId.Value) : null,
        r.InspectorMembershipId, r.InspectorMembershipId.HasValue ? cache.Names.GetValueOrDefault(r.InspectorMembershipId.Value) : null,
        r.ReviewerMembershipId, r.ReviewerMembershipId.HasValue ? cache.Names.GetValueOrDefault(r.ReviewerMembershipId.Value) : null,
        r.ReviewNote, r.OperationKey, r.WorkcellId, r.OriginalInspectionId, r.ReworkTaskId, r.HoldId,
        r.NonconformanceId, r.StartedAtUtc, r.SubmittedAtUtc, r.DecidedAtUtc, r.CompletedAtUtc,
        r.ConditionalValidUntilUtc, r.ConditionalRestrictions, r.ConditionalReason,
        r.CreatedByMembershipId, r.CreatedAtUtc, r.UpdatedAtUtc, RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty);

    private async Task<PlanInspectionDetailView> BuildDetailAsync(Guid orgId, QualityPlanInspection row, CancellationToken ct)
    {
        var map = await LoadMapAsync(orgId, [row], ct);
        var summary = ToListItem(row, map);
        var snapshot = ParseSnapshot(row);
        var draftValues = new Dictionary<string, JsonElement>();
        if (!string.IsNullOrWhiteSpace(row.ResultValuesJson))
        {
            try { draftValues = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(row.ResultValuesJson, QualityPlanSupport.Json) ?? []; }
            catch (JsonException) { draftValues = []; }
        }
        var resultRows = await store.ListResultsAsync(orgId, row.InspectionId, ct);
        var resultViews = resultRows.Select(r => new QualityInspectionValueView(
            r.FieldCode, r.FieldLabel, r.FieldType, r.RawValue, r.NumericValue, r.EnteredUnit,
            r.NormalizedUnit, r.NormalizedValue, r.MinSnapshot, r.MaxSnapshot, r.MinInclusive,
            r.MaxInclusive, r.Status, r.Message, r.Criticality,
            string.IsNullOrWhiteSpace(r.EvaluationJson) ? null : JsonDocument.Parse(r.EvaluationJson).RootElement.Clone(),
            r.RecordedByMembershipId, r.RecordedAtUtc, RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty)).ToList();
        var evidenceRows = await store.ListEvidenceAsync(orgId, row.InspectionId, ct);
        var evidenceViews = evidenceRows.Select(e => new QualityInspectionEvidenceView(
            e.EvidenceId, e.InspectionId, e.FieldCode, e.Description, e.FileName, e.ContentType,
            e.SizeBytes, e.Sha256, e.UploadedByMembershipId, e.CreatedAtUtc)).ToList();
        var assignmentRows = await store.ListAssignmentsAsync(orgId, row.InspectionId, ct);
        var assignmentViews = assignmentRows.Select(a => new QualityInspectionAssignmentView(
            a.AssignmentId, a.InspectionId, a.MembershipId, map.Names.GetValueOrDefault(a.MembershipId),
            a.Role, a.Action, a.Reason, a.ActorMembershipId, a.OccurredAtUtc)).ToList();
        var ncrViews = await ncrs.ToViewsAsync(orgId, await store.ListNcrsForInspectionAsync(orgId, row.InspectionId, ct), ct);
        var activeHold = await store.FindBlockingHoldForInspectionAsync(orgId, row.InspectionId, ct);
        var holdView = activeHold is null ? null : await holds.ToViewAsync(orgId, activeHold, ct);
        return new PlanInspectionDetailView(summary, snapshot.Schema, draftValues, resultViews,
            evidenceViews, assignmentViews, DeserializeExplanation(row.DecisionJson), row.EvidenceNote,
            ncrViews, holdView);
    }
}
