// Module 04: read-only Case 360 queries over existing module tables. This store
// never writes or owns business rows; it only projects bounded read models.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Collaboration;
using DentalLab.Domain.Dispatch;
using DentalLab.Domain.Files;
using DentalLab.Domain.Finance;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Prescriptions;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Cases;

public sealed class CaseWorkspaceStore(OperationsDbContext db) : ICaseWorkspaceStore
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetMemberNamesAsync(
        Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default)
    {
        if (membershipIds.Count == 0) return new Dictionary<Guid, string>();
        var ids = membershipIds.Distinct().ToList();
        var rows = await (
            from m in db.Memberships.AsNoTracking()
            join u in db.Users.AsNoTracking() on m.UserId equals u.Id
            where m.OrgId == orgId && ids.Contains(m.MembershipId)
            select new { m.MembershipId, u.DisplayName, u.UserName, u.Email }).ToListAsync(ct);
        return rows.ToDictionary(
            r => r.MembershipId,
            r => !string.IsNullOrWhiteSpace(r.DisplayName) ? r.DisplayName
                : !string.IsNullOrWhiteSpace(r.UserName) ? r.UserName!
                : !string.IsNullOrWhiteSpace(r.Email) ? r.Email!
                : r.MembershipId.ToString("N")[..8]);
    }

    public async Task<string?> GetBranchNameAsync(Guid orgId, Guid? branchId, CancellationToken ct = default)
    {
        if (branchId is null) return null;
        return await db.Branches.AsNoTracking()
            .Where(b => b.OrgId == orgId && b.BranchId == branchId.Value)
            .Select(b => b.Name).FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetLineCategoriesAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var rows = await (
            from l in db.CaseLines.AsNoTracking()
            join c in db.CatalogItems.AsNoTracking() on l.CatalogItemId equals c.ItemId
            where l.OrgId == orgId && l.CaseId == caseId && c.OrgId == orgId
                && l.Status == CaseLineStatus.Active
            select c.Category).Distinct().ToListAsync(ct);
        return rows.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<IReadOnlyList<CaseWorkspaceFileRow>> GetFilesAsync(
        Guid orgId, Guid caseId, bool portalOnly, CancellationToken ct = default)
    {
        var query =
            from l in db.CaseAssetLinks.AsNoTracking()
            join a in db.DigitalAssets.AsNoTracking() on l.AssetId equals a.AssetId
            where l.OrgId == orgId && l.CaseId == caseId && a.OrgId == orgId && !a.IsDeleted
            select new { Link = l, Asset = a };
        if (portalOnly) query = query.Where(x => x.Link.PortalVisible);
        var rows = await query.OrderByDescending(x => x.Asset.CreatedAtUtc).Take(300).ToListAsync(ct);
        return rows.Select(x => new CaseWorkspaceFileRow(
            x.Asset.AssetId, x.Asset.FileName, x.Asset.ContentType, x.Asset.SizeBytes,
            x.Asset.Version, x.Asset.CreatedAtUtc, x.Asset.UploadedByMembershipId,
            x.Link.Role, x.Link.PortalVisible, x.Asset.SupersedesAssetId)).ToList();
    }

    public async Task<CaseWorkspaceProductionData> GetProductionAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var taskQuery = db.ProductionTasks.AsNoTracking()
            .Where(t => t.OrgId == orgId && t.CaseId == caseId);
        var groups = await taskQuery.GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        int CountOf(ProductionTaskStatus status) =>
            groups.FirstOrDefault(g => g.Status == status)?.Count ?? 0;
        var reworkActive = await taskQuery.CountAsync(t =>
            t.Kind == ProductionTaskKind.Rework
            && (t.Status == ProductionTaskStatus.Open
                || t.Status == ProductionTaskStatus.InProgress
                || t.Status == ProductionTaskStatus.Blocked), ct);

        var openRows = await taskQuery
            .Where(t => t.Status != ProductionTaskStatus.Completed && t.Status != ProductionTaskStatus.Cancelled)
            .OrderBy(t => t.CreatedAtUtc).Take(100).ToListAsync(ct);
        var recentDone = await taskQuery
            .Where(t => t.Status == ProductionTaskStatus.Completed)
            .OrderByDescending(t => t.CompletedAtUtc).Take(20).ToListAsync(ct);
        var tasks = openRows.Concat(recentDone)
            .GroupBy(t => t.TaskId).Select(g => g.First()).ToList();
        var taskIds = tasks.Select(t => t.TaskId).ToList();

        var operations = new List<CaseWorkspaceOperationRow>();
        if (taskIds.Count > 0)
        {
            var ops = await (
                from o in db.ProductionOperations.AsNoTracking()
                join t in db.ProductionTasks.AsNoTracking() on o.TaskId equals t.TaskId
                where o.OrgId == orgId && t.OrgId == orgId && taskIds.Contains(o.TaskId)
                orderby o.CreatedAtUtc descending
                select new { o, t.Title }).Take(60).ToListAsync(ct);
            operations = ops.Select(x => new CaseWorkspaceOperationRow(
                x.o.OperationId, x.o.TaskId, x.Title, x.o.Type, x.o.Status.ToString(),
                x.o.EquipmentId, x.o.OperatorMembershipId, x.o.StartedAtUtc, x.o.CompletedAtUtc,
                x.o.Outcome, x.o.CreatedAtUtc)).ToList();
        }

        var allocationRows = await (
            from a in db.ScheduleAllocations.AsNoTracking()
            join t in db.ProductionTasks.AsNoTracking() on a.TaskId equals t.TaskId
            where a.OrgId == orgId && t.OrgId == orgId && t.CaseId == caseId
            orderby a.StartUtc descending
            select new { a, t.Title }).Take(30).ToListAsync(ct);
        var allocations = allocationRows.Select(x => new CaseWorkspaceAllocationRow(
            x.a.AllocationId, x.a.TaskId, x.Title, x.a.WorkcellId, x.a.WorkcellName,
            x.a.StartUtc, x.a.EndUtc, x.a.Minutes, x.a.Locked, x.a.IsManual)).ToList();

        return new CaseWorkspaceProductionData(
            groups.Sum(g => g.Count), CountOf(ProductionTaskStatus.Open),
            CountOf(ProductionTaskStatus.InProgress), CountOf(ProductionTaskStatus.Blocked),
            CountOf(ProductionTaskStatus.Completed), CountOf(ProductionTaskStatus.Cancelled),
            reworkActive,
            tasks.Select(t => new CaseWorkspaceProductionTaskRow(
                t.TaskId, t.Title, t.Kind.ToString(), t.Status.ToString(), t.Priority.ToString(),
                t.ParentTaskId, t.SourceInspectionId, t.AssignedMembershipId, t.RequiredSkillId,
                t.DueDate, t.StatusNote, t.CreatedAtUtc, t.StartedAtUtc, t.CompletedAtUtc)).ToList(),
            operations, allocations);
    }

    public async Task<CaseWorkspaceQualityData> GetQualityAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var tasks = await db.ProductionTasks.AsNoTracking()
            .Where(t => t.OrgId == orgId && t.CaseId == caseId)
            .Select(t => new { t.TaskId, t.Title }).ToListAsync(ct);
        var taskTitles = tasks.ToDictionary(t => t.TaskId, t => t.Title);
        var taskIds = tasks.Select(t => t.TaskId).ToList();

        var inspectionEntities = await db.QualityInspections.AsNoTracking()
            .Where(i => i.OrgId == orgId && i.CaseId == caseId)
            .OrderByDescending(i => i.CreatedAtUtc).Take(100).ToListAsync(ct);
        var inspectionIds = inspectionEntities.Select(i => i.InspectionId).ToList();
        var observations = new List<CaseWorkspaceObservationRow>();
        if (inspectionIds.Count > 0)
        {
            observations = await db.InspectionObservations.AsNoTracking()
                .Where(o => o.OrgId == orgId && inspectionIds.Contains(o.InspectionId))
                .OrderBy(o => o.CreatedAtUtc).Take(300)
                .Select(o => new CaseWorkspaceObservationRow(
                    o.ObservationId, o.InspectionId, o.Item, o.ObservedValue, o.Unit,
                    o.Reference, o.Result, o.EvidenceAssetId, o.CreatedAtUtc)).ToListAsync(ct);
        }

        var releases = await db.QualityReleases.AsNoTracking()
            .Where(r => r.OrgId == orgId && r.CaseId == caseId)
            .OrderByDescending(r => r.RequestedAtUtc).Take(50).ToListAsync(ct);
        var ncrs = await db.Nonconformances.AsNoTracking()
            .Where(n => n.OrgId == orgId && n.CaseId == caseId)
            .OrderByDescending(n => n.CreatedAtUtc).Take(50).ToListAsync(ct);

        var holds = new List<CaseWorkspaceHoldRow>();
        if (taskIds.Count > 0)
        {
            holds = await db.QualityHolds.AsNoTracking()
                .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active
                    && ((h.ScopeKind == HoldScopeKind.Case && h.ScopeId == caseId)
                        || (h.ScopeKind == HoldScopeKind.Task && taskIds.Contains(h.ScopeId))))
                .OrderByDescending(h => h.CreatedAtUtc).Take(50)
                .Select(h => new CaseWorkspaceHoldRow(
                    h.HoldId, h.ScopeKind.ToString(), h.ScopeId, h.Reason, h.CreatedAtUtc)).ToListAsync(ct);
        }
        else
        {
            holds = await db.QualityHolds.AsNoTracking()
                .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active
                    && h.ScopeKind == HoldScopeKind.Case && h.ScopeId == caseId)
                .OrderByDescending(h => h.CreatedAtUtc).Take(50)
                .Select(h => new CaseWorkspaceHoldRow(
                    h.HoldId, h.ScopeKind.ToString(), h.ScopeId, h.Reason, h.CreatedAtUtc)).ToListAsync(ct);
        }

        var inspections = inspectionEntities.Select(i => new CaseWorkspaceInspectionRow(
            i.InspectionId, i.TaskId,
            i.TaskId.HasValue && taskTitles.TryGetValue(i.TaskId.Value, out var title) ? title : null,
            i.Verdict.ToString(), i.Reason, i.InspectorMembershipId, i.CreatedAtUtc,
            i.TemplateId, i.TemplateRevisionNumber, i.ReviewStatus.ToString(),
            i.ReviewedByMembershipId, i.ReviewedAtUtc, i.ReviewNote)).ToList();

        var planInspectionEntities = await db.QualityPlanInspections.AsNoTracking()
            .Where(i => i.OrgId == orgId && i.CaseId == caseId)
            .OrderByDescending(i => i.CreatedAtUtc).Take(100).ToListAsync(ct);
        var planIds = planInspectionEntities.Select(i => i.PlanId).Distinct().ToList();
        var planHeaders = planIds.Count == 0 ? [] : await db.QualityPlans.AsNoTracking()
            .Where(p => p.OrgId == orgId && planIds.Contains(p.PlanId))
            .Select(p => new { p.PlanId, p.Code, p.Name }).ToListAsync(ct);
        var planHeaderById = planHeaders.ToDictionary(p => p.PlanId);
        var planInspections = planInspectionEntities.Select(i =>
        {
            planHeaderById.TryGetValue(i.PlanId, out var plan);
            return new CaseWorkspacePlanInspectionRow(i.InspectionId, i.PlanId,
                plan?.Code ?? "?", plan?.Name ?? "?", i.PlanVersionNumber, i.StageCode, i.StageName,
                i.Status.ToString(), i.DecisionOutcome, i.DecisionSummary, i.DueDateUtc,
                i.AssignedInspectorMembershipId, i.SubmittedAtUtc, i.CompletedAtUtc);
        }).ToList();
        var planNcrEntities = await db.QualityPlanNonconformances.AsNoTracking()
            .Where(n => n.OrgId == orgId && n.CaseId == caseId)
            .OrderByDescending(n => n.CreatedAtUtc).Take(50).ToListAsync(ct);
        var planInspectionsById = planInspectionEntities.ToDictionary(i => i.InspectionId);
        var planNcrs = planNcrEntities.Select(n =>
        {
            planInspectionsById.TryGetValue(n.InspectionId ?? Guid.Empty, out var pi);
            return new CaseWorkspacePlanNcrRow(n.NcrId, n.InspectionId, pi?.PlanVersionId,
                pi?.StageCode, n.Category, n.Severity, n.Title, n.Status.ToString(),
                n.Disposition.ToString(), n.AssignedToMembershipId, n.ReworkTaskId,
                n.ReinspectionId, n.CreatedAtUtc);
        }).ToList();
        var planHolds = await db.QualityPlanHolds.AsNoTracking()
            .Where(h => h.OrgId == orgId && h.CaseId == caseId)
            .OrderByDescending(h => h.CreatedAtUtc).Take(50)
            .Select(h => new CaseWorkspacePlanHoldRow(h.HoldId, h.InspectionId, h.NcrId,
                h.ScopeKind, h.ScopeId, h.Reason, h.Trigger, h.Status.ToString(),
                h.AssignedToMembershipId, h.CreatedAtUtc, h.ReleasedAtUtc, h.ReleaseNote))
            .ToListAsync(ct);

        return new CaseWorkspaceQualityData(
            inspections, observations,
            releases.Select(r => new CaseWorkspaceReleaseRow(
                r.ReleaseId, r.Status.ToString(), r.FinalInspectionId, r.TemplateId,
                r.TemplateRevisionNumber, r.RequestedByMembershipId, r.RequestedAtUtc,
                r.RequestNote, r.DecidedByMembershipId, r.DecidedAtUtc, r.DecisionNote,
                r.RestrictedByMembershipId, r.RestrictedAtUtc, r.RestrictionReason)).ToList(),
            ncrs.Select(n => new CaseWorkspaceNcrRow(
                n.NcrId, n.InspectionId, n.TaskId, n.Category, n.Title, n.Description,
                n.Status.ToString(), n.EvidenceAssetId, n.OwnerMembershipId, n.ReworkTaskId,
                n.ResolutionNote, n.CreatedAtUtc)).ToList(),
            holds, planInspections, planNcrs, planHolds);
    }

    public async Task<CaseWorkspaceApprovalData> GetApprovalsAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var approvals = await db.DesignApprovals.AsNoTracking()
            .Where(a => a.OrgId == orgId && a.CaseId == caseId)
            .OrderByDescending(a => a.CreatedAtUtc).Take(100).ToListAsync(ct);
        var requests = await db.DesignRevisionRequests.AsNoTracking()
            .Where(r => r.OrgId == orgId && r.CaseId == caseId)
            .OrderByDescending(r => r.CreatedAtUtc).Take(100).ToListAsync(ct);
        var assetIds = approvals.Select(a => a.AssetId).Concat(requests.Select(r => r.AssetId)).Distinct().ToList();
        var fileNames = assetIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.DigitalAssets.AsNoTracking()
                .Where(a => a.OrgId == orgId && assetIds.Contains(a.AssetId))
                .Select(a => new { a.AssetId, a.FileName })
                .ToDictionaryAsync(a => a.AssetId, a => a.FileName, ct);
        var links = await db.CaseAssetLinks.AsNoTracking()
            .Where(l => l.OrgId == orgId && l.CaseId == caseId)
            .Select(l => new { l.AssetId, l.PortalVisible }).ToListAsync(ct);
        var visibleIds = links.Where(l => l.PortalVisible).Select(l => l.AssetId).ToHashSet();
        var pinned = await db.CaseDesignPins.AsNoTracking()
            .Where(p => p.OrgId == orgId && p.CaseId == caseId)
            .Select(p => (Guid?)p.ApprovalId).FirstOrDefaultAsync(ct);

        return new CaseWorkspaceApprovalData(
            approvals.Select(a => new CaseWorkspaceApprovalRow(
                a.ApprovalId, a.AssetId,
                fileNames.TryGetValue(a.AssetId, out var name) ? name : null,
                a.AssetVersion, a.Decision, a.Reason, a.CreatedByMembershipId,
                a.CreatedAtUtc, visibleIds.Contains(a.AssetId))).ToList(),
            requests.Select(r => new CaseWorkspaceRevisionRequestRow(
                r.RequestId, r.AssetId,
                fileNames.TryGetValue(r.AssetId, out var name) ? name : null,
                r.Body, r.Status, r.Tooth, r.CreatedByMembershipId, r.CreatedAtUtc,
                r.ResolvedAtUtc, r.ResolutionNote)).ToList(),
            pinned);
    }

    public async Task<IReadOnlyList<CaseWorkspaceShipmentRow>> GetShipmentsAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var rows = await db.Shipments.AsNoTracking()
            .Where(s => s.OrgId == orgId && s.CaseId == caseId)
            .OrderByDescending(s => s.UpdatedAtUtc).Take(100).ToListAsync(ct);
        return rows.Select(s => new CaseWorkspaceShipmentRow(
            s.ShipmentId, s.ShipmentNumber, s.CaseId, s.ClinicId, s.Status.ToString(),
            s.Method?.ToString(), s.TrackingRef, s.AddressSnapshot, s.ReceiverName, s.ProofNote,
            s.FailureReason, s.ReturnReason, s.HandedOverAtUtc, s.DeliveredAtUtc,
            s.CreatedAtUtc, s.UpdatedAtUtc)).ToList();
    }

    public async Task<IReadOnlyList<CaseWorkspaceTimelineRawRow>> GetTimelineRowsAsync(
        CaseWorkspaceTimelineQuery query, CancellationToken ct = default)
    {
        var rows = new List<CaseWorkspaceTimelineRawRow>();
        var cursor = query.CursorTimeUtc;
        var take = Math.Clamp(query.PerSourceTake, 5, 300);
        var portalClinic = query.PortalClinicId ?? Guid.Empty;

        if (query.IncludeCaseEvents)
        {
            var q = db.CaseEvents.AsNoTracking()
                .Where(e => e.OrgId == query.OrgId && e.CaseId == query.CaseId
                    && !e.Action.StartsWith("prescription.")
                    && e.Action != "case.design-approved"
                    && e.Action != "case.asset-attached"
                    && e.Action != "case.asset-link");
            if (query.IsPortal)
            {
                var allowedActions = CaseWorkspaceTimelinePolicy.ClinicVisibleCaseActions.ToList();
                q = q.Where(e => allowedActions.Contains(e.Action));
            }
            else
            {
                if (!query.IncludeCaseTaskEvents)
                {
                    q = q.Where(e => !e.Action.StartsWith("case.task-")
                        && !e.Action.StartsWith("case.operation-")
                        && !e.Action.StartsWith("case.handoff-")
                        && e.Action != "case.rework-created");
                }
                if (!query.IncludeCaseQualityEvents)
                {
                    q = q.Where(e => !e.Action.StartsWith("case.qc-")
                        && !e.Action.StartsWith("case.quality-release-"));
                }
                if (!query.IncludeCaseAssetEvents)
                {
                    q = q.Where(e => !e.Action.StartsWith("case.asset-")
                        && !e.Action.StartsWith("case.design-")
                        && !e.Action.StartsWith("case.review-"));
                }
            }
            if (cursor.HasValue) q = q.Where(e => e.CreatedAtUtc <= cursor.Value);
            var events = await q.OrderByDescending(e => e.CreatedAtUtc).Take(take)
                .Select(e => new { e.CaseEventId, e.Action, e.ActorMembershipId, e.Detail, e.CreatedAtUtc })
                .ToListAsync(ct);
            rows.AddRange(events.Select(e => new CaseWorkspaceTimelineRawRow(
                "case", $"event:{e.CaseEventId:N}", e.Action, "case", e.CreatedAtUtc,
                e.ActorMembershipId, null, e.ActorMembershipId == query.MembershipId,
                e.Detail, "case-event", e.CaseEventId, null, null)));
        }

        if (query.IncludePrescriptions)
        {
            var sq = db.PrescriptionSubmissions.AsNoTracking()
                .Where(s => s.OrgId == query.OrgId && s.CaseId == query.CaseId);
            if (query.IsPortal) sq = sq.Where(s => s.ClinicId == portalClinic);
            if (cursor.HasValue) sq = sq.Where(s => s.SubmittedAtUtc <= cursor.Value);
            var subs = await sq.OrderByDescending(s => s.SubmittedAtUtc).Take(take)
                .Select(s => new { s.SubmissionId, s.RevisionNumber, s.TemplateVersionNumber, s.SubmittedAtUtc, s.SubmittedByMembershipId })
                .ToListAsync(ct);
            rows.AddRange(subs.Select(s => new CaseWorkspaceTimelineRawRow(
                "prescription", $"submission:{s.SubmissionId:N}",
                s.RevisionNumber <= 1 ? "prescription.submitted" : "prescription.amended",
                "prescription", s.SubmittedAtUtc, s.SubmittedByMembershipId, "Clinic",
                s.SubmittedByMembershipId == query.MembershipId, null,
                "prescription-submission", s.SubmissionId,
                $"r{s.RevisionNumber} · v{s.TemplateVersionNumber}", "CLINIC_VISIBLE")));

            var aq = db.PrescriptionAmendmentRequests.AsNoTracking()
                .Where(a => a.OrgId == query.OrgId && a.CaseId == query.CaseId);
            if (query.IsPortal) aq = aq.Where(a => a.ClinicId == portalClinic);
            if (cursor.HasValue) aq = aq.Where(a => a.RequestedAtUtc <= cursor.Value);
            var amendments = await aq.OrderByDescending(a => a.RequestedAtUtc).Take(take)
                .Select(a => new { a.AmendmentRequestId, a.SubmissionId, a.Reason, a.RequestedAtUtc, a.RequestedByMembershipId })
                .ToListAsync(ct);
            rows.AddRange(amendments.Select(a => new CaseWorkspaceTimelineRawRow(
                "prescription", $"amendment-request:{a.AmendmentRequestId:N}",
                "prescription.amendment-requested", "prescription", a.RequestedAtUtc,
                a.RequestedByMembershipId, "Lab", a.RequestedByMembershipId == query.MembershipId,
                a.Reason, "prescription-amendment", a.AmendmentRequestId, null, "CLINIC_VISIBLE")));
        }

        var collabAllowed = query.IsPortal
            ? query.IncludeCollaborationClinicVisible
            : query.IncludeCollaborationInternal || query.IncludeCollaborationClinicVisible;
        if (collabAllowed)
        {
            var mq =
                from m in db.CaseMessages.AsNoTracking()
                join c in db.CaseConversations.AsNoTracking() on m.ConversationId equals c.ConversationId
                where m.OrgId == query.OrgId && m.CaseId == query.CaseId
                    && c.OrgId == query.OrgId && c.CaseId == query.CaseId
                select new { m, c };
            if (query.IsPortal)
            {
                mq = mq.Where(x => x.c.ClinicId == portalClinic
                    && x.m.VisibilityScope == ConversationVisibilities.ClinicVisible
                    && x.m.Status == CaseMessageStatuses.Published);
            }
            else
            {
                var membershipId = query.MembershipId;
                mq = mq.Where(x =>
                    (query.IncludeCollaborationClinicVisible && x.m.VisibilityScope == ConversationVisibilities.ClinicVisible)
                    || (query.IncludeCollaborationInternal && x.m.VisibilityScope == ConversationVisibilities.Internal
                        && db.CaseConversationParticipants.Any(p =>
                            p.OrgId == query.OrgId && p.ConversationId == x.c.ConversationId
                            && p.MembershipId == membershipId
                            && p.Status == ConversationParticipantStatuses.Active)));
            }
            if (cursor.HasValue) mq = mq.Where(x => x.m.CreatedAtUtc <= cursor.Value);
            var msgs = await mq.OrderByDescending(x => x.m.CreatedAtUtc).Take(take).ToListAsync(ct);
            rows.AddRange(msgs.Select(x => new CaseWorkspaceTimelineRawRow(
                "collaboration", $"message:{x.m.MessageId:N}",
                x.m.Status == CaseMessageStatuses.Withdrawn ? "collab.message-withdrawn" : "collab.message",
                "collaboration", x.m.CreatedAtUtc, x.m.AuthorMembershipId, x.m.AuthorSide,
                x.m.AuthorMembershipId == query.MembershipId,
                x.m.Status == CaseMessageStatuses.Withdrawn ? null : x.m.Body,
                "conversation", x.m.ConversationId, null,
                x.m.VisibilityScope == ConversationVisibilities.ClinicVisible
                    ? "CLINIC_VISIBLE" : "INTERNAL")));
        }

        if (query.IncludeNotes)
        {
            var nq = db.CaseNotes.AsNoTracking()
                .Where(n => n.OrgId == query.OrgId && n.CaseId == query.CaseId);
            if (query.IsPortal) nq = nq.Where(n => n.Kind == "Message");
            if (cursor.HasValue) nq = nq.Where(n => n.CreatedAtUtc <= cursor.Value);
            var notes = await nq.OrderByDescending(n => n.CreatedAtUtc).Take(take).ToListAsync(ct);
            rows.AddRange(notes.Select(n => new CaseWorkspaceTimelineRawRow(
                "note", $"note:{n.CaseNoteId:N}",
                n.Kind == "Message" ? "note.message" : "note.internal",
                "notes", n.CreatedAtUtc, n.AuthorMembershipId, null,
                n.AuthorMembershipId == query.MembershipId, n.Body,
                "case-note", n.CaseNoteId, null,
                n.Kind == "Message" ? "CLINIC_VISIBLE" : "INTERNAL")));
        }

        if (query.IncludeFiles)
        {
            var fq =
                from l in db.CaseAssetLinks.AsNoTracking()
                join a in db.DigitalAssets.AsNoTracking() on l.AssetId equals a.AssetId
                where l.OrgId == query.OrgId && l.CaseId == query.CaseId
                    && a.OrgId == query.OrgId && !a.IsDeleted
                select new { l, a };
            if (query.IncludeFilePortalVisibleOnly) fq = fq.Where(x => x.l.PortalVisible);
            if (cursor.HasValue) fq = fq.Where(x => x.a.CreatedAtUtc <= cursor.Value);
            var files = await fq.OrderByDescending(x => x.a.CreatedAtUtc).Take(take).ToListAsync(ct);
            rows.AddRange(files.Select(x => new CaseWorkspaceTimelineRawRow(
                "file", $"file:{x.a.AssetId:N}", "file.attached", "files",
                x.a.CreatedAtUtc, x.a.UploadedByMembershipId, "Lab",
                x.a.UploadedByMembershipId == query.MembershipId, x.a.FileName,
                "asset", x.a.AssetId, $"v{x.a.Version}",
                x.l.PortalVisible ? "CLINIC_VISIBLE" : "INTERNAL")));
        }

        if (query.IncludeApprovals)
        {
            var aq = db.DesignApprovals.AsNoTracking()
                .Where(a => a.OrgId == query.OrgId && a.CaseId == query.CaseId);
            if (cursor.HasValue) aq = aq.Where(a => a.CreatedAtUtc <= cursor.Value);
            var approvals = await aq.OrderByDescending(a => a.CreatedAtUtc).Take(take).ToListAsync(ct);
            if (approvals.Count > 0)
            {
                var ids = approvals.Select(a => a.AssetId).Distinct().ToList();
                var visible = (await db.CaseAssetLinks.AsNoTracking()
                    .Where(l => l.OrgId == query.OrgId && l.CaseId == query.CaseId && ids.Contains(l.AssetId))
                    .Select(l => new { l.AssetId, l.PortalVisible }).ToListAsync(ct))
                    .Where(l => l.PortalVisible).Select(l => l.AssetId).ToHashSet();
                foreach (var a in approvals)
                {
                    var portalVisible = visible.Contains(a.AssetId);
                    if (query.IsPortal && !portalVisible) continue;
                    rows.Add(new CaseWorkspaceTimelineRawRow(
                        "approval", $"approval:{a.ApprovalId:N}", "approval.decided", "approvals",
                        a.CreatedAtUtc, a.CreatedByMembershipId, null,
                        a.CreatedByMembershipId == query.MembershipId,
                        $"{a.Decision} v{a.AssetVersion}", "asset", a.AssetId,
                        $"v{a.AssetVersion}", portalVisible ? "CLINIC_VISIBLE" : "INTERNAL"));
                }
            }
        }

        if (query.IncludeShipments)
        {
            var shipments = await db.Shipments.AsNoTracking()
                .Where(s => s.OrgId == query.OrgId && s.CaseId == query.CaseId
                    && (!query.IsPortal || s.ClinicId == portalClinic))
                .OrderByDescending(s => s.CreatedAtUtc).Take(100).ToListAsync(ct);
            foreach (var s in shipments)
            {
                void AddShip(string key, string type, DateTimeOffset at, Guid? actor = null)
                {
                    if (cursor.HasValue && at > cursor.Value) return;
                    rows.Add(new CaseWorkspaceTimelineRawRow(
                        "delivery", $"shipment:{s.ShipmentId:N}:{key}", type, "delivery", at,
                        actor, "Lab", actor == query.MembershipId, s.ShipmentNumber,
                        "shipment", s.ShipmentId, null, "CLINIC_VISIBLE"));
                }
                AddShip("created", "shipment.created", s.CreatedAtUtc, s.CreatedByMembershipId);
                if (s.HandedOverAtUtc is { } handed) AddShip("dispatched", "shipment.dispatched", handed);
                if (s.DeliveredAtUtc is { } delivered) AddShip("delivered", "shipment.delivered", delivered);
                if (s.Status is ShipmentStatus.Failed or ShipmentStatus.Returned)
                    AddShip(s.Status == ShipmentStatus.Failed ? "failed" : "returned",
                        s.Status == ShipmentStatus.Failed ? "shipment.failed" : "shipment.returned",
                        s.UpdatedAtUtc);
            }
        }

        if (query.IncludeFinance)
        {
            var iq = db.Invoices.AsNoTracking()
                .Where(i => i.OrgId == query.OrgId && i.CaseId == query.CaseId);
            if (query.IsPortal)
                iq = iq.Where(i => i.ClinicId == portalClinic && i.Status != InvoiceStatus.Draft);
            var invoices = await iq.OrderByDescending(i => i.CreatedAtUtc).Take(100).ToListAsync(ct);
            foreach (var i in invoices)
            {
                void AddInvoice(string key, string type, DateTimeOffset at, string visibility)
                {
                    if (cursor.HasValue && at > cursor.Value) return;
                    rows.Add(new CaseWorkspaceTimelineRawRow(
                        "finance", $"invoice:{i.InvoiceId:N}:{key}", type, "finance", at,
                        i.CreatedByMembershipId, "Lab", i.CreatedByMembershipId == query.MembershipId,
                        i.InvoiceNumber, "invoice", i.InvoiceId, null, visibility));
                }
                if (!query.IsPortal)
                    AddInvoice("created", "finance.invoice-created", i.CreatedAtUtc,
                        i.Status == InvoiceStatus.Draft ? "INTERNAL" : "CLINIC_VISIBLE");
                if (i.IssuedAtUtc is { } issued)
                    AddInvoice("issued", "finance.invoice-issued", issued, "CLINIC_VISIBLE");
            }
            var invoiceIds = invoices.Select(i => i.InvoiceId).ToList();
            if (invoiceIds.Count > 0)
            {
                var pq = db.Payments.AsNoTracking()
                    .Where(p => p.OrgId == query.OrgId && invoiceIds.Contains(p.InvoiceId));
                if (cursor.HasValue) pq = pq.Where(p => p.CreatedAtUtc <= cursor.Value);
                var payments = await pq.OrderByDescending(p => p.CreatedAtUtc).Take(100).ToListAsync(ct);
                var numberById = invoices.ToDictionary(i => i.InvoiceId, i => i.InvoiceNumber);
                rows.AddRange(payments.Select(p => new CaseWorkspaceTimelineRawRow(
                    "finance", $"payment:{p.PaymentId:N}", "finance.payment-recorded", "finance",
                    p.CreatedAtUtc, p.CreatedByMembershipId, "Lab",
                    p.CreatedByMembershipId == query.MembershipId,
                    numberById.TryGetValue(p.InvoiceId, out var num) ? num : null,
                    "invoice", p.InvoiceId, null, "CLINIC_VISIBLE")));
            }
        }

        return rows;
    }
}
