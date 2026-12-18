// Module 04: Case 360 read-only composition service. Composes data owned by
// Cases, Prescriptions, Files, Collaboration, Production, Quality, Approvals,
// Delivery and Finance through their services/read-only store; no business
// record is duplicated and no command bypasses its owning module.

using System.Text;
using System.Text.Json;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Collaboration;
using DentalLab.Application.Common;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Portal;
using DentalLab.Application.Prescriptions;
using DentalLab.Application.Prescriptions.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Prescriptions;
using DomainCaseStatus = DentalLab.Domain.Cases.CaseStatus;

namespace DentalLab.Application.Cases;

public sealed class CaseWorkspaceService(
    ICaseStore caseStore,
    CaseService caseService,
    PortalService portalService,
    CaseTrackingService trackingService,
    IPrescriptionStore prescriptionStore,
    PrescriptionSubmissionService prescriptionService,
    CollaborationService collaborationService,
    FinanceService financeService,
    PortalBillingService portalBillingService,
    ICaseWorkspaceStore store,
    IOrganizationStore orgs,
    ICaseWorkforceContextProvider? workforceContext,
    IClock clock)
{
    private const int PreviewTimelineSize = 10;
    private const int DefaultTimelineSize = 20;
    private const int MaxTimelineSize = 50;

    public async Task<Result<CaseWorkspaceView>> GetStaffWorkspaceAsync(
        MembershipContext ctx, Guid caseId, string? lang, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CaseWorkspaceView>.Fail(Errors.Forbidden());
        var detailResult = await caseService.GetAsync(ctx, caseId, ct);
        if (detailResult.IsFailure) return Result<CaseWorkspaceView>.Fail(detailResult.Error!);
        var details = detailResult.Value;
        var kase = await caseStore.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseWorkspaceView>.Fail(Errors.NotFound("case", caseId.ToString()));
        var linesResult = await caseService.ListLinesAsync(ctx, caseId, ct);
        var lines = linesResult.IsSuccess ? linesResult.Value : [];
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        var orgWritable = org is not null && org.Status == OrgStatus.Active;
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var langCode = PrescriptionTemplateService.NormalizeLang(lang ?? "en");

        var prescription = await LoadPrescriptionAsync(ctx, caseId, langCode, false, ct);
        var files = await LoadFilesAsync(ctx, caseId, false, ct);
        var collaboration = await LoadCollaborationAsync(ctx, caseId, false, ct);
        var production = await LoadProductionAsync(ctx, caseId, today, ct);
        var quality = await LoadQualityAsync(ctx, caseId, ct);
        var approvals = await LoadApprovalsAsync(ctx, caseId, false, ct);
        var delivery = await LoadDeliveryAsync(ctx, caseId, false, details.CaseNumber, details.ClinicName, ct);
        var financial = await LoadFinancialAsync(ctx, caseId, false, today, ct);

        var query = BuildTimelineQuery(ctx, caseId, false, null, (PreviewTimelineSize + 1) * 3);
        var timeline = await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            var page = await BuildTimelinePageAsync(ctx, query, null, PreviewTimelineSize, false, ct);
            return CaseWorkspaceSection<CaseWorkspaceTimelinePage>.Ok(page);
        }, ct);

        var categories = await SafeCategoriesAsync(ctx.OrgId, caseId, ct);
        var memberIds = new HashSet<Guid>();
        if (details.AssignedMembershipId is { } assignedId) memberIds.Add(assignedId);
        var names = memberIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await SafeMemberNamesAsync(ctx.OrgId, memberIds.Select(id => (Guid?)id), ct);
        var branchName = await SafeBranchNameAsync(ctx.OrgId, kase.BranchId, ct);
        var presData = prescription.IsAvailable ? prescription.Data : null;
        var lastActivity = ComputeLastActivity(kase.CreatedAtUtc, kase.SubmittedAtUtc, kase.DecidedAtUtc,
            presData, files.Data, collaboration.Data, production.Data, quality.Data,
            approvals.Data, delivery.Data, financial.Data, timeline.Data?.Items);
        var displayTitle = BuildDisplayTitle(lines, kase.CaseNumber);
        var header = new CaseWorkspaceHeaderView(
            kase.CaseId, kase.CaseNumber, displayTitle, details.ClinicId, details.ClinicName,
            details.DentistName, details.PatientRef, details.Status, null, null, details.Priority,
            details.DueDate, details.AssignedMembershipId,
            details.AssignedMembershipId.HasValue && names.TryGetValue(details.AssignedMembershipId.Value, out var assignedName) ? assignedName : null,
            kase.BranchId, branchName, kase.NumberingSystem, details.LineCount, details.RevisionCount,
            categories, presData?.TemplateCode, presData?.TemplateVersionNumber, presData?.RevisionNumber,
            kase.CreatedAtUtc, kase.SubmittedAtUtc, kase.DecidedAtUtc, lastActivity);

        var attentionContext = new CaseAttentionContext(
            ctx, caseId, kase.CaseNumber, details.Status, details.DueDate, today,
            details.AssignedMembershipId, orgWritable, false,
            presData, files.Data, collaboration.Data, production.Data, quality.Data,
            approvals.Data, delivery.Data, financial.Data);
        var attention = CaseAttentionPolicy.Build(attentionContext);
        var actions = BuildStaffActions(ctx, caseId, details.Status, presData, files, collaboration,
            production, quality, approvals, delivery, financial, orgWritable);
        var overview = BuildOverview(details.Status, details.DueDate, today, attention,
            null, false, null, production.Data, quality.Data, delivery.Data);
        return Result<CaseWorkspaceView>.Ok(new CaseWorkspaceView(
            caseId, header, overview, prescription, files, collaboration, production,
            quality, approvals, delivery, financial, attention, actions, timeline, now));
    }

    public async Task<Result<CaseWorkspaceView>> GetPortalWorkspaceAsync(
        MembershipContext ctx, Guid caseId, string? lang, CancellationToken ct = default)
    {
        var portalResult = await portalService.GetMyCaseAsync(ctx, caseId, ct);
        if (portalResult.IsFailure) return Result<CaseWorkspaceView>.Fail(portalResult.Error!);
        var pcase = portalResult.Value;
        if (!ctx.PortalClinicId.HasValue)
            return Result<CaseWorkspaceView>.Fail(Errors.NotFound("case", caseId.ToString()));
        var kase = await caseStore.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != ctx.PortalClinicId.Value)
            return Result<CaseWorkspaceView>.Fail(Errors.NotFound("case", caseId.ToString()));
        var accountResult = await portalService.GetMyAccountAsync(ctx, ct);
        var portalCanWrite = accountResult.IsSuccess && accountResult.Value.CanWrite;
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var langCode = PrescriptionTemplateService.NormalizeLang(lang ?? "en");

        CaseTrackingView? tracking = null;
        try
        {
            var tr = await trackingService.GetMyAsync(ctx, caseId, 1, null, null, ct);
            if (tr.IsSuccess) tracking = tr.Value;
        }
        catch
        {
            // Header uses the persisted case status as a truthful fallback;
            // milestone projection remains unavailable rather than fabricated.
        }

        var prescription = await LoadPrescriptionAsync(ctx, caseId, langCode, true, ct);
        var files = await LoadFilesAsync(ctx, caseId, true, ct);
        var collaboration = await LoadCollaborationAsync(ctx, caseId, true, ct);
        var production = CaseWorkspaceSection<CaseWorkspaceProductionSummaryView>.Denied();
        var quality = CaseWorkspaceSection<CaseWorkspaceQualitySummaryView>.Denied();
        var approvals = await LoadApprovalsAsync(ctx, caseId, true, ct);
        var delivery = await LoadDeliveryAsync(ctx, caseId, true, pcase.CaseNumber, pcase.ClinicName, ct);
        var financial = await LoadFinancialAsync(ctx, caseId, true, today, ct);

        var query = BuildTimelineQuery(ctx, caseId, true, null, (PreviewTimelineSize + 1) * 3);
        var timeline = await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            var page = await BuildTimelinePageAsync(ctx, query, null, PreviewTimelineSize, true, ct);
            return CaseWorkspaceSection<CaseWorkspaceTimelinePage>.Ok(page);
        }, ct);

        var categories = await SafeCategoriesAsync(ctx.OrgId, caseId, ct);
        var presData = prescription.IsAvailable ? prescription.Data : null;
        var lastActivity = ComputeLastActivity(kase.CreatedAtUtc, kase.SubmittedAtUtc, kase.DecidedAtUtc,
            presData, files.Data, collaboration.Data, null, null, approvals.Data,
            delivery.Data, financial.Data, timeline.Data?.Items);
        var displayTitle = !string.IsNullOrWhiteSpace(presData?.TemplateName)
            ? presData!.TemplateName!
            : $"Case {pcase.CaseNumber}";
        var trackingSummary = tracking?.Summary;
        var milestones = tracking?.Milestones
            .Select(m => new CaseWorkspaceMilestoneView(m.Code, m.State, m.Reopened, m.CompletedAtUtc, m.Source, m.Sequence))
            .ToList();
        var header = new CaseWorkspaceHeaderView(
            kase.CaseId, kase.CaseNumber, displayTitle, kase.ClinicId, pcase.ClinicName,
            pcase.DentistName, pcase.PatientRef, pcase.Status, trackingSummary?.CustomerStatus,
            trackingSummary?.StatusDescriptionKey, pcase.Priority, pcase.DueDate, null, null,
            null, null, kase.NumberingSystem, pcase.Lines.Count, null, categories,
            presData?.TemplateCode, presData?.TemplateVersionNumber, presData?.RevisionNumber,
            kase.CreatedAtUtc, kase.SubmittedAtUtc, kase.DecidedAtUtc, lastActivity);

        var attentionContext = new CaseAttentionContext(
            ctx, caseId, kase.CaseNumber, pcase.Status, pcase.DueDate, today,
            null, true, portalCanWrite,
            presData, files.Data, collaboration.Data, null, null,
            approvals.Data, delivery.Data, financial.Data);
        var attention = CaseAttentionPolicy.Build(attentionContext);
        var actions = BuildPortalActions(ctx, caseId, pcase.Status, presData, collaboration,
            delivery, financial, portalCanWrite);
        var overview = BuildOverview(pcase.Status, pcase.DueDate, today, attention,
            trackingSummary?.CustomerStatus, trackingSummary?.ActionRequired == true, milestones,
            null, null, delivery.Data, trackingSummary?.CustomerStatus ?? "Unknown");
        return Result<CaseWorkspaceView>.Ok(new CaseWorkspaceView(
            caseId, header, overview, prescription, files, collaboration, production,
            quality, approvals, delivery, financial, attention, actions, timeline, now));
    }

    public async Task<Result<CaseWorkspaceTimelinePage>> GetStaffTimelineAsync(
        MembershipContext ctx, Guid caseId, string? cursor, int? limit, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CaseWorkspaceTimelinePage>.Fail(Errors.Forbidden());
        var detail = await caseService.GetAsync(ctx, caseId, ct);
        if (detail.IsFailure) return Result<CaseWorkspaceTimelinePage>.Fail(detail.Error!);
        var kase = await caseStore.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseWorkspaceTimelinePage>.Fail(Errors.NotFound("case", caseId.ToString()));
        var size = NormalizeTimelineLimit(limit);
        if (!TryDecodeCursor(cursor, out var decoded))
            return Result<CaseWorkspaceTimelinePage>.Fail(Errors.Validation("Invalid timeline cursor."));
        try
        {
            var query = BuildTimelineQuery(ctx, caseId, false,
                decoded is null ? null : new DateTimeOffset(decoded.Value.Time, TimeSpan.Zero),
                (size + 1) * 3);
            var page = await BuildTimelinePageAsync(ctx, query, decoded, size, false, ct);
            return Result<CaseWorkspaceTimelinePage>.Ok(page);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            return Result<CaseWorkspaceTimelinePage>.Fail(Errors.DependencyUnavailable("case timeline"));
        }
    }

    public async Task<Result<CaseWorkspaceTimelinePage>> GetPortalTimelineAsync(
        MembershipContext ctx, Guid caseId, string? cursor, int? limit, CancellationToken ct = default)
    {
        var portalResult = await portalService.GetMyCaseAsync(ctx, caseId, ct);
        if (portalResult.IsFailure) return Result<CaseWorkspaceTimelinePage>.Fail(portalResult.Error!);
        if (!ctx.PortalClinicId.HasValue || portalResult.Value.CaseId != caseId)
            return Result<CaseWorkspaceTimelinePage>.Fail(Errors.NotFound("case", caseId.ToString()));
        var kase = await caseStore.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != ctx.PortalClinicId.Value)
            return Result<CaseWorkspaceTimelinePage>.Fail(Errors.NotFound("case", caseId.ToString()));
        var size = NormalizeTimelineLimit(limit);
        if (!TryDecodeCursor(cursor, out var decoded))
            return Result<CaseWorkspaceTimelinePage>.Fail(Errors.Validation("Invalid timeline cursor."));
        try
        {
            var query = BuildTimelineQuery(ctx, caseId, true,
                decoded is null ? null : new DateTimeOffset(decoded.Value.Time, TimeSpan.Zero),
                (size + 1) * 3);
            var page = await BuildTimelinePageAsync(ctx, query, decoded, size, true, ct);
            return Result<CaseWorkspaceTimelinePage>.Ok(page);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch
        {
            return Result<CaseWorkspaceTimelinePage>.Fail(Errors.DependencyUnavailable("case timeline"));
        }
    }

    public async Task<Result<CaseWorkspaceAttentionView>> GetStaffAttentionAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        var ws = await GetStaffWorkspaceAsync(ctx, caseId, null, ct);
        if (ws.IsFailure) return Result<CaseWorkspaceAttentionView>.Fail(ws.Error!);
        return Result<CaseWorkspaceAttentionView>.Ok(
            new CaseWorkspaceAttentionView(caseId, ws.Value.Attention, ws.Value.GeneratedAtUtc));
    }

    public async Task<Result<CaseWorkspaceAttentionView>> GetPortalAttentionAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        var ws = await GetPortalWorkspaceAsync(ctx, caseId, null, ct);
        if (ws.IsFailure) return Result<CaseWorkspaceAttentionView>.Fail(ws.Error!);
        return Result<CaseWorkspaceAttentionView>.Ok(
            new CaseWorkspaceAttentionView(caseId, ws.Value.Attention, ws.Value.GeneratedAtUtc));
    }

    // ------------------------------------------------------------------
    // Section loaders (independent failure/forbidden boundaries)
    // ------------------------------------------------------------------

    private async Task<CaseWorkspaceSection<CaseWorkspacePrescriptionSummaryView>> LoadPrescriptionAsync(
        MembershipContext ctx, Guid caseId, string lang, bool isPortal, CancellationToken ct)
    {
        return await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            var subs = await prescriptionStore.ListSubmissionsByCaseAsync(ctx.OrgId, caseId, ct);
            if (isPortal) subs = subs.Where(s => s.ClinicId == ctx.PortalClinicId).ToList();
            if (subs.Count == 0)
            {
                return CaseWorkspaceSection<CaseWorkspacePrescriptionSummaryView>.Ok(
                    new CaseWorkspacePrescriptionSummaryView(
                        null, null, null, null, null, null, null, null, null, null, null, null,
                        null, [], [], [], null, null, null));
            }
            var ordered = subs.OrderBy(s => s.RevisionNumber).ToList();
            var latestEntity = ordered[^1];
            var detailResult = isPortal
                ? await prescriptionService.GetPortalSubmissionAsync(ctx, latestEntity.SubmissionId, lang, ct)
                : await prescriptionService.GetStaffSubmissionAsync(ctx, ctx.OrgId, latestEntity.SubmissionId, lang, ct);
            if (detailResult.IsFailure)
            {
                return detailResult.Error!.Code == "forbidden"
                    ? CaseWorkspaceSection<CaseWorkspacePrescriptionSummaryView>.Denied()
                    : CaseWorkspaceSection<CaseWorkspacePrescriptionSummaryView>.Failed();
            }
            var detail = detailResult.Value;
            var revisions = ordered.Select(s => new CaseWorkspaceRevisionRef(
                s.SubmissionId, s.RevisionNumber, s.TemplateVersionNumber, s.Status,
                s.SubmittedAtUtc, s.SubmissionId == latestEntity.SubmissionId)).ToList();
            var open = detail.OpenAmendment;
            return CaseWorkspaceSection<CaseWorkspacePrescriptionSummaryView>.Ok(
                new CaseWorkspacePrescriptionSummaryView(
                    detail.SubmissionId, detail.ParentSubmissionId, detail.RevisionNumber,
                    detail.TemplateVersionNumber, detail.TemplateCode, detail.TemplateName,
                    detail.ProductCategory, detail.TemplateVersionStatus, detail.PatientRef,
                    detail.Priority, detail.DueDate, detail.SubmittedAtUtc, detail.Status,
                    ExtractTeeth(detail), ExtractHighlights(detail, lang), revisions,
                    open?.AmendmentRequestId, open?.Reason, open?.SubmissionId ?? detail.SubmissionId));
        }, ct);
    }

    private async Task<CaseWorkspaceSection<CaseWorkspaceFilesSummaryView>> LoadFilesAsync(
        MembershipContext ctx, Guid caseId, bool isPortal, CancellationToken ct)
    {
        return await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            if (!isPortal && !ctx.Has("assets.read"))
                return CaseWorkspaceSection<CaseWorkspaceFilesSummaryView>.Denied();
            var rows = await store.GetFilesAsync(ctx.OrgId, caseId, isPortal, ct);
            var names = isPortal || rows.Count == 0
                ? new Dictionary<Guid, string>()
                : await store.GetMemberNamesAsync(ctx.OrgId,
                    rows.Select(r => r.UploadedByMembershipId).Where(id => id != Guid.Empty).Distinct().ToList(), ct);
            var superseded = rows.Where(r => r.SupersedesAssetId.HasValue)
                .Select(r => r.SupersedesAssetId!.Value).ToHashSet();
            CaseWorkspaceFileSummaryView Map(CaseWorkspaceFileRow r) => new(
                r.AssetId, r.FileName, r.ContentType, r.SizeBytes, r.Version, r.CreatedAtUtc,
                isPortal ? null : r.UploadedByMembershipId,
                isPortal ? null : (names.TryGetValue(r.UploadedByMembershipId, out var name) ? name : null),
                isPortal ? null : r.Role,
                isPortal ? null : r.PortalVisible,
                r.SupersedesAssetId, !superseded.Contains(r.AssetId));
            var recent = rows.OrderByDescending(r => r.CreatedAtUtc).Take(5).Select(Map).ToList();
            var summary = new CaseWorkspaceFilesSummaryView(
                rows.Count, rows.Count == 0 ? 0 : rows.Max(r => r.Version),
                isPortal ? rows.Count : rows.Count(r => r.PortalVisible), recent);
            return CaseWorkspaceSection<CaseWorkspaceFilesSummaryView>.Ok(summary);
        }, ct);
    }

    private async Task<CaseWorkspaceSection<CaseWorkspaceCollaborationSummaryView>> LoadCollaborationAsync(
        MembershipContext ctx, Guid caseId, bool isPortal, CancellationToken ct)
    {
        return await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            var result = await collaborationService.ListConversationsAsync(ctx, caseId,
                new CollabConversationFilter(IncludeArchived: false, Page: 1, PageSize: 100), ct);
            if (result.IsFailure)
            {
                return result.Error!.Code == "forbidden"
                    ? CaseWorkspaceSection<CaseWorkspaceCollaborationSummaryView>.Denied()
                    : CaseWorkspaceSection<CaseWorkspaceCollaborationSummaryView>.Failed();
            }
            var page = result.Value;
            var items = page.Items;
            var recent = items.OrderByDescending(c => c.LastMessageAtUtc ?? c.UpdatedAtUtc).Take(10)
                .Select(c => new CaseWorkspaceConversationPreviewView(
                    c.ConversationId, c.Title, c.Category, c.Visibility, c.Status,
                    c.CreatedAtUtc, c.UpdatedAtUtc, c.LastMessageAtUtc, c.LastMessagePreview,
                    c.LastMessageAuthorSide, c.LastMessageIsMine, c.MessageCount, c.UnreadCount,
                    c.ParticipantCount, c.IsMuted)).ToList();
            var summary = new CaseWorkspaceCollaborationSummaryView(
                page.Total, items.Sum(c => c.UnreadCount),
                items.Count(c => c.Visibility == "ClinicVisible"),
                isPortal ? 0 : items.Count(c => c.Visibility == "Internal"), recent);
            return CaseWorkspaceSection<CaseWorkspaceCollaborationSummaryView>.Ok(summary);
        }, ct);
    }

    private async Task<CaseWorkspaceSection<CaseWorkspaceProductionSummaryView>> LoadProductionAsync(
        MembershipContext ctx, Guid caseId, DateOnly today, CancellationToken ct)
    {
        return await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            if (!ctx.Has("tasks.read"))
                return CaseWorkspaceSection<CaseWorkspaceProductionSummaryView>.Denied();
            var data = await store.GetProductionAsync(ctx.OrgId, caseId, ct);
            var memberIds = data.Tasks.Where(t => t.AssignedMembershipId.HasValue)
                .Select(t => t.AssignedMembershipId!.Value)
                .Concat(data.Operations.Where(o => o.OperatorMembershipId.HasValue)
                    .Select(o => o.OperatorMembershipId!.Value))
                .Distinct().ToList();
            var names = memberIds.Count == 0
                ? new Dictionary<Guid, string>()
                : await store.GetMemberNamesAsync(ctx.OrgId, memberIds, ct);
            var tasks = data.Tasks.Select(t => new CaseWorkspaceTaskView(
                t.TaskId, t.Title, t.Kind, t.Status, t.Priority, t.ParentTaskId, t.SourceInspectionId,
                t.AssignedMembershipId,
                t.AssignedMembershipId.HasValue && names.TryGetValue(t.AssignedMembershipId.Value, out var an) ? an : null,
                t.RequiredSkillId, t.DueDate, t.StatusNote, t.CreatedAtUtc, t.StartedAtUtc, t.CompletedAtUtc,
                t.Status is "Open" or "InProgress" or "Blocked" && t.DueDate.HasValue && t.DueDate.Value < today)).ToList();
            var ops = data.Operations.Select(o => new CaseWorkspaceOperationView(
                o.OperationId, o.TaskId, o.TaskTitle, o.Type, o.Status, o.EquipmentId, o.OperatorMembershipId,
                o.OperatorMembershipId.HasValue && names.TryGetValue(o.OperatorMembershipId.Value, out var on) ? on : null,
                o.StartedAtUtc, o.CompletedAtUtc, o.Outcome, o.CreatedAtUtc)).ToList();
            var allocations = data.Allocations.Select(a => new CaseWorkspaceAllocationView(
                a.AllocationId, a.TaskId, a.TaskTitle, a.WorkcellId, a.WorkcellName,
                a.StartUtc, a.EndUtc, a.Minutes, a.Locked, a.IsManual)).ToList();
            IReadOnlyList<CaseWorkspaceWorkforceAssignmentView>? workforce = null;
            if (!ctx.PortalClinicId.HasValue && workforceContext is not null && data.Tasks.Count > 0)
            {
                // Module 06: staff-only permitted professional context (never the internal
                // workforce directory, private documents or workforce-wide analytics).
                var taskIds = data.Tasks.Select(t => t.TaskId).ToList();
                var loaded = await workforceContext.LoadForCaseAsync(ctx.OrgId, taskIds, ct);
                workforce = data.Tasks.Where(t => loaded.ContainsKey(t.TaskId)).Select(t =>
                {
                    var w = loaded[t.TaskId];
                    return new CaseWorkspaceWorkforceAssignmentView(
                        w.TaskId, w.TechnicianMembershipId, w.TechnicianName, w.JobTitle,
                        w.VerifiedSkills, w.AssignmentStatus, w.OperationName,
                        w.PlannedStartUtc, w.PlannedEndUtc, w.WorkcellName, w.QualificationSummary);
                }).ToList();
            }
            var summary = new CaseWorkspaceProductionSummaryView(
                data.TotalTasks, data.Open, data.InProgress, data.Blocked, data.Completed, data.Cancelled,
                data.ReworkActive, tasks.Count(t => t.IsOverdue), tasks, ops, allocations, workforce);
            return CaseWorkspaceSection<CaseWorkspaceProductionSummaryView>.Ok(summary);
        }, ct);
    }

    private async Task<CaseWorkspaceSection<CaseWorkspaceQualitySummaryView>> LoadQualityAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        return await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            if (!ctx.Has("quality.read"))
                return CaseWorkspaceSection<CaseWorkspaceQualitySummaryView>.Denied();
            var data = await store.GetQualityAsync(ctx.OrgId, caseId, ct);
            var ids = new HashSet<Guid>();
            foreach (var i in data.Inspections)
            {
                ids.Add(i.InspectorMembershipId);
                if (i.ReviewedByMembershipId is { } rid) ids.Add(rid);
            }
            foreach (var r in data.Releases)
            {
                ids.Add(r.RequestedByMembershipId);
                if (r.DecidedByMembershipId is { } did) ids.Add(did);
                if (r.RestrictedByMembershipId is { } rid) ids.Add(rid);
            }
            foreach (var n in data.Nonconformances.Where(n => n.OwnerMembershipId.HasValue))
                ids.Add(n.OwnerMembershipId!.Value);
            foreach (var pi in data.PlanInspections ?? [])
                if (pi.AssignedInspectorMembershipId is { } iid) ids.Add(iid);
            foreach (var pn in data.PlanNonconformances ?? [])
                if (pn.AssignedToMembershipId is { } aid) ids.Add(aid);
            foreach (var ph in data.PlanHolds ?? [])
                if (ph.AssignedToMembershipId is { } hid) ids.Add(hid);
            var names = ids.Count == 0
                ? new Dictionary<Guid, string>()
                : await store.GetMemberNamesAsync(ctx.OrgId, ids.ToList(), ct);
            string? Name(Guid? id) => id.HasValue && names.TryGetValue(id.Value, out var n) ? n : null;
            var obsByInspection = data.Observations.GroupBy(o => o.InspectionId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var inspections = data.Inspections.Select(i => new CaseWorkspaceInspectionView(
                i.InspectionId, i.TaskId, i.TaskTitle, i.Verdict, i.Reason, i.InspectorMembershipId,
                Name(i.InspectorMembershipId), i.CreatedAtUtc, i.TemplateId, i.TemplateRevisionNumber,
                i.ReviewStatus, i.ReviewedByMembershipId, Name(i.ReviewedByMembershipId),
                i.ReviewedAtUtc, i.ReviewNote,
                obsByInspection.TryGetValue(i.InspectionId, out var obs)
                    ? obs.Select(o => new CaseWorkspaceInspectionObservationView(
                        o.ObservationId, o.Item, o.ObservedValue, o.Unit, o.Reference, o.Result,
                        o.EvidenceAssetId, o.CreatedAtUtc)).ToList()
                    : [])).ToList();
            var releases = data.Releases.Select(r => new CaseWorkspaceQualityReleaseView(
                r.ReleaseId, r.Status, r.FinalInspectionId, r.TemplateId, r.TemplateRevisionNumber,
                r.RequestedByMembershipId, Name(r.RequestedByMembershipId), r.RequestedAtUtc,
                r.RequestNote, r.DecidedByMembershipId, Name(r.DecidedByMembershipId), r.DecidedAtUtc,
                r.DecisionNote, r.RestrictedByMembershipId, Name(r.RestrictedByMembershipId),
                r.RestrictedAtUtc, r.RestrictionReason)).ToList();
            var ncrs = data.Nonconformances.Select(n => new CaseWorkspaceNonconformanceView(
                n.NcrId, n.InspectionId, n.TaskId, n.Category, n.Title, n.Description, n.Status,
                n.EvidenceAssetId, n.OwnerMembershipId, Name(n.OwnerMembershipId), n.ReworkTaskId,
                n.ResolutionNote, n.CreatedAtUtc)).ToList();
            var holds = data.Holds.Select(h => new CaseWorkspaceQualityHoldView(
                h.HoldId, h.ScopeKind, h.ScopeId, h.Reason, h.CreatedAtUtc)).ToList();
            var planStages = (data.PlanInspections ?? []).Select(p => new CaseWorkspaceQualityPlanStageView(
                p.InspectionId, p.PlanId, p.PlanCode, p.PlanName, p.PlanVersionNumber, p.StageCode,
                p.StageName, p.Status, p.DecisionOutcome, p.DecisionSummary, p.DueDateUtc,
                p.AssignedInspectorMembershipId, Name(p.AssignedInspectorMembershipId),
                p.SubmittedAtUtc, p.CompletedAtUtc)).ToList();
            var planNcrs = (data.PlanNonconformances ?? []).Select(p => new CaseWorkspaceQualityPlanNonconformanceView(
                p.NcrId, p.InspectionId, p.PlanVersionId, null, p.StageCode, p.Category, p.Severity,
                p.Title, p.Status, p.Disposition, p.AssignedToMembershipId, Name(p.AssignedToMembershipId),
                p.ReworkTaskId, p.ReinspectionId, p.CreatedAtUtc)).ToList();
            var planHolds = (data.PlanHolds ?? []).Select(p => new CaseWorkspaceQualityPlanHoldView(
                p.HoldId, p.InspectionId, p.NcrId, p.ScopeKind, p.ScopeId, p.Reason, p.Trigger,
                p.Status, p.AssignedToMembershipId, Name(p.AssignedToMembershipId),
                p.CreatedAtUtc, p.ReleasedAtUtc, p.ReleaseNote)).ToList();
            var summary = new CaseWorkspaceQualitySummaryView(
                inspections.Count,
                inspections.Count(i => i.Verdict == "Pass"),
                inspections.Count(i => i.Verdict == "Fail"),
                inspections.Count(i => i.ReviewStatus == "PendingReview"),
                inspections.Count(i => i.ReviewStatus == "Approved"),
                inspections.Count(i => i.ReviewStatus is "Rejected" or "ChangesRequested"),
                ncrs.Count(n => n.Status is not "Resolved" and not "Closed"),
                inspections, releases, ncrs, holds, planStages, planNcrs, planHolds,
                planNcrs.Count(n => n.Status is not "Closed" and not "Cancelled"),
                planHolds.Count(h => h.Status is not "Released" and not "Cancelled"));
            return CaseWorkspaceSection<CaseWorkspaceQualitySummaryView>.Ok(summary);
        }, ct);
    }

    private async Task<CaseWorkspaceSection<CaseWorkspaceApprovalSummaryView>> LoadApprovalsAsync(
        MembershipContext ctx, Guid caseId, bool isPortal, CancellationToken ct)
    {
        return await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            var data = await store.GetApprovalsAsync(ctx.OrgId, caseId, ct);
            if (isPortal)
            {
                var visible = data.Approvals.Where(a => a.PortalVisible).Select(a => new CaseWorkspaceApprovalView(
                    a.ApprovalId, a.AssetId, a.FileName, a.AssetVersion, a.Decision, a.Reason,
                    null, null, a.CreatedAtUtc, a.ApprovalId == data.PinnedApprovalId, true)).ToList();
                var portalSummary = new CaseWorkspaceApprovalSummaryView(
                    0, visible.Count(a => a.Decision == "Approved"),
                    visible.Count(a => a.Decision == "Rejected"),
                    visible.Any(a => a.IsPinned) ? data.PinnedApprovalId : null,
                    visible, []);
                return CaseWorkspaceSection<CaseWorkspaceApprovalSummaryView>.Ok(portalSummary);
            }
            var ids = data.Approvals.Where(a => a.CreatedByMembershipId.HasValue)
                .Select(a => a.CreatedByMembershipId!.Value)
                .Concat(data.RevisionRequests.Where(r => r.CreatedByMembershipId.HasValue)
                    .Select(r => r.CreatedByMembershipId!.Value))
                .Distinct().ToList();
            var names = ids.Count == 0
                ? new Dictionary<Guid, string>()
                : await store.GetMemberNamesAsync(ctx.OrgId, ids, ct);
            string? Name(Guid? id) => id.HasValue && names.TryGetValue(id.Value, out var n) ? n : null;
            var approvals = data.Approvals.Select(a => new CaseWorkspaceApprovalView(
                a.ApprovalId, a.AssetId, a.FileName, a.AssetVersion, a.Decision, a.Reason,
                a.CreatedByMembershipId, Name(a.CreatedByMembershipId), a.CreatedAtUtc,
                a.ApprovalId == data.PinnedApprovalId, a.PortalVisible)).ToList();
            var requests = data.RevisionRequests.Select(r => new CaseWorkspaceRevisionRequestView(
                r.RequestId, r.AssetId, r.FileName, r.Body, r.Status, r.Tooth,
                r.CreatedByMembershipId, Name(r.CreatedByMembershipId), r.CreatedAtUtc,
                r.ResolvedAtUtc, r.ResolutionNote)).ToList();
            var summary = new CaseWorkspaceApprovalSummaryView(
                requests.Count(r => r.Status == "Open"),
                approvals.Count(a => a.Decision == "Approved"),
                approvals.Count(a => a.Decision == "Rejected"),
                data.PinnedApprovalId, approvals, requests);
            return CaseWorkspaceSection<CaseWorkspaceApprovalSummaryView>.Ok(summary);
        }, ct);
    }

    private async Task<CaseWorkspaceSection<CaseWorkspaceDeliverySummaryView>> LoadDeliveryAsync(
        MembershipContext ctx, Guid caseId, bool isPortal, string caseNumber, string clinicName,
        CancellationToken ct)
    {
        return await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            if (!isPortal && !ctx.Has("shipping.read"))
                return CaseWorkspaceSection<CaseWorkspaceDeliverySummaryView>.Denied();
            var rows = await store.GetShipmentsAsync(ctx.OrgId, caseId, ct);
            if (isPortal)
            {
                if (!ctx.PortalClinicId.HasValue)
                    return CaseWorkspaceSection<CaseWorkspaceDeliverySummaryView>.Denied();
                var clinicId = ctx.PortalClinicId.Value;
                rows = rows.Where(r => r.ClinicId == clinicId).ToList();
            }
            var mapped = rows.Select(r => new ShipmentDetails(
                r.ShipmentId, r.ShipmentNumber, r.CaseId, caseNumber, r.ClinicId, clinicName,
                r.Status, r.Method, r.TrackingRef, r.AddressSnapshot, r.ReceiverName, r.ProofNote,
                r.FailureReason, r.ReturnReason, r.HandedOverAtUtc, r.DeliveredAtUtc, r.CreatedAtUtc)).ToList();
            var latest = rows.OrderByDescending(r => r.UpdatedAtUtc).FirstOrDefault()?.Status;
            return CaseWorkspaceSection<CaseWorkspaceDeliverySummaryView>.Ok(
                new CaseWorkspaceDeliverySummaryView(latest, rows.Count, mapped));
        }, ct);
    }

    private async Task<CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>> LoadFinancialAsync(
        MembershipContext ctx, Guid caseId, bool isPortal, DateOnly today, CancellationToken ct)
    {
        return await CaseWorkspaceSectionRunner.RunAsync(async () =>
        {
            var invoices = new List<CaseWorkspaceInvoiceView>();
            if (isPortal)
            {
                if (!ctx.Has("portal.invoices.read"))
                    return CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Denied();
                var list = await portalBillingService.ListInvoicesAsync(ctx, caseId, null, 1, 50, ct);
                if (list.IsFailure)
                {
                    return list.Error!.Code == "forbidden"
                        ? CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Denied()
                        : CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Failed();
                }
                foreach (var item in list.Value.Items.Take(20))
                {
                    var det = await portalBillingService.GetInvoiceAsync(ctx, item.InvoiceId, ct);
                    if (det.IsFailure)
                    {
                        return det.Error!.Code == "forbidden"
                            ? CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Denied()
                            : CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Failed();
                    }
                    var d = det.Value;
                    invoices.Add(new CaseWorkspaceInvoiceView(
                        d.InvoiceId, d.InvoiceNumber, d.Currency, d.Subtotal, d.DiscountAmount,
                        d.Total, d.PaidAmount, d.Balance, d.Status, d.IssuedAtUtc, d.DueDate,
                        d.CreatedAtUtc, d.Payments.Select(p => new CaseWorkspacePaymentView(
                            p.PaymentId, p.Amount, p.Currency, p.Method, p.Reference, p.CreatedAtUtc)).ToList()));
                }
            }
            else
            {
                if (!ctx.Has("finance.read"))
                    return CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Denied();
                var search = await financeService.SearchAsync(ctx, caseId: caseId, clinicId: null,
                    status: null, page: 1, pageSize: 50, ct: ct);
                if (search.IsFailure)
                {
                    return search.Error!.Code == "forbidden"
                        ? CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Denied()
                        : CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Failed();
                }
                foreach (var item in search.Value.Items.Take(20))
                {
                    var det = await financeService.GetAsync(ctx, item.InvoiceId, ct);
                    if (det.IsFailure)
                    {
                        return det.Error!.Code == "forbidden"
                            ? CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Denied()
                            : CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Failed();
                    }
                    var d = det.Value;
                    invoices.Add(new CaseWorkspaceInvoiceView(
                        d.InvoiceId, d.InvoiceNumber, d.Currency, d.Subtotal, d.DiscountAmount,
                        d.Total, d.PaidAmount, d.Balance, d.Status, d.IssuedAtUtc, d.DueDate,
                        d.CreatedAtUtc, d.Payments.Select(p => new CaseWorkspacePaymentView(
                            p.PaymentId, p.Amount, p.Currency, p.Method, p.Reference, p.CreatedAtUtc)).ToList()));
                }
            }
            return CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView>.Ok(BuildFinancial(invoices, today));
        }, ct);
    }

    private static CaseWorkspaceFinancialSummaryView BuildFinancial(
        IReadOnlyList<CaseWorkspaceInvoiceView> invoices, DateOnly today)
    {
        var totals = invoices.Where(i => i.Status != "Cancelled")
            .GroupBy(i => i.Currency, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new CaseWorkspaceMoneyTotalView(
                g.Key, g.Sum(i => i.Total), g.Sum(i => i.PaidAmount), g.Sum(i => i.Balance)))
            .ToList();
        var overdue = invoices.Count(i => i.Status is "Issued" or "PartiallyPaid"
            && i.Balance > 0 && i.DueDate.HasValue && i.DueDate.Value < today);
        return new CaseWorkspaceFinancialSummaryView(invoices, totals, overdue);
    }

    // ------------------------------------------------------------------
    // Timeline composition (cursor based, visibility filtered server-side)
    // ------------------------------------------------------------------

    private CaseWorkspaceTimelineQuery BuildTimelineQuery(
        MembershipContext ctx, Guid caseId, bool isPortal, DateTimeOffset? cursorTime, int perSourceTake)
    {
        if (isPortal)
        {
            return new CaseWorkspaceTimelineQuery(
                ctx.OrgId, caseId, ctx.MembershipId, ctx.PortalClinicId, true,
                IncludeCaseEvents: true,
                IncludeCaseTaskEvents: false,
                IncludeCaseQualityEvents: false,
                IncludeCaseAssetEvents: false,
                IncludeCollaborationInternal: false,
                IncludeCollaborationClinicVisible: ctx.Has("portal.read"),
                IncludeNotes: true,
                IncludeFiles: true,
                IncludeFilePortalVisibleOnly: true,
                IncludeShipments: true,
                IncludeFinance: ctx.Has("portal.invoices.read"),
                IncludeApprovals: true,
                IncludePrescriptions: true,
                CursorTimeUtc: cursorTime,
                PerSourceTake: perSourceTake);
        }
        return new CaseWorkspaceTimelineQuery(
            ctx.OrgId, caseId, ctx.MembershipId, null, false,
            IncludeCaseEvents: true,
            IncludeCaseTaskEvents: ctx.Has("tasks.read"),
            IncludeCaseQualityEvents: ctx.Has("quality.read"),
            IncludeCaseAssetEvents: ctx.Has("assets.read"),
            IncludeCollaborationInternal: ctx.Has("messages.internal"),
            IncludeCollaborationClinicVisible: ctx.Has("messages.customer"),
            IncludeNotes: ctx.Has("cases.read"),
            IncludeFiles: ctx.Has("assets.read"),
            IncludeFilePortalVisibleOnly: false,
            IncludeShipments: ctx.Has("shipping.read"),
            IncludeFinance: ctx.Has("finance.read"),
            IncludeApprovals: ctx.Has("cases.read"),
            IncludePrescriptions: ctx.Has("cases.read"),
            CursorTimeUtc: cursorTime,
            PerSourceTake: perSourceTake);
    }

    private async Task<CaseWorkspaceTimelinePage> BuildTimelinePageAsync(
        MembershipContext ctx, CaseWorkspaceTimelineQuery query, (long Time, string Id)? cursor,
        int limit, bool isPortal, CancellationToken ct)
    {
        var raw = await store.GetTimelineRowsAsync(query, ct);
        var filtered = new List<CaseWorkspaceTimelineRawRow>(raw.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in raw)
        {
            if (cursor.HasValue)
            {
                var ticks = r.OccurredAtUtc.UtcTicks;
                if (ticks > cursor.Value.Time) continue;
                if (ticks == cursor.Value.Time && string.CompareOrdinal(r.SourceKey, cursor.Value.Id) >= 0) continue;
            }
            if (r.SourceType == "case")
            {
                if (r.EventType.StartsWith("prescription.", StringComparison.Ordinal)
                    || r.EventType is "case.design-approved" or "case.asset-attached" or "case.asset-link")
                    continue;
                if (isPortal)
                {
                    if (!CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction(r.EventType)) continue;
                }
                else if (!CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction(r.EventType, ctx)) continue;
            }
            var visibility = r.Visibility
                ?? (CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction(r.EventType) ? "CLINIC_VISIBLE" : "INTERNAL");
            if (isPortal && visibility != "CLINIC_VISIBLE") continue;
            if (!seen.Add(r.SourceKey)) continue;
            filtered.Add(r);
        }
        var ordered = filtered
            .OrderByDescending(r => r.OccurredAtUtc)
            .ThenByDescending(r => r.SourceKey, StringComparer.Ordinal)
            .ToList();
        var takeCount = Math.Min(ordered.Count, limit + 1);
        var pageRaw = ordered.Take(takeCount).ToList();
        var hasMore = ordered.Count > limit;
        var pageItems = pageRaw.Take(limit).ToList();
        var names = isPortal || pageItems.Count == 0
            ? new Dictionary<Guid, string>()
            : await store.GetMemberNamesAsync(ctx.OrgId,
                pageItems.Where(r => r.ActorMembershipId.HasValue)
                    .Select(r => r.ActorMembershipId!.Value).Distinct().ToList(), ct);
        var items = pageItems.Select(r =>
        {
            var visibility = r.Visibility
                ?? (CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction(r.EventType) ? "CLINIC_VISIBLE" : "INTERNAL");
            var category = r.SourceType == "case"
                ? CaseWorkspaceTimelinePolicy.CategoryOfAction(r.EventType)
                : r.Category;
            var detail = isPortal && r.SourceType == "case"
                ? null
                : Truncate(r.Detail, 200);
            string? actorName = null;
            if (!isPortal && r.ActorMembershipId.HasValue)
                actorName = names.TryGetValue(r.ActorMembershipId.Value, out var n) ? n : null;
            var actorSide = isPortal
                ? (r.IsMine || r.ActorSide == "Clinic" ? "Clinic"
                    : r.ActorMembershipId is null && r.ActorSide is null ? "System" : "Lab")
                : r.ActorSide ?? (r.ActorMembershipId.HasValue ? "Lab" : "System");
            return new CaseWorkspaceTimelineItem(
                r.SourceKey, r.SourceType, r.EventType, category, visibility,
                r.OccurredAtUtc, isPortal ? null : r.ActorMembershipId,
                isPortal ? null : actorName, actorSide, r.IsMine, detail,
                r.RelatedType, r.RelatedId, r.VersionLabel, Describe(r.EventType, detail));
        }).ToList();
        string? nextCursor = null;
        if (hasMore && pageRaw.Count >= limit)
        {
            var last = pageRaw[Math.Min(limit, pageRaw.Count) - 1];
            nextCursor = EncodeCursor(last.OccurredAtUtc, last.SourceKey);
        }
        return new CaseWorkspaceTimelinePage(items, nextCursor, hasMore, limit);
    }

    private static string EncodeCursor(DateTimeOffset occurredAtUtc, string sourceKey)
    {
        var raw = $"{occurredAtUtc.UtcTicks}|{sourceKey}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static bool TryDecodeCursor(string? cursor, out (long Time, string Id)? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(cursor)) return true;
        try
        {
            var raw = cursor.Replace('-', '+').Replace('_', '/');
            raw = raw.PadRight(raw.Length + (4 - raw.Length % 4) % 4, '=');
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(raw));
            var split = decoded.Split('|', 2);
            if (split.Length != 2 || !long.TryParse(split[0], out var ticks) || ticks <= 0
                || string.IsNullOrWhiteSpace(split[1])) return false;
            value = (ticks, split[1]);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static int NormalizeTimelineLimit(int? limit) =>
        Math.Clamp(limit is null or <= 0 ? DefaultTimelineSize : limit.Value, 1, MaxTimelineSize);

    private static string Describe(string eventType, string? detail)
    {
        var label = eventType.Replace('.', ' ').Replace('-', ' ').Replace('_', ' ');
        return string.IsNullOrWhiteSpace(detail) ? label : $"{label}: {detail}";
    }

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var flat = value.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
        while (flat.Contains("  ", StringComparison.Ordinal)) flat = flat.Replace("  ", " ");
        return flat.Length <= max ? flat : $"{flat[..max]}…";
    }

    // ------------------------------------------------------------------
    // Overview, actions, activity
    // ------------------------------------------------------------------

    private static CaseWorkspaceOverviewView BuildOverview(
        string caseStatus, DateOnly? dueDate, DateOnly today, IReadOnlyList<CaseAttentionItem> attention,
        string? customerStatus, bool customerActionRequired, IReadOnlyList<CaseWorkspaceMilestoneView>? milestones,
        CaseWorkspaceProductionSummaryView? production, CaseWorkspaceQualitySummaryView? quality,
        CaseWorkspaceDeliverySummaryView? delivery, string? stageOverride = null)
    {
        var latestInspection = quality?.Inspections.OrderByDescending(i => i.CreatedAtUtc).FirstOrDefault();
        var hasFailedInspection = latestInspection is not null
            && (latestInspection.Verdict == "Fail" || latestInspection.ReviewStatus is "Rejected" or "ChangesRequested");
        var hasOpenRework = production?.Tasks.Any(t => t.Kind == "Rework"
            && t.Status is "Open" or "InProgress" or "Blocked") == true;
        // Portal uses the clinic-safe tracking state only; when tracking is
        // unavailable the stage is explicitly Unknown rather than inferred from
        // internal production/quality data the clinic cannot see.
        var stage = stageOverride ?? CaseWorkspaceDerivation.Stage(
            caseStatus,
            delivery?.Shipments.Select(s => s.Status).ToList(),
            production?.Blocked ?? 0,
            production?.Tasks.Count(t => t.Status is "Open" or "InProgress") ?? 0,
            quality?.Inspections.Count > 0,
            hasFailedInspection,
            hasOpenRework,
            latestInspection?.ReviewStatus == "PendingReview",
            quality?.Inspections.Any(i => i.Verdict == "Pass" && i.ReviewStatus == "Approved") == true);
        return new CaseWorkspaceOverviewView(
            stage, CaseWorkspaceDerivation.DueState(caseStatus, dueDate, today),
            attention.Count, attention.FirstOrDefault()?.Code,
            customerStatus, customerActionRequired, milestones);
    }

    private static IReadOnlyList<CaseWorkspaceActionView> BuildStaffActions(
        MembershipContext ctx, Guid caseId, string status, CaseWorkspacePrescriptionSummaryView? prescription,
        CaseWorkspaceSection<CaseWorkspaceFilesSummaryView> files,
        CaseWorkspaceSection<CaseWorkspaceCollaborationSummaryView> collaboration,
        CaseWorkspaceSection<CaseWorkspaceProductionSummaryView> production,
        CaseWorkspaceSection<CaseWorkspaceQualitySummaryView> quality,
        CaseWorkspaceSection<CaseWorkspaceApprovalSummaryView> approvals,
        CaseWorkspaceSection<CaseWorkspaceDeliverySummaryView> delivery,
        CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView> financial,
        bool orgWritable)
    {
        var actions = new List<CaseWorkspaceActionView>();
        var casePath = $"/org/{ctx.OrgId}/cases/{caseId}";
        var terminal = status is "Completed" or "Cancelled" or "Rejected";
        actions.Add(new("open-case-desk", "navigation", casePath, "secondary"));
        if (status == "Draft" && ctx.Has("cases.update") && orgWritable)
            actions.Add(new("submit-case", "workflow", $"{casePath}#case-status", "primary"));
        if (status == "Submitted" && ctx.Has("orders.approve") && orgWritable)
            actions.Add(new("decide-case", "workflow", $"{casePath}#case-status", "primary"));
        if (status == "Accepted" && ctx.Has("cases.assign") && orgWritable)
            actions.Add(new("assign-case", "workflow", $"{casePath}#case-details", "secondary"));
        if (prescription?.LatestSubmissionId is not null)
            actions.Add(new("open-prescription", "navigation", "#workspace-prescriptions", "secondary"));
        if (ctx.Has("cases.update") && status is "Submitted" or "Accepted"
            && prescription?.LatestSubmissionId is not null && prescription.OpenAmendmentRequestId is null
            && orgWritable)
            actions.Add(new("request-prescription-revision", "workflow",
                $"{casePath}#case-prescriptions", "secondary"));
        if (ctx.Has("assets.upload") && !terminal && orgWritable)
            actions.Add(new("upload-file", "files", "#workspace-files", "primary"));
        if (collaboration.IsAvailable)
            actions.Add(new("open-collaboration", "collaboration", "#workspace-collaboration", "secondary"));
        if (production.IsAvailable)
            actions.Add(new("open-production", "production", "#workspace-production", "secondary"));
        if (quality.IsAvailable)
            actions.Add(new("open-quality", "quality", "#workspace-quality", "secondary"));
        if (approvals.IsAvailable)
            actions.Add(new("open-approvals", "approvals", "#workspace-approvals", "secondary"));
        if (delivery.IsAvailable)
            actions.Add(new("open-delivery", "delivery", "#workspace-delivery", "secondary"));
        if (financial.IsAvailable)
            actions.Add(new("open-financial", "finance", "#workspace-financial", "secondary"));
        actions.Add(new("open-timeline", "timeline", "#workspace-timeline", "ghost"));
        _ = files;
        _ = approvals;
        return actions;
    }

    private static IReadOnlyList<CaseWorkspaceActionView> BuildPortalActions(
        MembershipContext ctx, Guid caseId, string status, CaseWorkspacePrescriptionSummaryView? prescription,
        CaseWorkspaceSection<CaseWorkspaceCollaborationSummaryView> collaboration,
        CaseWorkspaceSection<CaseWorkspaceDeliverySummaryView> delivery,
        CaseWorkspaceSection<CaseWorkspaceFinancialSummaryView> financial,
        bool portalCanWrite)
    {
        var actions = new List<CaseWorkspaceActionView>
        {
            new("open-case", "navigation", $"/portal/cases/{caseId}", "secondary")
        };
        if (prescription?.LatestSubmissionId is { } submissionId)
            actions.Add(new("open-prescription", "navigation",
                $"/portal/prescriptions/submissions/{submissionId}", "secondary"));
        if (prescription?.OpenAmendmentRequestId is { } amendmentId
            && prescription.OpenAmendmentSubmissionId is { } targetSubmissionId
            && ctx.Has("portal.orders.create") && portalCanWrite)
            actions.Add(new("amend-prescription", "workflow",
                $"/portal/prescriptions/submissions/{targetSubmissionId}/amend?amendmentId={amendmentId}",
                "primary"));
        if (ctx.Has("portal.orders.create") && portalCanWrite && status is not ("Completed" or "Cancelled" or "Rejected"))
            actions.Add(new("upload-file", "files", "#portal-workspace-files", "primary"));
        if (collaboration.IsAvailable)
            actions.Add(new("open-collaboration", "collaboration", "#portal-workspace-collaboration", "secondary"));
        if (delivery.IsAvailable)
            actions.Add(new("open-delivery", "delivery", "#portal-workspace-delivery", "secondary"));
        if (financial.IsAvailable)
            actions.Add(new("open-financial", "finance", "#portal-workspace-financial", "secondary"));
        actions.Add(new("open-timeline", "timeline", "#portal-workspace-timeline", "ghost"));
        return actions;
    }

    private async Task<IReadOnlyList<string>> SafeCategoriesAsync(Guid orgId, Guid caseId, CancellationToken ct)
    {
        try { return await store.GetLineCategoriesAsync(orgId, caseId, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return []; }
    }

    private async Task<IReadOnlyDictionary<Guid, string>> SafeMemberNamesAsync(
        Guid orgId, IEnumerable<Guid?> ids, CancellationToken ct)
    {
        try
        {
            var list = ids.Where(id => id.HasValue && id.Value != Guid.Empty)
                .Select(id => id!.Value).Distinct().ToList();
            return list.Count == 0
                ? new Dictionary<Guid, string>()
                : await store.GetMemberNamesAsync(orgId, list, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return new Dictionary<Guid, string>(); }
    }

    private async Task<string?> SafeBranchNameAsync(Guid orgId, Guid? branchId, CancellationToken ct)
    {
        try { return await store.GetBranchNameAsync(orgId, branchId, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; }
    }

    private static string BuildDisplayTitle(IReadOnlyList<CaseLineDetails> lines, string caseNumber)
    {
        var names = lines.Where(l => l.Status == "Active")
            .Select(l => l.SnapshotItemName)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (names.Count == 0) return $"Case {caseNumber}";
        return names.Count <= 2
            ? string.Join(" + ", names)
            : $"{names[0]} + {names[1]} +{names.Count - 2}";
    }

    private static DateTimeOffset ComputeLastActivity(
        DateTimeOffset createdAtUtc, DateTimeOffset? submittedAtUtc, DateTimeOffset? decidedAtUtc,
        CaseWorkspacePrescriptionSummaryView? prescription,
        CaseWorkspaceFilesSummaryView? files,
        CaseWorkspaceCollaborationSummaryView? collaboration,
        CaseWorkspaceProductionSummaryView? production,
        CaseWorkspaceQualitySummaryView? quality,
        CaseWorkspaceApprovalSummaryView? approvals,
        CaseWorkspaceDeliverySummaryView? delivery,
        CaseWorkspaceFinancialSummaryView? financial,
        IReadOnlyList<CaseWorkspaceTimelineItem>? timeline)
    {
        var latest = createdAtUtc;
        void Touch(DateTimeOffset? value)
        {
            if (value.HasValue && value.Value > latest) latest = value.Value;
        }
        Touch(submittedAtUtc);
        Touch(decidedAtUtc);
        if (prescription is not null)
        {
            Touch(prescription.SubmittedAtUtc);
            foreach (var r in prescription.Revisions) Touch(r.SubmittedAtUtc);
        }
        if (files is not null)
            foreach (var f in files.Recent) Touch(f.CreatedAtUtc);
        if (collaboration is not null)
            foreach (var c in collaboration.Recent) Touch(c.LastMessageAtUtc ?? c.UpdatedAtUtc);
        if (production is not null)
        {
            foreach (var t in production.Tasks) Touch(t.CompletedAtUtc ?? t.StartedAtUtc ?? t.CreatedAtUtc);
            foreach (var o in production.RecentOperations) Touch(o.CompletedAtUtc ?? o.StartedAtUtc ?? o.CreatedAtUtc);
        }
        if (quality is not null)
        {
            foreach (var i in quality.Inspections) Touch(i.ReviewedAtUtc ?? i.CreatedAtUtc);
            foreach (var r in quality.Releases) Touch(r.DecidedAtUtc ?? r.RequestedAtUtc);
            foreach (var n in quality.Nonconformances) Touch(n.CreatedAtUtc);
            foreach (var h in quality.ActiveHolds) Touch(h.CreatedAtUtc);
        }
        if (approvals is not null)
        {
            foreach (var a in approvals.Approvals) Touch(a.CreatedAtUtc);
            foreach (var r in approvals.RevisionRequests) Touch(r.ResolvedAtUtc ?? r.CreatedAtUtc);
        }
        if (delivery is not null)
            foreach (var s in delivery.Shipments) Touch(s.DeliveredAtUtc ?? s.HandedOverAtUtc ?? s.CreatedAtUtc);
        if (financial is not null)
        {
            foreach (var i in financial.Invoices)
            {
                Touch(i.IssuedAtUtc ?? i.CreatedAtUtc);
                foreach (var p in i.Payments) Touch(p.CreatedAtUtc);
            }
        }
        if (timeline is not null && timeline.Count > 0) Touch(timeline[0].OccurredAtUtc);
        return latest;
    }

    private static IReadOnlyList<string> ExtractTeeth(PrescriptionSubmissionDetails detail)
    {
        var toothField = detail.Schema.Sections.SelectMany(s => s.Fields)
            .FirstOrDefault(f => string.Equals(f.Binding, PrescriptionBindings.Tooth, StringComparison.Ordinal));
        if (toothField is null || !detail.Values.TryGetValue(toothField.Key, out var raw)) return [];
        var result = new List<string>();
        if (raw.ValueKind == JsonValueKind.Array)
        {
            foreach (var e in raw.EnumerateArray())
                if (e.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(e.GetString()))
                    result.Add(e.GetString()!.Trim());
        }
        else if (raw.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(raw.GetString()))
        {
            result.Add(raw.GetString()!.Trim());
        }
        return result.Distinct(StringComparer.Ordinal).ToList();
    }

    private static IReadOnlyList<CaseWorkspaceHighlightView> ExtractHighlights(
        PrescriptionSubmissionDetails detail, string lang)
    {
        var result = new List<CaseWorkspaceHighlightView>();
        var bindings = new HashSet<string>(StringComparer.Ordinal)
        {
            PrescriptionBindings.Tooth, PrescriptionBindings.ShadeSystem,
            PrescriptionBindings.Shade, PrescriptionBindings.Material,
            PrescriptionBindings.Quantity, PrescriptionBindings.Priority,
            PrescriptionBindings.DueDate
        };
        foreach (var section in detail.Schema.Sections.OrderBy(s => s.Order))
        {
            foreach (var field in section.Fields.OrderBy(f => f.Order))
            {
                if (string.IsNullOrWhiteSpace(field.Binding) || !bindings.Contains(field.Binding)) continue;
                if (!detail.DisplayValues.TryGetValue(field.Key, out var display)
                    || string.IsNullOrWhiteSpace(display)) continue;
                result.Add(new CaseWorkspaceHighlightView(
                    field.Binding, Localize(field.Labels, lang, detail.DefaultLanguage, field.Key), display));
            }
        }
        return result;
    }

    private static string Localize(
        IReadOnlyDictionary<string, string>? map, string lang, string defaultLanguage, string fallback)
    {
        if (map is null) return fallback;
        if (map.TryGetValue(lang, out var exact) && !string.IsNullOrWhiteSpace(exact)) return exact;
        if (map.TryGetValue(defaultLanguage, out var def) && !string.IsNullOrWhiteSpace(def)) return def;
        if (map.TryGetValue("en", out var en) && !string.IsNullOrWhiteSpace(en)) return en;
        if (map.TryGetValue("fa", out var fa) && !string.IsNullOrWhiteSpace(fa)) return fa;
        return map.Values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? fallback;
    }
}
