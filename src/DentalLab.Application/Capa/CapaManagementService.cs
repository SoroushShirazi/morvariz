// Module 08: CAPA initiation, source linking, problem definition, scope,
// impact, related incidents, controlled lifecycle and reopening. Owning
// source modules remain authoritative; source records are referenced and
// permission-checked, never copied as editable CAPA tables.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;

namespace DentalLab.Application.Capa;

public sealed class CapaManagementService(
    ICapaStore store,
    ICapaSourceResolver sourceResolver,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static readonly string[] ScopeTypes =
    [
        "SingleProduct", "MultipleCases", "ProductionBatch", "MaterialBatch", "WorkCenter", "Equipment",
        "ProductionRouting", "TechnicianGroup", "TimeInterval", "ProductFamily", "RecurringProcess",
        "MultipleRecordTypes", "Other"
    ];

    private static bool CanAccessSourceType(MembershipContext ctx, string sourceType) => sourceType switch
    {
        CapaSourceTypes.QualityPlanInspection or CapaSourceTypes.QualityPlanNonconformance
            or CapaSourceTypes.LegacyNonconformance => ctx.Has("quality.read"),
        CapaSourceTypes.EquipmentIncident => ctx.Has("equipment.read"),
        CapaSourceTypes.ProductionTask => ctx.Has("tasks.read"),
        CapaSourceTypes.CaseFeedback => ctx.Has("cases.read"),
        CapaSourceTypes.InternalReview => ctx.Has("audit.read"),
        CapaSourceTypes.Management => ctx.Has("capa.manage"),
        _ => false
    };

    public async Task<Result<CapaPageView>> ListAsync(
        MembershipContext ctx, string? query = null, string? status = null, string? classification = null,
        string? riskCategory = null, string? priority = null, Guid? ownerMembershipId = null,
        Guid? departmentOrgUnitId = null, Guid? workCenterId = null, string? sourceType = null,
        DateOnly? createdFrom = null, DateOnly? createdTo = null, DateOnly? dueFrom = null,
        DateOnly? dueTo = null, bool overdueOnly = false, int page = 1, int pageSize = 25,
        CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaPageView>.Fail(Errors.Forbidden());
        page = Math.Max(1, page);
        pageSize = pageSize is < 1 or > 200 ? 25 : pageSize;
        if (sourceType is not null && !CapaSourceTypes.IsKnown(sourceType))
            return Result<CapaPageView>.Fail(Errors.Validation("Unknown CAPA source type filter."));
        if (createdFrom.HasValue && createdTo.HasValue && createdFrom > createdTo)
            return Result<CapaPageView>.Fail(Errors.Validation("Created-from cannot be after created-to."));
        if (dueFrom.HasValue && dueTo.HasValue && dueFrom > dueTo)
            return Result<CapaPageView>.Fail(Errors.Validation("Due-from cannot be after due-to."));
        if (riskCategory is not null && !CapaRiskCategories.All.Contains(riskCategory, StringComparer.OrdinalIgnoreCase))
            return Result<CapaPageView>.Fail(Errors.Validation("Unknown risk category filter."));
        if (priority is not null && CapaSupport.NormalizePriorityOrNull(priority) is null)
            return Result<CapaPageView>.Fail(Errors.Validation("Unknown priority filter."));
        var (rows, total) = await store.SearchCapasAsync(ctx.OrgId, query, status, classification,
            riskCategory, priority, ownerMembershipId, departmentOrgUnitId, workCenterId,
            ctx.BranchId, sourceType, createdFrom, createdTo, dueFrom, dueTo, overdueOnly, page, pageSize, ct);
        var ids = rows.Select(r => r.CapaId).ToList();
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.OwnerMembershipId ?? Guid.Empty).ToList(), ct);
        var cases = await store.GetCaseNumbersAsync(ctx.OrgId, rows.Where(r => r.CaseId.HasValue).Select(r => r.CaseId!.Value).ToList(), ct);
        var sources = await store.ListSourcesForCapasAsync(ctx.OrgId, ids, ct);
        var actions = await store.ListActionsForCapasAsync(ctx.OrgId, ids, ct);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var sourceByCapa = sources.GroupBy(s => s.CapaId).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Relationship == CapaSourceRelationships.Primary ? 0 : 1).First());
        var actionByCapa = actions.GroupBy(a => a.CapaId).ToDictionary(g => g.Key, g => g.ToList());
        var items = rows.Select(r => ToListItem(r, names, cases, sourceByCapa.GetValueOrDefault(r.CapaId),
            actionByCapa.GetValueOrDefault(r.CapaId) ?? [], today)).ToList();
        return Result<CapaPageView>.Ok(new CapaPageView(items, total, page, pageSize, clock.UtcNow));
    }

    public async Task<Result<CapaDetailView>> GetAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, row);
        if (branchDenied is not null) return Result<CapaDetailView>.Fail(branchDenied);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<IReadOnlyList<CapaSourceCandidateView>>> SearchSourcesAsync(
        MembershipContext ctx, string? sourceType, string? query, int limit = 30, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read") && !ctx.Has("capa.manage")) return Result<IReadOnlyList<CapaSourceCandidateView>>.Fail(Errors.Forbidden());
        sourceType = CapaSupport.BlankToNull(sourceType);
        if (sourceType is not null)
        {
            if (!CapaSourceTypes.IsKnown(sourceType)) return Result<IReadOnlyList<CapaSourceCandidateView>>.Fail(Errors.Validation("Unknown source type."));
            if (!CanAccessSourceType(ctx, sourceType)) return Result<IReadOnlyList<CapaSourceCandidateView>>.Fail(Errors.Forbidden());
        }
        limit = Math.Clamp(limit, 1, 100);
        var rows = await sourceResolver.SearchAsync(ctx.OrgId, sourceType, query, limit, ct);
        rows = rows.Where(r => CapaSourceTypes.IsKnown(r.SourceType) && CanAccessSourceType(ctx, r.SourceType)
            && !(ctx.BranchId.HasValue && r.BranchId.HasValue && ctx.BranchId != r.BranchId)).ToList();
        var caseIds = rows.Where(r => r.CaseId.HasValue).Select(r => r.CaseId!.Value).Distinct().ToList();
        var cases = await store.GetCaseNumbersAsync(ctx.OrgId, caseIds, ct);
        return Result<IReadOnlyList<CapaSourceCandidateView>>.Ok(rows.Select(r =>
            new CapaSourceCandidateView(r.SourceType, r.SourceId, r.Reference, r.Title, r.Summary,
                r.CaseId, r.CaseId.HasValue ? cases.GetValueOrDefault(r.CaseId.Value) : null,
                r.BranchId, r.Category, r.Severity, r.OccurredAtUtc, r.Dimensions, r.SnapshotJson)).ToList());
    }

    public async Task<Result<CapaSourceCandidateView>> PreviewSourceAsync(
        MembershipContext ctx, string sourceType, Guid sourceId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read") && !ctx.Has("capa.manage")) return Result<CapaSourceCandidateView>.Fail(Errors.Forbidden());
        if (!CapaSourceTypes.IsKnown(sourceType)) return Result<CapaSourceCandidateView>.Fail(Errors.Validation("Unknown source type."));
        if (!CanAccessSourceType(ctx, sourceType)) return Result<CapaSourceCandidateView>.Fail(Errors.Forbidden());
        var resolved = await sourceResolver.ResolveAsync(ctx.OrgId, sourceType, sourceId, ct);
        if (resolved is null) return Result<CapaSourceCandidateView>.Fail(Errors.NotFound("source-record", sourceId.ToString()));
        if (ctx.BranchId.HasValue && resolved.BranchId.HasValue && ctx.BranchId != resolved.BranchId)
            return Result<CapaSourceCandidateView>.Fail(Errors.NotFound("source-record", sourceId.ToString()));
        var cases = resolved.CaseId.HasValue
            ? await store.GetCaseNumbersAsync(ctx.OrgId, [resolved.CaseId.Value], ct) : new Dictionary<Guid, string>();
        return Result<CapaSourceCandidateView>.Ok(new CapaSourceCandidateView(
            resolved.SourceType, resolved.SourceId, resolved.Reference, resolved.Title, resolved.Summary,
            resolved.CaseId, resolved.CaseId.HasValue ? cases.GetValueOrDefault(resolved.CaseId.Value) : null,
            resolved.BranchId, resolved.Category, resolved.Severity, resolved.OccurredAtUtc,
            resolved.Dimensions, resolved.SnapshotJson));
    }

    public async Task<Result<CapaDetailView>> CreateAsync(
        MembershipContext ctx, CreateCapaRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (settings is { Enabled: false })
            return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA management is disabled for this organization."));
        var title = CapaSupport.Trim(input.Title);
        if (title.Length is < 3 or > 200)
            return Result<CapaDetailView>.Fail(Errors.Validation("CAPA title is required (3-200 characters)."));
        var classification = await ResolveClassificationAsync(ctx, input.ClassificationId, input.ClassificationCode, ct);
        if (classification is null)
            return Result<CapaDetailView>.Fail(Errors.Validation("An active CAPA classification is required."));
        if (CapaSupport.NormalizePriorityOrNull(input.Priority) is null && !string.IsNullOrWhiteSpace(input.Priority))
            return Result<CapaDetailView>.Fail(Errors.Validation("Priority must be Low, Medium, High or Urgent."));
        var priority = CapaSupport.NormalizePriority(input.Priority, classification.DefaultPriority ?? CapaPriorities.Medium);
        var priorityReason = CapaSupport.BlankToNull(input.PriorityReason);
        if (priorityReason is { Length: > 1000 })
            return Result<CapaDetailView>.Fail(Errors.Validation("Priority reason is limited to 1000 characters."));
        priorityReason ??= $"Classified as {priority} on initiation.";
        var severity = CapaSupport.BlankToNull(input.Severity);
        if (severity is { Length: > 40 }) return Result<CapaDetailView>.Fail(Errors.Validation("Severity is limited to 40 characters."));
        var visibility = NormalizeVisibility(input.Visibility);
        if (visibility is null) return Result<CapaDetailView>.Fail(Errors.Validation("Visibility must be Internal or Restricted."));
        var ownerId = input.OwnerMembershipId;
        if (ownerId.HasValue)
        {
            var owner = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, ownerId, "CAPA owner", ct);
            if (owner.IsFailure) return Result<CapaDetailView>.Fail(owner.Error);
        }
        var managerId = input.ResponsibleManagerMembershipId;
        if (managerId.HasValue)
        {
            var manager = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, managerId, "Responsible manager", ct);
            if (manager.IsFailure) return Result<CapaDetailView>.Fail(manager.Error);
        }
        if (input.TargetCompletionDate is { } target && target < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            return Result<CapaDetailView>.Fail(Errors.Validation("Target completion date cannot be in the past."));
        Guid? caseId = input.CaseId;
        if (caseId.HasValue)
        {
            var cases = await store.GetCaseNumbersAsync(ctx.OrgId, [caseId.Value], ct);
            if (!cases.ContainsKey(caseId.Value))
                return Result<CapaDetailView>.Fail(Errors.Validation("Case does not belong to this organization."));
        }
        CapaSourceCandidate? primary = null;
        if (!string.IsNullOrWhiteSpace(input.PrimarySourceType) || input.PrimarySourceId.HasValue)
        {
            var sourceType = input.PrimarySourceType?.Trim() ?? string.Empty;
            if (!CapaSourceTypes.IsKnown(sourceType) || !input.PrimarySourceId.HasValue)
                return Result<CapaDetailView>.Fail(Errors.Validation("Primary source requires a known type and source id."));
            if (!CanAccessSourceType(ctx, sourceType))
                return Result<CapaDetailView>.Fail(Errors.Forbidden());
            primary = await sourceResolver.ResolveAsync(ctx.OrgId, sourceType, input.PrimarySourceId.Value, ct);
            if (primary is null) return Result<CapaDetailView>.Fail(Errors.NotFound("source-record", input.PrimarySourceId.Value.ToString()));
            if (ctx.BranchId.HasValue && primary.BranchId.HasValue && ctx.BranchId != primary.BranchId)
                return Result<CapaDetailView>.Fail(Errors.Forbidden());
            if (!caseId.HasValue && primary.CaseId.HasValue) caseId = primary.CaseId;
            var duplicate = await store.FindActiveCapaForSourceAsync(ctx.OrgId, primary.SourceType, primary.SourceId, null, ct);
            if (duplicate is not null)
                return Result<CapaDetailView>.Fail(Errors.Conflict($"Source record is already covered by active CAPA {duplicate.Reference}."));
        }
        var now = clock.UtcNow;
        var row = new CapaRecord
        {
            CapaId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId,
            BranchId = primary?.BranchId ?? ctx.BranchId, Reference = await NewReferenceAsync(ctx.OrgId, now, ct),
            Title = title, ClassificationId = classification.ClassificationId,
            ClassificationCode = classification.Code, Status = CapaStatuses.Draft,
            Priority = priority, PriorityReason = priorityReason, Severity = severity,
            Visibility = visibility, OwnerMembershipId = ownerId,
            ResponsibleManagerMembershipId = managerId, TargetCompletionDate = input.TargetCompletionDate,
            DepartmentOrgUnitId = input.DepartmentOrgUnitId, WorkCenterId = input.WorkCenterId,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddCapaAsync(row, ct);
        if (primary is not null)
            await store.AddSourceAsync(NewSourceRef(ctx.OrgId, row.CapaId, primary, CapaSourceRelationships.Primary,
                "Primary source for CAPA initiation.", ctx.MembershipId, now), ct);
        var what = CapaSupport.BlankToNull(input.WhatHappened) ?? CapaSupport.BlankToNull(input.ActualOutcome);
        if (what is not null)
        {
            await store.AddProblemStatementAsync(new CapaProblemStatement
            {
                StatementId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = row.CapaId, Version = 1,
                WhatHappened = Truncate(what, 2000),
                ExpectedOutcome = Truncate(CapaSupport.BlankToNull(input.ExpectedOutcome) ?? "Conform to the approved requirement.", 1000),
                ActualOutcome = Truncate(CapaSupport.BlankToNull(input.ActualOutcome) ?? what, 1000),
                DetectedWhere = Truncate(CapaSupport.BlankToNull(input.DetectedWhere) ?? "Not yet recorded", 300),
                DetectedAtUtc = now, DetectionMethod = Truncate(CapaSupport.BlankToNull(input.DetectionMethod) ?? "Manual report", 200),
                ProductProcessInvolved = "Not yet specified",
                SupportingRecords = primary?.Reference ?? string.Empty,
                IsConfirmed = false, ImmediateImpact = Truncate(CapaSupport.BlankToNull(input.ImmediateImpact) ?? "Not yet assessed", 1000),
                RecordedByMembershipId = ctx.MembershipId, RecordedAtUtc = now
            }, ct);
        }
        await store.AddStatusHistoryAsync(new CapaStatusHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = row.CapaId, FromStatus = null,
            ToStatus = CapaStatuses.Draft, ActorMembershipId = ctx.MembershipId, OccurredAtUtc = now,
            Reason = "CAPA created."
        }, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.created", "capa", row.CapaId, row.Reference, ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.created", row.CapaId,
            row.Reference, row.Status, row.ClassificationCode, ct);
        if (row.OwnerMembershipId.HasValue)
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId.Value,
                NotificationEvents.CapaAssigned, "capa", row.CapaId, row.CaseId, ctx.MembershipId, "created", ct, uow);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> CreateFromSourceAsync(
        MembershipContext ctx, CreateCapaFromSourceRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (settings is { Enabled: false })
            return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA management is disabled for this organization."));
        var sourceType = CapaSupport.BlankToNull(input.SourceType);
        if (sourceType is null || !CapaSourceTypes.IsKnown(sourceType) || !input.SourceId.HasValue)
            return Result<CapaDetailView>.Fail(Errors.Validation("A known source type and source id are required."));
        if (!CanAccessSourceType(ctx, sourceType)) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var candidate = await sourceResolver.ResolveAsync(ctx.OrgId, sourceType, input.SourceId.Value, ct);
        if (candidate is null) return Result<CapaDetailView>.Fail(Errors.NotFound("source-record", input.SourceId.Value.ToString()));
        if (ctx.BranchId.HasValue && candidate.BranchId.HasValue && ctx.BranchId != candidate.BranchId)
            return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var duplicate = await store.FindActiveCapaForSourceAsync(ctx.OrgId, candidate.SourceType, candidate.SourceId, null, ct);
        if (duplicate is not null)
            return Result<CapaDetailView>.Fail(Errors.Conflict($"Source record is already covered by active CAPA {duplicate.Reference} ({duplicate.Status})."));
        var classification = await ResolveClassificationAsync(ctx, null, input.ClassificationCode ?? ClassificationForCandidate(candidate), ct);
        if (classification is null)
            return Result<CapaDetailView>.Fail(Errors.Validation("No active classification matches this source; select a classification."));
        var title = CapaSupport.Trim(input.Title);
        if (title.Length is < 3 or > 200) title = Truncate(candidate.Title, 200);
        if (title.Length < 3) return Result<CapaDetailView>.Fail(Errors.Validation("CAPA title is required (3-200 characters)."));
        if (CapaSupport.NormalizePriorityOrNull(input.Priority) is null && !string.IsNullOrWhiteSpace(input.Priority))
            return Result<CapaDetailView>.Fail(Errors.Validation("Priority must be Low, Medium, High or Urgent."));
        var priority = CapaSupport.NormalizePriority(input.Priority, PriorityForCandidate(candidate, classification.DefaultPriority));
        var ownerId = input.OwnerMembershipId;
        if (ownerId.HasValue && (await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, ownerId, "CAPA owner", ct)).IsFailure)
            return Result<CapaDetailView>.Fail(Errors.Validation("CAPA owner must be an active member of this organization."));
        var managerId = input.ResponsibleManagerMembershipId;
        if (managerId.HasValue && (await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, managerId, "Responsible manager", ct)).IsFailure)
            return Result<CapaDetailView>.Fail(Errors.Validation("Responsible manager must be an active member of this organization."));
        if (input.TargetCompletionDate is { } target && target < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            return Result<CapaDetailView>.Fail(Errors.Validation("Target completion date cannot be in the past."));
        var now = clock.UtcNow;
        var row = new CapaRecord
        {
            CapaId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = candidate.CaseId, BranchId = candidate.BranchId ?? ctx.BranchId,
            Reference = await NewReferenceAsync(ctx.OrgId, now, ct), Title = title,
            ClassificationId = classification.ClassificationId, ClassificationCode = classification.Code,
            Status = CapaStatuses.Draft, Priority = priority,
            PriorityReason = $"Initiated from {candidate.SourceType} {candidate.Reference} classified as {priority}.",
            Severity = candidate.Severity, Visibility = CapaVisibilities.Internal,
            OwnerMembershipId = ownerId, ResponsibleManagerMembershipId = managerId,
            TargetCompletionDate = input.TargetCompletionDate, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddCapaAsync(row, ct);
        await store.AddSourceAsync(NewSourceRef(ctx.OrgId, row.CapaId, candidate, CapaSourceRelationships.Primary,
            CapaSupport.BlankToNull(input.Rationale) ?? "Primary source for CAPA initiation.", ctx.MembershipId, now), ct);
        var problem = CapaSupport.BlankToNull(input.ProblemSummary) ?? candidate.Summary;
        await store.AddProblemStatementAsync(new CapaProblemStatement
        {
            StatementId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = row.CapaId, Version = 1,
            WhatHappened = Truncate(problem.Length >= 5 ? problem : $"Source {candidate.Reference}: {candidate.Title}", 2000),
            ExpectedOutcome = "Conform to the approved quality requirement for this process or product.",
            ActualOutcome = Truncate(candidate.Summary, 1000),
            DetectedWhere = Truncate(candidate.Reference, 300),
            DetectedAtUtc = candidate.OccurredAtUtc ?? now,
            DetectionMethod = candidate.SourceType,
            ProductProcessInvolved = Truncate(candidate.Category ?? candidate.SourceType, 300),
            SupportingRecords = candidate.Reference, IsConfirmed = false,
            ImmediateImpact = Truncate(candidate.Severity is not null ? $"Initial severity recorded as {candidate.Severity}." : "Not yet assessed.", 1000),
            RecordedByMembershipId = ctx.MembershipId, RecordedAtUtc = now
        }, ct);
        await store.AddStatusHistoryAsync(new CapaStatusHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = row.CapaId, FromStatus = null,
            ToStatus = CapaStatuses.Draft, ActorMembershipId = ctx.MembershipId, OccurredAtUtc = now,
            Reason = $"Initiated from source {candidate.SourceType} {candidate.Reference}.",
            LinkedRecordType = "capa-source", LinkedRecordId = candidate.SourceId
        }, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.created-from-source", "capa", row.CapaId,
            $"{candidate.SourceType}:{candidate.Reference}", ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.created", row.CapaId,
            row.Reference, row.Status, candidate.SourceType, ct);

        // Explicit suggestion rules only; suggestions never merge records or declare a cause.
        try
        {
            var suggestions = (await sourceResolver.SuggestRelatedAsync(ctx.OrgId, candidate, ct))
                .Where(s => (!string.Equals(s.SourceType, candidate.SourceType, StringComparison.Ordinal)
                        || s.SourceId != candidate.SourceId)
                    && !(ctx.BranchId.HasValue && s.BranchId.HasValue && ctx.BranchId != s.BranchId)).Take(10).ToList();
            var added = 0;
            foreach (var suggestion in suggestions)
            {
                if (!CapaSourceTypes.IsKnown(suggestion.SourceType) || !CanAccessSourceType(ctx, suggestion.SourceType)) continue;
                if (await store.FindRelatedIncidentAsync(ctx.OrgId, row.CapaId, suggestion.SourceType, suggestion.SourceId, ct) is not null) continue;
                await store.AddRelatedIncidentAsync(new CapaRelatedIncident
                {
                    RelationId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = row.CapaId,
                    SourceType = suggestion.SourceType, SourceId = suggestion.SourceId,
                    SourceReference = suggestion.Reference, SourceTitle = suggestion.Title,
                    State = CapaRelatedIncidentStates.Suggested,
                    MatchedDimensionsJson = CapaSupport.Serialize(suggestion.Dimensions.Select(kv => $"{kv.Key}={kv.Value}").ToList()),
                    CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
                }, ct);
                added++;
            }
            if (added > 0)
            {
                await uow.SaveChangesAsync(ct);
                await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.related-incidents.suggested",
                    "capa", row.CapaId, $"{added} suggestions", ct);
                await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.related-incident-detected",
                    row.CapaId, row.Reference, row.Status, $"{added} suggestions", ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Suggestion generation is auxiliary; the CAPA initiation itself is committed.
        }
        if (row.OwnerMembershipId.HasValue)
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId.Value,
                NotificationEvents.CapaAssigned, "capa", row.CapaId, row.CaseId, ctx.MembershipId, "created", ct, uow);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> UpdateAsync(
        MembershipContext ctx, Guid capaId, UpdateCapaRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var updateBranchDenied = CapaSupport.BranchDenial(ctx, row);
        if (updateBranchDenied is not null) return Result<CapaDetailView>.Fail(updateBranchDenied);
        if (row.Status is CapaStatuses.Closed or CapaStatuses.Cancelled or CapaStatuses.Rejected)
            return Result<CapaDetailView>.Fail(Errors.Conflict("Closed, rejected or cancelled CAPAs cannot be edited."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA changed concurrently; refresh and retry."));
        if (input.Title is not null)
        {
            var title = CapaSupport.Trim(input.Title);
            if (title.Length is < 3 or > 200) return Result<CapaDetailView>.Fail(Errors.Validation("Title is required (3-200 characters)."));
            row.Title = title;
        }
        if (input.ClassificationId.HasValue || !string.IsNullOrWhiteSpace(input.ClassificationCode))
        {
            var classification = await ResolveClassificationAsync(ctx, input.ClassificationId, input.ClassificationCode, ct);
            if (classification is null) return Result<CapaDetailView>.Fail(Errors.Validation("Classification must be active in this organization."));
            row.ClassificationId = classification.ClassificationId; row.ClassificationCode = classification.Code;
        }
        if (input.Priority is not null)
        {
            var priority = CapaSupport.NormalizePriorityOrNull(input.Priority);
            if (priority is null) return Result<CapaDetailView>.Fail(Errors.Validation("Priority must be Low, Medium, High or Urgent."));
            if (priority != row.Priority && string.IsNullOrWhiteSpace(input.PriorityReason))
                return Result<CapaDetailView>.Fail(Errors.Validation("Changing priority requires a documented priority reason."));
            row.Priority = priority;
        }
        if (input.PriorityReason is not null)
        {
            var reason = CapaSupport.Trim(input.PriorityReason);
            if (reason.Length is < 3 or > 1000) return Result<CapaDetailView>.Fail(Errors.Validation("Priority reason is required (3-1000 characters)."));
            row.PriorityReason = reason;
        }
        if (input.Severity is not null) row.Severity = CapaSupport.BlankToNull(input.Severity);
        if (input.Visibility is not null)
        {
            var visibility = NormalizeVisibility(input.Visibility);
            if (visibility is null) return Result<CapaDetailView>.Fail(Errors.Validation("Visibility must be Internal or Restricted."));
            row.Visibility = visibility;
        }
        if (input.CaseId.HasValue)
        {
            var cases = await store.GetCaseNumbersAsync(ctx.OrgId, [input.CaseId.Value], ct);
            if (!cases.ContainsKey(input.CaseId.Value)) return Result<CapaDetailView>.Fail(Errors.Validation("Case does not belong to this organization."));
            row.CaseId = input.CaseId;
        }
        if (input.OwnerMembershipId.HasValue)
        {
            var owner = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.OwnerMembershipId, "CAPA owner", ct);
            if (owner.IsFailure) return Result<CapaDetailView>.Fail(owner.Error);
            row.OwnerMembershipId = owner.Value;
        }
        if (input.ResponsibleManagerMembershipId.HasValue)
        {
            var manager = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.ResponsibleManagerMembershipId, "Responsible manager", ct);
            if (manager.IsFailure) return Result<CapaDetailView>.Fail(manager.Error);
            row.ResponsibleManagerMembershipId = manager.Value;
        }
        if (input.DepartmentOrgUnitId.HasValue) row.DepartmentOrgUnitId = input.DepartmentOrgUnitId;
        if (input.WorkCenterId.HasValue) row.WorkCenterId = input.WorkCenterId;
        if (input.TargetCompletionDate.HasValue) row.TargetCompletionDate = input.TargetCompletionDate;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateCapaAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA changed concurrently; refresh and retry.")); }
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.updated", "capa", row.CapaId, null, ct);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> AssignAsync(
        MembershipContext ctx, Guid capaId, AssignCapaRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var assignBranchDenied = CapaSupport.BranchDenial(ctx, row);
        if (assignBranchDenied is not null) return Result<CapaDetailView>.Fail(assignBranchDenied);
        if (!CapaStatuses.IsOpen(row.Status)) return Result<CapaDetailView>.Fail(Errors.Conflict("Closed CAPAs cannot be reassigned."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA changed concurrently; refresh and retry."));
        var reason = CapaSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<CapaDetailView>.Fail(Errors.Validation("Assignment reason is required (3-1000 characters)."));
        if (!input.OwnerMembershipId.HasValue && !input.ResponsibleManagerMembershipId.HasValue && string.IsNullOrWhiteSpace(input.Priority))
            return Result<CapaDetailView>.Fail(Errors.Validation("Provide an owner, responsible manager or priority to assign."));
        var oldOwner = row.OwnerMembershipId;
        if (input.OwnerMembershipId.HasValue)
        {
            var owner = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.OwnerMembershipId, "CAPA owner", ct);
            if (owner.IsFailure) return Result<CapaDetailView>.Fail(owner.Error);
            row.OwnerMembershipId = owner.Value;
        }
        if (input.ResponsibleManagerMembershipId.HasValue)
        {
            var manager = await CapaSupport.EnsureActiveMemberAsync(store, ctx.OrgId, input.ResponsibleManagerMembershipId, "Responsible manager", ct);
            if (manager.IsFailure) return Result<CapaDetailView>.Fail(manager.Error);
            row.ResponsibleManagerMembershipId = manager.Value;
        }
        if (!string.IsNullOrWhiteSpace(input.Priority))
        {
            var priority = CapaSupport.NormalizePriorityOrNull(input.Priority);
            if (priority is null) return Result<CapaDetailView>.Fail(Errors.Validation("Priority must be Low, Medium, High or Urgent."));
            if (priority != row.Priority)
            {
                row.Priority = priority;
                row.PriorityReason = $"Re-prioritized on assignment: {reason}";
            }
        }
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateCapaAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.assigned", "capa", row.CapaId, reason, ct, reason: reason);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.assigned", row.CapaId,
            row.Reference, row.Status, "Owner or priority updated", ct);
        if (row.OwnerMembershipId.HasValue && row.OwnerMembershipId != oldOwner)
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId, row.OwnerMembershipId.Value,
                NotificationEvents.CapaAssigned, "capa", row.CapaId, row.CaseId, ctx.MembershipId, $"assign:{row.UpdatedAtUtc:O}", ct, uow);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> SubmitAsync(
        MembershipContext ctx, Guid capaId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var settings = await store.GetSettingsAsync(ctx.OrgId, ct);
        if (settings is { Enabled: false }) return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA management is disabled for this organization."));
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var submitBranchDenied = CapaSupport.BranchDenial(ctx, row);
        if (submitBranchDenied is not null) return Result<CapaDetailView>.Fail(submitBranchDenied);
        if (row.Status != CapaStatuses.Draft)
            return Result<CapaDetailView>.Fail(Errors.Conflict($"Only a draft CAPA can be submitted (current: {row.Status})."));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA changed concurrently; refresh and retry."));
        var sources = await store.ListSourcesAsync(ctx.OrgId, capaId, ct);
        if (sources.Count == 0) return Result<CapaDetailView>.Fail(Errors.Validation("Link at least one source or management record before submitting."));
        var statement = await store.GetLatestProblemStatementAsync(ctx.OrgId, capaId, ct);
        if (statement is null || string.IsNullOrWhiteSpace(statement.WhatHappened) || string.IsNullOrWhiteSpace(statement.ActualOutcome)
            || string.IsNullOrWhiteSpace(statement.ExpectedOutcome))
            return Result<CapaDetailView>.Fail(Errors.Validation("A structured problem statement is required before submission."));
        if (!row.OwnerMembershipId.HasValue)
            return Result<CapaDetailView>.Fail(Errors.Validation("Assign a CAPA owner before submission."));
        if (!row.TargetCompletionDate.HasValue)
            return Result<CapaDetailView>.Fail(Errors.Validation("Set a target completion date before submission."));
        var now = clock.UtcNow;
        row.ProblemStatementSubmittedAtUtc = now;
        await CapaSupport.TransitionAsync(store, row, CapaStatuses.Submitted, ctx.MembershipId, now,
            "CAPA submitted for initial review.", ct, "capa-problem-statement", statement.StatementId);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.submitted", "capa", row.CapaId, row.Reference, ct);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.submitted", row.CapaId, row.Reference, row.Status, null, ct);
        await CapaSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "capa.review",
            NotificationEvents.CapaSubmitted, "capa", row.CapaId, row.CaseId, ctx.MembershipId, "submitted", ct, uow);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> StartReviewAsync(
        MembershipContext ctx, Guid capaId, CapaDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.review")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var reviewBranchDenied = CapaSupport.BranchDenial(ctx, row);
        if (reviewBranchDenied is not null) return Result<CapaDetailView>.Fail(reviewBranchDenied);
        if (row.Status != CapaStatuses.Submitted)
            return Result<CapaDetailView>.Fail(Errors.Conflict($"Only a submitted CAPA can enter initial review (current: {row.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA changed concurrently; refresh and retry."));
        await CapaSupport.TransitionAsync(store, row, CapaStatuses.UnderInitialReview, ctx.MembershipId, clock.UtcNow,
            CapaSupport.BlankToNull(input.Reason) ?? "Initial review started.", ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.review.started", "capa", row.CapaId, null, ct);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> ApproveProblemStatementAsync(
        MembershipContext ctx, Guid capaId, CapaDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.review")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var problemBranchDenied = CapaSupport.BranchDenial(ctx, row);
        if (problemBranchDenied is not null) return Result<CapaDetailView>.Fail(problemBranchDenied);
        if (row.Status is CapaStatuses.Closed or CapaStatuses.Rejected or CapaStatuses.Cancelled or CapaStatuses.Draft)
            return Result<CapaDetailView>.Fail(Errors.Conflict("Problem statement cannot be approved in the current CAPA state."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CapaDetailView>.Fail(Errors.Conflict("CAPA changed concurrently; refresh and retry."));
        var statement = await store.GetLatestProblemStatementAsync(ctx.OrgId, capaId, ct);
        if (statement is null) return Result<CapaDetailView>.Fail(Errors.Conflict("No problem statement has been recorded."));
        if (ctx.MembershipId == statement.RecordedByMembershipId && !ctx.IsOwner)
            return Result<CapaDetailView>.Fail(Errors.Forbidden("Problem statement approval requires a reviewer other than its author."));
        row.ProblemStatementApprovedAtUtc = clock.UtcNow;
        row.ProblemStatementApprovedByMembershipId = ctx.MembershipId;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateCapaAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.problem-statement.approved", "capa", row.CapaId,
            $"statement={statement.StatementId};v{statement.Version}", ct);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> RejectAsync(
        MembershipContext ctx, Guid capaId, CapaDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.review")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var rejectBranchDenied = CapaSupport.BranchDenial(ctx, row);
        if (rejectBranchDenied is not null) return Result<CapaDetailView>.Fail(rejectBranchDenied);
        if (row.Status is not (CapaStatuses.Submitted or CapaStatuses.UnderInitialReview))
            return Result<CapaDetailView>.Fail(Errors.Conflict($"Only submitted or initial-review CAPAs can be rejected (current: {row.Status})."));
        var reason = CapaSupport.Trim(input.Reason ?? input.Note);
        if (reason.Length is < 3 or > 1000) return Result<CapaDetailView>.Fail(Errors.Validation("Rejection reason is required (3-1000 characters)."));
        await CapaSupport.TransitionAsync(store, row, CapaStatuses.Rejected, ctx.MembershipId, clock.UtcNow, reason, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.rejected", "capa", row.CapaId, reason, ct, reason: reason);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> CancelAsync(
        MembershipContext ctx, Guid capaId, CapaDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var cancelBranchDenied = CapaSupport.BranchDenial(ctx, row);
        if (cancelBranchDenied is not null) return Result<CapaDetailView>.Fail(cancelBranchDenied);
        if (!CapaStatuses.IsOpen(row.Status))
            return Result<CapaDetailView>.Fail(Errors.Conflict("The CAPA is already closed or cancelled."));
        var reason = CapaSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<CapaDetailView>.Fail(Errors.Validation("Cancellation reason is required (3-1000 characters)."));
        await CapaSupport.TransitionAsync(store, row, CapaStatuses.Cancelled, ctx.MembershipId, clock.UtcNow, reason, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.cancelled", "capa", row.CapaId, reason, ct, reason: reason);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<CapaDetailView>> ReopenAsync(
        MembershipContext ctx, Guid capaId, CapaReopenRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.reopen")) return Result<CapaDetailView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaDetailView>.Fail(writable.Error);
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaDetailView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var reopenBranchDenied = CapaSupport.BranchDenial(ctx, row);
        if (reopenBranchDenied is not null) return Result<CapaDetailView>.Fail(reopenBranchDenied);
        if (row.Status is not (CapaStatuses.Closed or CapaStatuses.Rejected or CapaStatuses.Cancelled))
            return Result<CapaDetailView>.Fail(Errors.Conflict($"Only closed, rejected or cancelled CAPAs can be reopened (current: {row.Status})."));
        var reason = CapaSupport.Trim(input.Reason);
        if (reason.Length is < 5 or > 2000) return Result<CapaDetailView>.Fail(Errors.Validation("Reopening reason is required (5-2000 characters)."));
        if (input.NewScope is { Length: > 2000 } || input.UpdatedActionRequirements is { Length: > 2000 })
            return Result<CapaDetailView>.Fail(Errors.Validation("Reopening detail fields are limited to 2000 characters."));
        var now = clock.UtcNow;
        var priorClosure = (await store.ListClosureDecisionsAsync(ctx.OrgId, capaId, ct))
            .Where(d => d.Decision == CapaClosureDecisionTypes.Approved).OrderByDescending(d => d.ReviewedAtUtc).FirstOrDefault();
        await store.AddReopeningAsync(new CapaReopeningRecord
        {
            ReopenId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            PriorClosureDecisionId = priorClosure?.DecisionId, Reason = reason,
            ActorMembershipId = ctx.MembershipId, ReopenedAtUtc = now,
            NewScope = CapaSupport.BlankToNull(input.NewScope),
            UpdatedActionRequirements = CapaSupport.BlankToNull(input.UpdatedActionRequirements)
        }, ct);
        row.ClosedAtUtc = null;
        row.ClosedByMembershipId = null;
        row.LastReopenedAtUtc = now;
        row.ReopenedCount += 1;
        await CapaSupport.TransitionAsync(store, row, CapaStatuses.Reopened, ctx.MembershipId, now, reason, ct,
            priorClosure is not null ? "capa-closure-decision" : null, priorClosure?.DecisionId);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.reopened", "capa", capaId, reason, ct, reason: reason);
        await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.reopened", capaId, row.Reference, row.Status, null, ct);
        await CapaSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
            [row.OwnerMembershipId ?? Guid.Empty, row.ResponsibleManagerMembershipId ?? Guid.Empty],
            NotificationEvents.CapaReopened, "capa", capaId, row.CaseId, ctx.MembershipId, $"reopen:{row.ReopenedCount}", ct, uow);
        return Result<CapaDetailView>.Ok(await ToDetailAsync(ctx.OrgId, row, ct));
    }

    // ---- Problem statement ----
    public async Task<Result<CapaProblemStatementView>> GetProblemStatementAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<CapaProblemStatementView>.Fail(Errors.Forbidden());
        var row = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (row is null) return Result<CapaProblemStatementView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, row);
        if (branchDenied is not null) return Result<CapaProblemStatementView>.Fail(branchDenied);
        var latest = await store.GetLatestProblemStatementAsync(ctx.OrgId, capaId, ct);
        if (latest is null) return Result<CapaProblemStatementView>.Fail(Errors.NotFound("capa-problem-statement", capaId.ToString()));
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [latest.RecordedByMembershipId], ct);
        return Result<CapaProblemStatementView>.Ok(ToProblemView(latest, names));
    }

    public async Task<Result<IReadOnlyList<CapaProblemStatementView>>> ListProblemStatementsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaProblemStatementView>>.Fail(Errors.Forbidden());
        var capaRow = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capaRow is null)
            return Result<IReadOnlyList<CapaProblemStatementView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capaRow);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaProblemStatementView>>.Fail(branchDenied);
        var rows = await store.ListProblemStatementsAsync(ctx.OrgId, capaId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.RecordedByMembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaProblemStatementView>>.Ok(rows.Select(r => ToProblemView(r, names)).ToList());
    }

    public async Task<Result<CapaProblemStatementView>> SaveProblemStatementAsync(
        MembershipContext ctx, Guid capaId, CapaProblemStatementInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaProblemStatementView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaProblemStatementView>.Fail(writable.Error);
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaProblemStatementView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaProblemStatementView>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result<CapaProblemStatementView>.Fail(Errors.Conflict("Closed CAPAs cannot be edited."));
        var what = CapaSupport.Trim(input.WhatHappened);
        var expected = CapaSupport.Trim(input.ExpectedOutcome);
        var actual = CapaSupport.Trim(input.ActualOutcome);
        var where = CapaSupport.Trim(input.DetectedWhere);
        var method = CapaSupport.Trim(input.DetectionMethod);
        var product = CapaSupport.Trim(input.ProductProcessInvolved);
        var impact = CapaSupport.Trim(input.ImmediateImpact);
        if (what.Length is < 5 or > 2000) return Result<CapaProblemStatementView>.Fail(Errors.Validation("What happened is required (5-2000 characters)."));
        if (expected.Length is < 3 or > 1000) return Result<CapaProblemStatementView>.Fail(Errors.Validation("Expected outcome is required (3-1000 characters)."));
        if (actual.Length is < 3 or > 1000) return Result<CapaProblemStatementView>.Fail(Errors.Validation("Actual outcome is required (3-1000 characters)."));
        if (where.Length is < 2 or > 300) return Result<CapaProblemStatementView>.Fail(Errors.Validation("Detection location is required (2-300 characters)."));
        if (method.Length is < 2 or > 200) return Result<CapaProblemStatementView>.Fail(Errors.Validation("Detection method is required (2-200 characters)."));
        if (product.Length is < 2 or > 300) return Result<CapaProblemStatementView>.Fail(Errors.Validation("Product or process involved is required (2-300 characters)."));
        if (impact.Length is < 2 or > 1000) return Result<CapaProblemStatementView>.Fail(Errors.Validation("Immediate impact description is required (2-1000 characters)."));
        if (input.SupportingRecords is { Length: > 1000 } || input.ConfirmationNotes is { Length: > 1000 })
            return Result<CapaProblemStatementView>.Fail(Errors.Validation("Supporting records and confirmation notes are limited to 1000 characters."));
        var existing = await store.ListProblemStatementsAsync(ctx.OrgId, capaId, ct);
        var now = clock.UtcNow;
        var row = new CapaProblemStatement
        {
            StatementId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            Version = existing.Count == 0 ? 1 : existing.Max(s => s.Version) + 1,
            WhatHappened = what, ExpectedOutcome = expected, ActualOutcome = actual,
            DetectedWhere = where, DetectedAtUtc = input.DetectedAtUtc, DetectionMethod = method,
            ProductProcessInvolved = product, SupportingRecords = CapaSupport.Trim(input.SupportingRecords),
            IsConfirmed = input.IsConfirmed ?? false, ConfirmationNotes = CapaSupport.BlankToNull(input.ConfirmationNotes),
            ImmediateImpact = impact, RecordedByMembershipId = ctx.MembershipId, RecordedAtUtc = now
        };
        await store.AddProblemStatementAsync(row, ct);
        capa.ProblemStatementSubmittedAtUtc = null;
        capa.ProblemStatementApprovedAtUtc = null;
        capa.ProblemStatementApprovedByMembershipId = null;
        capa.UpdatedAtUtc = now;
        await store.UpdateCapaAsync(capa, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.problem-statement.saved", "capa", capaId,
            $"statement={row.StatementId};v{row.Version}", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<CapaProblemStatementView>.Ok(ToProblemView(row, names));
    }

    // ---- Scope and impact ----
    public async Task<Result<IReadOnlyList<CapaScopeView>>> ListScopesAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaScopeView>>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaScopeView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaScopeView>>.Fail(branchDenied);
        var rows = await store.ListScopeAssessmentsAsync(ctx.OrgId, capaId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.RecordedByMembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaScopeView>>.Ok(rows.Select(r => ToScopeView(r, names)).ToList());
    }

    public async Task<Result<CapaScopeView>> SaveScopeAsync(
        MembershipContext ctx, Guid capaId, CapaScopeInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaScopeView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaScopeView>.Fail(writable.Error);
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaScopeView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaScopeView>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result<CapaScopeView>.Fail(Errors.Conflict("Closed CAPAs cannot be edited."));
        var scopeType = ScopeTypes.FirstOrDefault(t => string.Equals(t, input.ScopeType?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (scopeType is null) return Result<CapaScopeView>.Fail(Errors.Validation("Unknown scope type."));
        var description = CapaSupport.Trim(input.ScopeDescription);
        if (description.Length is < 5 or > 2000) return Result<CapaScopeView>.Fail(Errors.Validation("Scope description is required (5-2000 characters)."));
        var lists = new[] { input.KnownAffected, input.PotentiallyAffected, input.Inspected, input.Excluded };
        foreach (var list in lists)
            if (list is not null && (list.Count > 100 || list.Any(x => x is { Length: > 300 })))
                return Result<CapaScopeView>.Fail(Errors.Validation("Scope record lists allow at most 100 entries of 300 characters each."));
        if (input.ExclusionReasons is { Length: > 2000 } || input.RemainingUncertainties is { Length: > 2000 })
            return Result<CapaScopeView>.Fail(Errors.Validation("Scope notes are limited to 2000 characters."));
        var complete = input.Complete ?? false;
        if (complete && (input.KnownAffected is null || input.KnownAffected.Count == 0 || input.Excluded is null
            || string.IsNullOrWhiteSpace(input.ExclusionReasons) || string.IsNullOrWhiteSpace(input.RemainingUncertainties)))
            return Result<CapaScopeView>.Fail(Errors.Validation(
                "A completed scope requires known affected records, excluded records, exclusion reasons and remaining uncertainties."));
        var existing = await store.ListScopeAssessmentsAsync(ctx.OrgId, capaId, ct);
        var row = new CapaScopeAssessment
        {
            ScopeId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            Version = existing.Count == 0 ? 1 : existing.Max(s => s.Version) + 1, ScopeType = scopeType,
            ScopeDescription = description,
            KnownAffectedJson = CapaSupport.SerializeStringList(input.KnownAffected ?? []),
            PotentiallyAffectedJson = CapaSupport.SerializeStringList(input.PotentiallyAffected ?? []),
            InspectedJson = CapaSupport.SerializeStringList(input.Inspected ?? []),
            ExcludedJson = CapaSupport.SerializeStringList(input.Excluded ?? []),
            ExclusionReasons = CapaSupport.Trim(input.ExclusionReasons),
            RemainingUncertainties = CapaSupport.Trim(input.RemainingUncertainties),
            Status = complete ? "Completed" : "Draft", RecordedByMembershipId = ctx.MembershipId, RecordedAtUtc = clock.UtcNow
        };
        await store.AddScopeAssessmentAsync(row, ct);
        capa.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateCapaAsync(capa, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.scope.saved", "capa", capaId,
            $"scope={row.ScopeId};v{row.Version};{row.Status}", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<CapaScopeView>.Ok(ToScopeView(row, names));
    }

    public async Task<Result<IReadOnlyList<CapaImpactView>>> ListImpactsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaImpactView>>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaImpactView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaImpactView>>.Fail(branchDenied);
        var rows = await store.ListImpactsAsync(ctx.OrgId, capaId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.RecordedByMembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaImpactView>>.Ok(rows.Select(r => ToImpactView(r, names)).ToList());
    }

    public async Task<Result<CapaImpactView>> AddImpactAsync(
        MembershipContext ctx, Guid capaId, CapaImpactInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaImpactView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaImpactView>.Fail(writable.Error);
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaImpactView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaImpactView>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result<CapaImpactView>.Fail(Errors.Conflict("Closed CAPAs cannot be edited."));
        string[] values = [input.AffectedProducts ?? "", input.ProductionDelays ?? "", input.Rework ?? "",
            input.Scrap ?? "", input.AdditionalInspection ?? "", input.DeliveryDelays ?? "", input.MaterialWaste ?? "",
            input.EquipmentDowntime ?? "", input.CustomerDissatisfaction ?? "", input.OperationalDisruption ?? "",
            input.OtherImpacts ?? "", input.Notes ?? ""];
        if (values.Any(v => v.Length > 2000)) return Result<CapaImpactView>.Fail(Errors.Validation("Impact fields are limited to 2000 characters."));
        if (input.AdditionalCostAmount is < 0) return Result<CapaImpactView>.Fail(Errors.Validation("Additional cost cannot be negative."));
        string? currency = CapaSupport.BlankToNull(input.AdditionalCostCurrency)?.ToUpperInvariant();
        if (input.AdditionalCostAmount.HasValue)
        {
            if (currency is null || currency.Length != 3 || !currency.All(char.IsLetter))
                return Result<CapaImpactView>.Fail(Errors.Validation("Additional cost requires a 3-letter currency code."));
        }
        if (!input.AdditionalCostAmount.HasValue && currency is not null)
            return Result<CapaImpactView>.Fail(Errors.Validation("Currency requires an explicit additional cost amount."));
        var existing = await store.ListImpactsAsync(ctx.OrgId, capaId, ct);
        var row = new CapaImpactAssessment
        {
            ImpactId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
            Version = existing.Count == 0 ? 1 : existing.Max(i => i.Version) + 1,
            AffectedProducts = CapaSupport.Trim(input.AffectedProducts), ProductionDelays = CapaSupport.Trim(input.ProductionDelays),
            Rework = CapaSupport.Trim(input.Rework), Scrap = CapaSupport.Trim(input.Scrap),
            AdditionalInspection = CapaSupport.Trim(input.AdditionalInspection), DeliveryDelays = CapaSupport.Trim(input.DeliveryDelays),
            MaterialWaste = CapaSupport.Trim(input.MaterialWaste), EquipmentDowntime = CapaSupport.Trim(input.EquipmentDowntime),
            CustomerDissatisfaction = CapaSupport.Trim(input.CustomerDissatisfaction),
            OperationalDisruption = CapaSupport.Trim(input.OperationalDisruption),
            AdditionalCostAmount = input.AdditionalCostAmount, AdditionalCostCurrency = currency,
            OtherImpacts = CapaSupport.Trim(input.OtherImpacts), Notes = CapaSupport.Trim(input.Notes),
            RecordedByMembershipId = ctx.MembershipId, RecordedAtUtc = clock.UtcNow
        };
        await store.AddImpactAssessmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.impact.saved", "capa", capaId, $"impact={row.ImpactId};v{row.Version}", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<CapaImpactView>.Ok(ToImpactView(row, names));
    }

    // ---- Sources ----
    public async Task<Result<IReadOnlyList<CapaSourceReferenceView>>> ListSourcesAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaSourceReferenceView>>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaSourceReferenceView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaSourceReferenceView>>.Fail(branchDenied);
        var rows = await store.ListSourcesAsync(ctx.OrgId, capaId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.LinkedByMembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaSourceReferenceView>>.Ok(rows.Select(r => ToSourceView(r, names)).ToList());
    }

    public async Task<Result<CapaSourceReferenceView>> AddSourceAsync(
        MembershipContext ctx, Guid capaId, CapaSourceInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaSourceReferenceView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaSourceReferenceView>.Fail(writable.Error);
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<CapaSourceReferenceView>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaSourceReferenceView>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result<CapaSourceReferenceView>.Fail(Errors.Conflict("Closed CAPAs cannot gain source links."));
        var relationship = CapaSourceRelationships.All.FirstOrDefault(r => string.Equals(r, input.Relationship ?? CapaSourceRelationships.Related, StringComparison.OrdinalIgnoreCase));
        if (relationship is null) return Result<CapaSourceReferenceView>.Fail(Errors.Validation("Relationship must be Primary or Related."));
        var existing = await store.ListSourcesAsync(ctx.OrgId, capaId, ct);
        if (relationship == CapaSourceRelationships.Primary && existing.Any(s => s.Relationship == CapaSourceRelationships.Primary))
            return Result<CapaSourceReferenceView>.Fail(Errors.Conflict("This CAPA already has a primary source; link additional evidence as Related."));
        if (existing.Count == 0) relationship = CapaSourceRelationships.Primary;
        var rationale = CapaSupport.Trim(input.Rationale);
        if (rationale.Length is < 3 or > 1000) return Result<CapaSourceReferenceView>.Fail(Errors.Validation("Source rationale is required (3-1000 characters)."));
        var type = CapaSupport.BlankToNull(input.SourceType);
        if (type is null) return Result<CapaSourceReferenceView>.Fail(Errors.Validation("Source type is required."));
        if (!CapaSourceTypes.IsKnown(type)) return Result<CapaSourceReferenceView>.Fail(Errors.Validation("Unknown source type."));
        if (!CanAccessSourceType(ctx, type)) return Result<CapaSourceReferenceView>.Fail(Errors.Forbidden());
        CapaSourceCandidate candidate;
        if (type == CapaSourceTypes.Management)
        {
            var reference = CapaSupport.BlankToNull(input.ManualReference);
            var title = CapaSupport.BlankToNull(input.ManualTitle);
            if (reference is null || title is null)
                return Result<CapaSourceReferenceView>.Fail(Errors.Validation("Management source requires reference and title."));
            candidate = new CapaSourceCandidate(type, Guid.Empty, Truncate(reference, 120), Truncate(title, 200),
                Truncate(CapaSupport.BlankToNull(input.ManualSummary) ?? title, 2000),
                Guid.TryParse(input.CaseId, out var manualCase) ? manualCase : capa.CaseId, capa.BranchId,
                input.Category, input.Severity, clock.UtcNow, new Dictionary<string, string> { ["source"] = "management" }, "{}");
        }
        else
        {
            if (!input.SourceId.HasValue || input.SourceId.Value == Guid.Empty)
                return Result<CapaSourceReferenceView>.Fail(Errors.Validation("Source id is required for this source type."));
            var resolved = await sourceResolver.ResolveAsync(ctx.OrgId, type, input.SourceId.Value, ct);
            if (resolved is null) return Result<CapaSourceReferenceView>.Fail(Errors.NotFound("source-record", input.SourceId.Value.ToString()));
            if (ctx.BranchId.HasValue && resolved.BranchId.HasValue && ctx.BranchId != resolved.BranchId)
                return Result<CapaSourceReferenceView>.Fail(Errors.Forbidden());
            candidate = resolved;
            var duplicate = await store.FindActiveCapaForSourceAsync(ctx.OrgId, candidate.SourceType, candidate.SourceId, capaId, ct);
            if (duplicate is not null)
                return Result<CapaSourceReferenceView>.Fail(Errors.Conflict($"Source record is already covered by active CAPA {duplicate.Reference}."));
            if (existing.Any(s => s.SourceType == type && s.SourceId == candidate.SourceId))
                return Result<CapaSourceReferenceView>.Fail(Errors.Conflict("Source record is already linked to this CAPA."));
        }
        var row = NewSourceRef(ctx.OrgId, capaId, candidate, relationship, rationale, ctx.MembershipId, clock.UtcNow);
        await store.AddSourceAsync(row, ct);
        if (!capa.CaseId.HasValue && candidate.CaseId.HasValue)
        {
            capa.CaseId = candidate.CaseId; capa.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateCapaAsync(capa, ct);
        }
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.source.linked", "capa", capaId,
            $"{row.SourceType}:{row.SourceReference}", ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<CapaSourceReferenceView>.Ok(ToSourceView(row, names));
    }

    public async Task<Result> RemoveSourceAsync(
        MembershipContext ctx, Guid capaId, Guid sourceRefId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result.Fail(Errors.Conflict("Closed CAPAs cannot remove source links."));
        var row = await store.GetSourceAsync(ctx.OrgId, capaId, sourceRefId, ct);
        if (row is null) return Result.Fail(Errors.NotFound("capa-source", sourceRefId.ToString()));
        if (row.Relationship == CapaSourceRelationships.Primary
            && (await store.ListSourcesAsync(ctx.OrgId, capaId, ct)).Count <= 1)
            return Result.Fail(Errors.Conflict("The primary source cannot be removed when it is the only source; add another source first."));
        await store.RemoveSourceAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.source.removed", "capa", capaId,
            $"{row.SourceType}:{row.SourceReference}", ct);
        return Result.Ok();
    }

    // ---- Related incidents / recurrence confirmation ----
    public async Task<Result<IReadOnlyList<CapaRelatedIncidentView>>> ListRelatedIncidentsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaRelatedIncidentView>>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaRelatedIncidentView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaRelatedIncidentView>>.Fail(branchDenied);
        return Result<IReadOnlyList<CapaRelatedIncidentView>>.Ok(await RelatedViewsAsync(ctx.OrgId, capaId, ct));
    }

    public async Task<Result<IReadOnlyList<CapaRelatedIncidentView>>> RefreshRelatedIncidentsAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<IReadOnlyList<CapaRelatedIncidentView>>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<IReadOnlyList<CapaRelatedIncidentView>>.Fail(writable.Error);
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaRelatedIncidentView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaRelatedIncidentView>>.Fail(branchDenied);
        if (!CapaStatuses.IsOpen(capa.Status)) return Result<IReadOnlyList<CapaRelatedIncidentView>>.Fail(Errors.Conflict("Closed CAPAs cannot refresh suggestions."));
        var sources = (await store.ListSourcesAsync(ctx.OrgId, capaId, ct)).Where(s => s.SourceId.HasValue && s.SourceId != Guid.Empty).ToList();
        var added = 0;
        foreach (var source in sources.Take(5))
        {
            if (!CanAccessSourceType(ctx, source.SourceType)) continue;
            var primary = await sourceResolver.ResolveAsync(ctx.OrgId, source.SourceType, source.SourceId!.Value, ct);
            if (primary is null) continue;
            foreach (var suggestion in (await sourceResolver.SuggestRelatedAsync(ctx.OrgId, primary, ct)).Take(10))
            {
                if (suggestion.SourceType == source.SourceType && suggestion.SourceId == source.SourceId) continue;
                if (ctx.BranchId.HasValue && suggestion.BranchId.HasValue && ctx.BranchId != suggestion.BranchId) continue;
                if (!CapaSourceTypes.IsKnown(suggestion.SourceType) || !CanAccessSourceType(ctx, suggestion.SourceType)) continue;
                if (await store.FindRelatedIncidentAsync(ctx.OrgId, capaId, suggestion.SourceType, suggestion.SourceId, ct) is not null) continue;
                await store.AddRelatedIncidentAsync(new CapaRelatedIncident
                {
                    RelationId = Guid.NewGuid(), OrgId = ctx.OrgId, CapaId = capaId,
                    SourceType = suggestion.SourceType, SourceId = suggestion.SourceId,
                    SourceReference = suggestion.Reference, SourceTitle = suggestion.Title,
                    State = CapaRelatedIncidentStates.Suggested,
                    MatchedDimensionsJson = CapaSupport.Serialize(suggestion.Dimensions.Select(kv => $"{kv.Key}={kv.Value}").ToList()),
                    CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
                }, ct);
                added++;
            }
        }
        if (added > 0)
        {
            await uow.SaveChangesAsync(ct);
            await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.related-incidents.refreshed", "capa", capaId, $"{added} suggestions", ct);
            await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.related-incident-detected",
                capaId, capa.Reference, capa.Status, $"{added} suggestions", ct);
        }
        return Result<IReadOnlyList<CapaRelatedIncidentView>>.Ok(await RelatedViewsAsync(ctx.OrgId, capaId, ct));
    }

    public async Task<Result<CapaRelatedIncidentView>> ReviewRelatedIncidentAsync(
        MembershipContext ctx, Guid relationId, CapaRelatedIncidentReviewRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.manage")) return Result<CapaRelatedIncidentView>.Fail(Errors.Forbidden());
        var writable = await CapaSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CapaRelatedIncidentView>.Fail(writable.Error);
        var row = await store.GetRelatedIncidentAsync(ctx.OrgId, relationId, ct);
        if (row is null) return Result<CapaRelatedIncidentView>.Fail(Errors.NotFound("capa-related-incident", relationId.ToString()));
        var capa = await store.GetCapaAsync(ctx.OrgId, row.CapaId, ct);
        if (capa is null) return Result<CapaRelatedIncidentView>.Fail(Errors.NotFound("capa", row.CapaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<CapaRelatedIncidentView>.Fail(branchDenied);
        var state = CapaRelatedIncidentStates.All.FirstOrDefault(s => string.Equals(s, input.State?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (state is null || state == CapaRelatedIncidentStates.Suggested)
            return Result<CapaRelatedIncidentView>.Fail(Errors.Validation("Review must confirm related, recurrence, shared root cause, or reject."));
        var rationale = CapaSupport.Trim(input.Rationale);
        if (rationale.Length is < 3 or > 1000) return Result<CapaRelatedIncidentView>.Fail(Errors.Validation("Review rationale is required (3-1000 characters)."));
        row.State = state; row.Rationale = rationale; row.ReviewedByMembershipId = ctx.MembershipId;
        row.ReviewedAtUtc = clock.UtcNow;
        await store.UpdateRelatedIncidentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CapaSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "capa.related-incident.reviewed", "capa", row.CapaId,
            $"{row.SourceType}:{row.SourceReference}:{state}", ct, reason: rationale);
        if (state is CapaRelatedIncidentStates.ConfirmedRecurrence or CapaRelatedIncidentStates.ConfirmedSharedRootCause)
        {
            await CapaSupport.PublishEventAsync(outbox, ctx.OrgId, ctx.MembershipId, "capa.recurrence.confirmed",
                row.CapaId, capa.Reference, capa.Status, state, ct);
            await CapaSupport.NotifyMembershipAsync(notifications, memberships, ctx.OrgId,
                capa.OwnerMembershipId ?? Guid.Empty, NotificationEvents.CapaRelatedIncidentDetected,
                "capa", row.CapaId, capa.CaseId, ctx.MembershipId, $"relation:{row.RelationId}:{state}", ct, uow);
        }
        var names = await store.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<CapaRelatedIncidentView>.Ok(ToRelatedView(row, names));
    }

    public async Task<Result<IReadOnlyList<CapaStatusHistoryView>>> GetHistoryAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaStatusHistoryView>>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaStatusHistoryView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaStatusHistoryView>>.Fail(branchDenied);
        var rows = await store.ListStatusHistoryAsync(ctx.OrgId, capaId, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.ActorMembershipId).ToList(), ct);
        return Result<IReadOnlyList<CapaStatusHistoryView>>.Ok(rows.Select(r => new CapaStatusHistoryView(
            r.HistoryId, r.FromStatus, r.ToStatus, r.ActorMembershipId, names.GetValueOrDefault(r.ActorMembershipId),
            r.OccurredAtUtc, r.Reason, r.LinkedRecordType, r.LinkedRecordId, r.MetadataJson)).ToList());
    }

    public async Task<Result<IReadOnlyList<CapaCollaborationLinkView>>> ListCollaborationLinksAsync(
        MembershipContext ctx, Guid capaId, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.read")) return Result<IReadOnlyList<CapaCollaborationLinkView>>.Fail(Errors.Forbidden());
        var capa = await store.GetCapaAsync(ctx.OrgId, capaId, ct);
        if (capa is null) return Result<IReadOnlyList<CapaCollaborationLinkView>>.Fail(Errors.NotFound("capa", capaId.ToString()));
        var branchDenied = CapaSupport.BranchDenial(ctx, capa);
        if (branchDenied is not null) return Result<IReadOnlyList<CapaCollaborationLinkView>>.Fail(branchDenied);
        var rows = await store.ListCollaborationLinksAsync(ctx.OrgId, capaId, ct);
        return Result<IReadOnlyList<CapaCollaborationLinkView>>.Ok(rows.Select(r => new CapaCollaborationLinkView(
            r.LinkId, r.CapaId, r.CaseId, r.ConversationId, r.CreatedByMembershipId, r.CreatedAtUtc)).ToList());
    }

    // ---- Helpers / mapping ----
    private async Task<CapaClassification?> ResolveClassificationAsync(
        MembershipContext ctx, Guid? id, string? code, CancellationToken ct)
    {
        CapaClassification? classification = null;
        if (id.HasValue) classification = await store.GetClassificationAsync(ctx.OrgId, id.Value, ct);
        else if (!string.IsNullOrWhiteSpace(code)) classification = await store.GetClassificationByCodeAsync(ctx.OrgId, code.Trim(), ct);
        if (classification is null)
        {
            var rows = await store.ListClassificationsAsync(ctx.OrgId, false, ct);
            if (rows.Count == 0)
            {
                // Materialize default catalog once for an authorized initializer.
                var now = clock.UtcNow;
                foreach (var d in CapaDefaults.Classifications)
                {
                    var row = new CapaClassification
                    {
                        ClassificationId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = d.Code, Name = d.Name,
                        Description = d.Description, DefaultPriority = d.DefaultPriority, IsActive = true,
                        SortOrder = d.SortOrder, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
                    };
                    await store.AddClassificationAsync(row, ct);
                    rows.Add(row);
                }
                await uow.SaveChangesAsync(ct);
                classification = rows.FirstOrDefault(r => id.HasValue ? r.ClassificationId == id.Value
                    : string.Equals(r.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));
            }
        }
        return classification is { IsActive: true } ? classification : null;
    }

    private static string ClassificationForCandidate(CapaSourceCandidate c)
    {
        var category = c.Category ?? string.Empty;
        if (c.SourceType is CapaSourceTypes.QualityPlanNonconformance or CapaSourceTypes.LegacyNonconformance)
        {
            if (category.Contains("Material", StringComparison.OrdinalIgnoreCase)) return "MaterialQuality";
            if (category.Contains("Equipment", StringComparison.OrdinalIgnoreCase)) return "EquipmentReliability";
            if (category.Contains("Design", StringComparison.OrdinalIgnoreCase)) return "PrescriptionDesign";
            if (category.Contains("Inspection", StringComparison.OrdinalIgnoreCase)) return "MeasurementInspection";
            return "ProductQuality";
        }
        if (c.SourceType == CapaSourceTypes.EquipmentIncident) return "EquipmentReliability";
        if (c.SourceType == CapaSourceTypes.ProductionTask) return "ProductionProcess";
        if (c.SourceType == CapaSourceTypes.CaseFeedback) return "DeliveryPackaging";
        if (c.SourceType == CapaSourceTypes.InternalReview) return "Documentation";
        return "Other";
    }

    private static string PriorityForCandidate(CapaSourceCandidate c, string? fallback)
    {
        if (string.Equals(c.Severity, "Critical", StringComparison.OrdinalIgnoreCase)) return CapaPriorities.Urgent;
        if (string.Equals(c.Severity, "High", StringComparison.OrdinalIgnoreCase) || string.Equals(c.Severity, "Major", StringComparison.OrdinalIgnoreCase))
            return CapaPriorities.High;
        return fallback ?? CapaPriorities.Medium;
    }

    private async Task<string> NewReferenceAsync(Guid orgId, DateTimeOffset now, CancellationToken ct)
    {
        for (var i = 0; i < 8; i++)
        {
            var token = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
            var reference = $"CAPA-{now.UtcDateTime:yyyy}-{token}";
            if (await store.GetCapaByReferenceAsync(orgId, reference, ct) is null) return reference;
        }
        return $"CAPA-{now.UtcDateTime:yyyy}-{Guid.NewGuid():N}"[..22].ToUpperInvariant();
    }

    private static CapaSourceReference NewSourceRef(
        Guid orgId, Guid capaId, CapaSourceCandidate candidate, string relationship,
        string rationale, Guid actorMembershipId, DateTimeOffset now) => new()
    {
        SourceRefId = Guid.NewGuid(), OrgId = orgId, CapaId = capaId, SourceType = candidate.SourceType,
        SourceId = candidate.SourceId == Guid.Empty ? null : candidate.SourceId,
        SourceReference = candidate.Reference, SourceTitle = candidate.Title,
        SourceSnapshotJson = candidate.SnapshotJson, Relationship = relationship,
        Rationale = rationale, LinkedByMembershipId = actorMembershipId, LinkedAtUtc = now
    };

    private static string? NormalizeVisibility(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return CapaVisibilities.Internal;
        return CapaVisibilities.All.FirstOrDefault(v => string.Equals(v, value.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    private async Task<CapaDetailView> ToDetailAsync(Guid orgId, CapaRecord row, CancellationToken ct)
    {
        var names = await store.GetMemberNamesAsync(orgId, new List<Guid> { row.OwnerMembershipId ?? Guid.Empty,
            row.ResponsibleManagerMembershipId ?? Guid.Empty, row.CreatedByMembershipId }, ct);
        var cases = row.CaseId.HasValue ? await store.GetCaseNumbersAsync(orgId, [row.CaseId.Value], ct) : new Dictionary<Guid, string>();
        var classification = await store.GetClassificationAsync(orgId, row.ClassificationId, ct);
        var sources = await store.ListSourcesAsync(orgId, row.CapaId, ct);
        var containments = await store.ListContainmentsAsync(orgId, row.CapaId, ct);
        var evidence = await store.ListEvidenceAsync(orgId, row.CapaId, null, null, ct);
        var findings = await store.ListFindingsAsync(orgId, row.CapaId, ct);
        var rootCauses = await store.ListRootCausesAsync(orgId, row.CapaId, ct);
        var actions = await store.ListActionsAsync(orgId, row.CapaId, null, ct);
        var plans = await store.ListEffectivenessPlansAsync(orgId, row.CapaId, ct);
        var checks = await store.ListEffectivenessChecksAsync(orgId, row.CapaId, ct);
        var related = await store.ListRelatedIncidentsAsync(orgId, row.CapaId, ct);
        var history = await store.ListStatusHistoryAsync(orgId, row.CapaId, ct);
        return new CapaDetailView(
            row.CapaId, row.Reference, row.Title, row.CaseId,
            row.CaseId.HasValue ? cases.GetValueOrDefault(row.CaseId.Value) : null,
            row.BranchId, row.ClassificationId, row.ClassificationCode, classification?.Name ?? row.ClassificationCode,
            row.Status, row.Priority, row.PriorityReason, row.Severity, row.Visibility,
            row.DepartmentOrgUnitId, row.WorkCenterId,
            row.OwnerMembershipId.HasValue ? names.GetValueOrDefault(row.OwnerMembershipId.Value) : null,
            row.ResponsibleManagerMembershipId.HasValue ? names.GetValueOrDefault(row.ResponsibleManagerMembershipId.Value) : null,
            row.OwnerMembershipId, row.ResponsibleManagerMembershipId, row.TargetCompletionDate,
            row.InitialRiskCategory, row.CurrentRiskCategory, row.ResidualRiskCategory,
            row.ProblemStatementSubmittedAtUtc.HasValue, row.ProblemStatementApprovedAtUtc.HasValue,
            row.ProblemStatementApprovedAtUtc, row.ClosedAtUtc, row.LastReopenedAtUtc, row.ReopenedCount,
            sources.Count, containments.Count, evidence.Count, findings.Count, rootCauses.Count, actions.Count,
            actions.Count(a => a.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)),
            plans.Count, checks.Count, related.Count, history.Count, row.CreatedByMembershipId,
            names.GetValueOrDefault(row.CreatedByMembershipId), row.CreatedAtUtc, row.UpdatedAtUtc,
            RowVersionCodec.ToToken(row.RowVersion) ?? string.Empty);
    }

    private static CapaListItemView ToListItem(
        CapaRecord r, IReadOnlyDictionary<Guid, string> names, IReadOnlyDictionary<Guid, string> cases,
        CapaSourceReference? source, IReadOnlyList<CapaAction> actions, DateOnly today)
    {
        var openActions = actions.Count(a => a.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected));
        var overdueActions = actions.Count(a => a.DueDate.HasValue && a.DueDate < today
            && a.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected));
        var isOverdue = r.TargetCompletionDate.HasValue && r.TargetCompletionDate < today && CapaStatuses.IsOpen(r.Status);
        return new CapaListItemView(r.CapaId, r.Reference, r.Title, r.CaseId,
            r.CaseId.HasValue ? cases.GetValueOrDefault(r.CaseId.Value) : null, r.ClassificationCode,
            r.ClassificationCode, r.Status, r.Priority, r.Severity, r.InitialRiskCategory ?? r.CurrentRiskCategory,
            r.ResidualRiskCategory, r.OwnerMembershipId,
            r.OwnerMembershipId.HasValue ? names.GetValueOrDefault(r.OwnerMembershipId.Value) : null,
            source?.SourceReference, source?.SourceType, r.TargetCompletionDate, isOverdue,
            r.CreatedAtUtc, r.UpdatedAtUtc, openActions, overdueActions, RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty);
    }

    private async Task<IReadOnlyList<CapaRelatedIncidentView>> RelatedViewsAsync(Guid orgId, Guid capaId, CancellationToken ct)
    {
        var rows = await store.ListRelatedIncidentsAsync(orgId, capaId, ct);
        var names = await store.GetMemberNamesAsync(orgId, rows.Where(r => r.ReviewedByMembershipId.HasValue)
            .Select(r => r.ReviewedByMembershipId!.Value).ToList(), ct);
        return rows.Select(r => ToRelatedView(r, names)).ToList();
    }

    private static CapaRelatedIncidentView ToRelatedView(CapaRelatedIncident r, IReadOnlyDictionary<Guid, string> names) => new(
        r.RelationId, r.CapaId, r.SourceType, r.SourceId, r.SourceReference, r.SourceTitle, r.State,
        CapaSupport.ParseStringList(r.MatchedDimensionsJson), r.Rationale, r.ReviewedByMembershipId,
        r.ReviewedByMembershipId.HasValue ? names.GetValueOrDefault(r.ReviewedByMembershipId.Value) : null,
        r.ReviewedAtUtc, r.CreatedAtUtc);

    private static CapaSourceReferenceView ToSourceView(CapaSourceReference r, IReadOnlyDictionary<Guid, string> names) => new(
        r.SourceRefId, r.SourceType, r.SourceId, r.SourceReference, r.SourceTitle, r.Relationship,
        r.Rationale, r.SourceSnapshotJson, r.LinkedByMembershipId, names.GetValueOrDefault(r.LinkedByMembershipId), r.LinkedAtUtc);

    private static CapaProblemStatementView ToProblemView(CapaProblemStatement s, IReadOnlyDictionary<Guid, string> names) => new(
        s.StatementId, s.CapaId, s.Version, s.WhatHappened, s.ExpectedOutcome, s.ActualOutcome,
        s.DetectedWhere, s.DetectedAtUtc, s.DetectionMethod, s.ProductProcessInvolved, s.SupportingRecords,
        s.IsConfirmed, s.ConfirmationNotes, s.ImmediateImpact, s.RecordedByMembershipId,
        names.GetValueOrDefault(s.RecordedByMembershipId), s.RecordedAtUtc);

    private static CapaScopeView ToScopeView(CapaScopeAssessment s, IReadOnlyDictionary<Guid, string> names) => new(
        s.ScopeId, s.CapaId, s.Version, s.ScopeType, s.ScopeDescription,
        CapaSupport.ParseStringList(s.KnownAffectedJson), CapaSupport.ParseStringList(s.PotentiallyAffectedJson),
        CapaSupport.ParseStringList(s.InspectedJson), CapaSupport.ParseStringList(s.ExcludedJson),
        s.ExclusionReasons, s.RemainingUncertainties, s.Status, s.RecordedByMembershipId,
        names.GetValueOrDefault(s.RecordedByMembershipId), s.RecordedAtUtc);

    private static CapaImpactView ToImpactView(CapaImpactAssessment i, IReadOnlyDictionary<Guid, string> names) => new(
        i.ImpactId, i.CapaId, i.Version, i.AffectedProducts, i.ProductionDelays, i.Rework, i.Scrap,
        i.AdditionalInspection, i.DeliveryDelays, i.MaterialWaste, i.EquipmentDowntime,
        i.CustomerDissatisfaction, i.OperationalDisruption, i.AdditionalCostAmount,
        i.AdditionalCostCurrency, i.OtherImpacts, i.Notes, i.RecordedByMembershipId,
        names.GetValueOrDefault(i.RecordedByMembershipId), i.RecordedAtUtc);
}
