// Feature 37: read-only interactive case tracking. The Case remains the
// submission/decision authority; production, quality, scheduling and shipment
// facts are projected here, never duplicated. Every endpoint method takes the
// caller's MembershipContext and resolves the clinic from the server-side
// portal scope. Unknown source states surface as Unknown/unavailable, never as
// a fabricated success state.

using System.Security.Cryptography;
using System.Text;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Intake.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Notifications.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Reviews;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Files;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Notifications;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Portal;

public sealed class CaseTrackingService(
    ICaseStore cases,
    ICaseLineStore lines,
    ICaseHistoryStore history,
    IProductionTaskStore tasks,
    IQualityInspectionStore inspections,
    IQualityHoldStore holds,
    IShipmentStore shipments,
    ISchedulingStore schedules,
    ICaseAssetLinkStore assetLinks,
    ICaseIntakeStore intake,
    IClinicStore clinics,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    IDentistPortalScopeStore portalScopes,
    ICustomerAccountStore accounts,
    NotificationService notifications,
    INotificationStore notificationStore,
    ReviewService reviewService,
    SupportDeskService supportDesk,
    DentalLab.Application.Collaboration.Ports.ICollaborationStore collabStore,
    IUnitOfWork uow,
    IClock clock) : ICaseTrackingNotifier
{
    private const int MaxTimelineItems = 2000;
    private const int MaxSourceTasks = 200;
    private static readonly TimeSpan StaleAfter = TimeSpan.FromDays(14);

    private sealed record Access(Case Case, string ClinicName, bool CanWrite);

    // ---------------------------------------------------------------------
    // Access and source validation
    // ---------------------------------------------------------------------

    private async Task<Result<Access>> EnsurePortalCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is not { } clinicId)
            return Result<Access>.Fail(Errors.Forbidden(
                "Portal access requires a clinic-scoped membership."));

        // Re-read membership and portal scope on every call. Normal requests
        // already passed the middleware; this second check is the boundary used
        // by the streaming endpoint, where the connection can outlive a role or
        // membership change.
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.Status != MembershipStatus.Active
            || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
            return Result<Access>.Fail(Errors.AuthenticationFailed());
        var scope = await portalScopes.GetByMembershipAsync(ctx.MembershipId, ct);
        if (scope is null || scope.OrgId != ctx.OrgId || scope.ClinicId != clinicId)
            return Result<Access>.Fail(Errors.Forbidden(
                "Portal access requires a clinic-scoped membership."));

        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<Access>.Fail(Errors.Forbidden(
                "This organization is not available; contact the laboratory."));

        var account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
        if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
            return Result<Access>.Fail(Errors.Forbidden(
                "This customer account is closed. Contact the laboratory for assistance."));

        var kase = await cases.GetAsync(caseId, ct);
        // Blind 404: unknown, foreign-tenant and other-clinic ids are identical.
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != clinicId)
            return Result<Access>.Fail(Errors.NotFound("case", caseId.ToString()));

        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<Access>.Fail(Errors.NotFound("case", caseId.ToString()));

        return Result<Access>.Ok(new Access(kase, clinic.Name,
            CustomerAccountPolicy.AllowsPortalWrite(account?.Status)));
    }

    /// <summary>Revalidation seam for a long-lived real-time subscription.</summary>
    public async Task<Result> CanAccessAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        var access = await EnsurePortalCaseAsync(ctx, caseId, ct);
        return access.IsFailure ? Result.Fail(access.Error) : Result.Ok();
    }

    private async Task<Result<Case>> EnsureInternalCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        if (!ctx.Has("cases.read")) return Result<Case>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<Case>.Fail(Errors.NotFound("case", caseId.ToString()));
        return Result<Case>.Ok(kase);
    }

    // ---------------------------------------------------------------------
    // Customer-facing read surface
    // ---------------------------------------------------------------------

    public async Task<Result<CaseTrackingView>> GetMyAsync(
        MembershipContext ctx, Guid caseId, int pageSize, string? cursor,
        string? category, CancellationToken ct = default)
    {
        var access = await EnsurePortalCaseAsync(ctx, caseId, ct);
        if (access.IsFailure) return Result<CaseTrackingView>.Fail(access.Error);
        var view = await BuildViewAsync(access.Value, ctx, pageSize, cursor, category, ct);
        return Result<CaseTrackingView>.Ok(view);
    }

    public async Task<Result<CaseTrackingInternalView>> GetInternalAsync(
        MembershipContext ctx, Guid caseId, int pageSize, string? cursor,
        string? category, CancellationToken ct = default)
    {
        var found = await EnsureInternalCaseAsync(ctx, caseId, ct);
        if (found.IsFailure) return Result<CaseTrackingInternalView>.Fail(found.Error);
        var kase = found.Value;
        var clinic = await clinics.GetAsync(kase.ClinicId, ct);
        var access = new Access(kase, clinic?.Name ?? "?", CanWrite: false);
        var view = await BuildViewAsync(access, ctx, pageSize, cursor, category, ct);
        var diagnostics = await BuildDiagnosticsAsync(ctx.OrgId, kase, view, ct);
        return Result<CaseTrackingInternalView>.Ok(new CaseTrackingInternalView(
            view, kase.Status.ToString(), view.Summary.CustomerStatus, diagnostics));
    }

    private async Task<CaseTrackingView> BuildViewAsync(
        Access access, MembershipContext ctx, int pageSize, string? cursor,
        string? category, CancellationToken ct)
    {
        var kase = access.Case;
        var orgId = kase.OrgId;

        var taskPage = await tasks.SearchAsync(orgId, kase.CaseId, assignedTo: null,
            onlyUnassigned: false, status: null, kind: null, page: 1, pageSize: MaxSourceTasks, ct: ct);
        var taskRows = taskPage.Items.Select(t => new CaseTrackingSourceTask(
            t.TaskId, t.Status.ToString(), t.Kind.ToString(), t.CreatedAtUtc,
            t.StartedAtUtc, t.CompletedAtUtc)).ToList();

        var inspectionRows = (await inspections.ListForCaseAsync(orgId, kase.CaseId, ct))
            .Select(i => new CaseTrackingSourceInspection(
                i.InspectionId, i.Verdict.ToString(), i.ReviewStatus.ToString(),
                i.CreatedAtUtc, i.ReviewedAtUtc))
            .OrderBy(i => i.CreatedAtUtc).ToList();

        var shipmentRows = (await shipments.ListByCaseAsync(orgId, kase.CaseId, ct))
            .Select(s => new CaseTrackingSourceShipment(
                s.ShipmentId, s.ShipmentNumber, s.Status.ToString(), s.CreatedAtUtc,
                s.UpdatedAtUtc, s.HandedOverAtUtc, s.DeliveredAtUtc))
            .ToList();

        var holdRows = new List<QualityHold>();
        holdRows.AddRange(await holds.ListActiveForScopeAsync(orgId, HoldScopeKind.Case, kase.CaseId, ct));
        foreach (var task in taskRows.Where(t => t.Status != "Completed" && t.Status != "Cancelled").Take(50))
            holdRows.AddRange(await holds.ListActiveForScopeAsync(orgId, HoldScopeKind.Task, task.TaskId, ct));

        var allocations = await schedules.ListPublishedAllocationsForCaseAsync(
            orgId, kase.CaseId, ct);

        var eventRows = await history.ListEventsAsync(orgId, kase.CaseId, ct);
        var noteRows = (await history.ListNotesAsync(orgId, kase.CaseId, ct))
            .OrderBy(n => n.CreatedAtUtc).ToList();
        var revisionRows = await history.ListRevisionsAsync(orgId, kase.CaseId, ct);
        var clarificationRows = await intake.ListClarificationsAsync(orgId, kase.CaseId, ct);

        var fileRows = await assetLinks.ListPortalAssetsForCaseAsync(orgId, kase.CaseId, ct);
        var files = fileRows.Select(a => new PortalFile(
            a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.CreatedAtUtc)).ToList();
        var notes = noteRows.Where(n => n.Kind == "Message").Select(n => new PortalNote(
            n.CaseNoteId, n.Body, n.CreatedAtUtc, n.AuthorMembershipId == ctx.MembershipId,
            n.ReplyToNoteId)).ToList();

        var clinicName = access.ClinicName;
        var shipmentsView = (await shipments.ListByCaseAsync(orgId, kase.CaseId, ct))
            .Select(s => new ShipmentDetails(
                s.ShipmentId, s.ShipmentNumber, s.CaseId, kase.CaseNumber, s.ClinicId,
                clinicName, s.Status.ToString(), s.Method?.ToString(), s.TrackingRef,
                s.AddressSnapshot, s.ReceiverName, s.ProofNote, s.FailureReason, s.ReturnReason,
                s.HandedOverAtUtc, s.DeliveredAtUtc, s.CreatedAtUtc))
            .ToList();

        var estimates = BuildEstimate(kase, taskRows, allocations);
        var delay = BuildDelay(kase, estimates.Estimate, shipmentRows);
        var projection = CaseTrackingProjectionBuilder.Build(
            kase, taskRows, inspectionRows, shipmentRows,
            holdRows.Count > 0, estimates.Estimate.Kind == "planned");

        var clarifications = clarificationRows
            .Where(c => c.Status is "Open" or "Answered" or "Resolved")
            .Select(c => new CaseTrackingClarification(
                c.ClarificationId, c.Question, c.Status, c.AskedAtUtc, c.AnsweredAtUtc))
            .ToList();

        var actions = new List<CaseTrackingAction>();
        if (access.CanWrite && kase.Status == CaseStatus.Draft && ctx.Has("portal.orders.create"))
            actions.Add(new CaseTrackingAction("submit-order",
                $"/api/v1/portal/orders/{kase.CaseId}/submit", "POST", true));
        if (access.CanWrite)
        {
            foreach (var c in clarificationRows.Where(c => c.Status == "Open"))
                actions.Add(new CaseTrackingAction("respond-clarification",
                    $"/api/v1/portal/cases/{kase.CaseId}/intake/clarifications/{c.ClarificationId}/respond",
                    "POST", true));
        }
        var actionRequired = actions.Count > 0 || clarificationRows.Any(c => c.Status == "Open");

        var allTimeline = BuildTimeline(kase, eventRows, taskRows, inspectionRows, holdRows,
            shipmentRows, noteRows, fileRows, revisionRows, clarificationRows);
        var statusHistory = BuildStatusHistory(kase, allTimeline, projection.CustomerStatus);
        var timeline = PageTimeline(allTimeline, pageSize, cursor, category);
        var lastVerified = LastVerified(kase, eventRows, taskRows, inspectionRows, holdRows,
            shipmentRows, noteRows, fileRows, revisionRows, clarificationRows);

        var completed = projection.Milestones.Count(m => m.State == CaseTrackingMilestoneStates.Completed);
        var applicable = projection.Milestones.Count(m => m.State != CaseTrackingMilestoneStates.NotApplicable);

        var summary = new CaseTrackingSummary(
            kase.CaseId, kase.CaseNumber, kase.PatientRef, kase.Status.ToString(),
            projection.CustomerStatus, projection.StatusDescriptionKey,
            projection.CurrentMilestoneCode, kase.CreatedAtUtc, kase.SubmittedAtUtc,
            kase.DueDate, kase.Priority.ToString(), lastVerified, actionRequired, actions,
            completed, applicable, projection.ProductionTaskCount,
            projection.CompletedProductionTaskCount, holdRows.Count > 0,
            projection.HasOpenRework, estimates.Estimate, delay);

        var sourceHealth = new CaseTrackingSourceHealth(
            Health(taskRows.Count > 0, lastVerified, kase),
            Health(allocations.Count > 0, allocations.Max(a => a.PublishedAtUtc), kase),
            Health(inspectionRows.Count > 0 || holdRows.Count > 0,
                inspectionRows.Select(i => i.ReviewedAtUtc ?? i.CreatedAtUtc).DefaultIfEmpty()
                    .Max(), kase),
            Health(shipmentRows.Count > 0, shipmentRows.Select(s => s.UpdatedAtUtc).DefaultIfEmpty()
                .Max(), kase),
            lastVerified);

        var items = await BuildItemsAsync(orgId, kase.CaseId, ct);
        return new CaseTrackingView(summary, projection.Milestones, items,
            timeline, statusHistory, estimates.History, files, notes, shipmentsView,
            clarifications, sourceHealth);
    }

    private async Task<IReadOnlyList<CaseTrackingItem>> BuildItemsAsync(
        Guid orgId, Guid caseId, CancellationToken ct)
    {
        var rows = await lines.ListByCaseAsync(orgId, caseId, ct);
        return rows.Select(l => new CaseTrackingItem(
            l.CaseLineId, l.Tooth, l.Shade, l.ShadeSystem, l.Material, l.Quantity,
            l.Status.ToString(), ProductionTracked: l.Status == CaseLineStatus.Active)).ToList();
    }

    private static string Health(bool available, DateTimeOffset? last, Case kase)
    {
        if (!available) return "Unavailable";
        if (last.HasValue && last.Value < DateTimeOffset.UtcNow.Subtract(StaleAfter)
            && kase.Status is CaseStatus.Accepted or CaseStatus.Submitted)
            return "Stale";
        return "Available";
    }

    // ---------------------------------------------------------------------
    // Estimate (published schedule only) and delay
    // ---------------------------------------------------------------------

    private static (CaseTrackingEstimate Estimate, IReadOnlyList<CaseTrackingEstimateVersion> History)
        BuildEstimate(Case kase, IReadOnlyList<CaseTrackingSourceTask> taskRows,
            IReadOnlyList<PublishedCaseAllocation> allocations)
    {
        var active = taskRows.Where(t => t.Status is not ("Completed" or "Cancelled")).ToList();
        var activeIds = active.Select(t => t.TaskId).ToHashSet();
        var current = allocations.Where(a => a.IsCurrentVersion)
            .GroupBy(a => a.Allocation.TaskId)
            .Select(g => g.OrderByDescending(a => a.VersionNumber)
                .ThenByDescending(a => a.PublishedAtUtc).First())
            .ToList();
        var covered = current.Where(a => activeIds.Contains(a.Allocation.TaskId))
            .Select(a => a.Allocation.TaskId).Distinct().ToList();

        CaseTrackingEstimate estimate;
        if (active.Count == 0 && taskRows.Count > 0)
        {
            estimate = new CaseTrackingEstimate("completed",
                taskRows.Max(t => t.CompletedAtUtc), "production", null, null, null, 0, 0);
        }
        else if (active.Count == 0)
        {
            estimate = new CaseTrackingEstimate("unavailable", null, null, null, null,
                "no-active-work", 0, 0);
        }
        else if (covered.Count < active.Count)
        {
            estimate = new CaseTrackingEstimate("unavailable", null, "published-schedule",
                null, current.Select(a => a.PublishedAtUtc).DefaultIfEmpty().Max(),
                "schedule-incomplete", covered.Count, active.Count);
        }
        else
        {
            var versions = current.Where(a => activeIds.Contains(a.Allocation.TaskId))
                .GroupBy(a => (a.PlanId, a.VersionId)).ToList();
            var end = current.Where(a => activeIds.Contains(a.Allocation.TaskId))
                .Max(a => a.Allocation.EndUtc);
            estimate = new CaseTrackingEstimate("planned", end, "published-schedule",
                string.Join(", ", versions.Select(v => $"v{v.First().VersionNumber}").Distinct()),
                current.Where(a => activeIds.Contains(a.Allocation.TaskId))
                    .Max(a => a.PublishedAtUtc),
                null, covered.Count, active.Count);
        }

        var history = allocations.GroupBy(a => a.VersionId).Select(g =>
        {
            var rows = g.ToList();
            var coveredIds = rows.Where(a => activeIds.Contains(a.Allocation.TaskId))
                .Select(a => a.Allocation.TaskId).Distinct().ToList();
            var planned = coveredIds.Count == 0 ? (DateTimeOffset?)null
                : rows.Where(a => activeIds.Contains(a.Allocation.TaskId))
                    .Max(a => a.Allocation.EndUtc);
            return new CaseTrackingEstimateVersion(
                rows[0].VersionId.ToString(), rows[0].VersionNumber, rows[0].PlanName,
                rows[0].PublishedAtUtc, planned, coveredIds.Count, activeIds.Count,
                rows.All(r => r.IsCurrentVersion), coveredIds.Count == activeIds.Count);
        }).OrderByDescending(v => v.VersionNumber).Take(12).ToList();

        return (estimate, history);
    }

    private CaseTrackingDelay? BuildDelay(Case kase, CaseTrackingEstimate estimate,
        IReadOnlyList<CaseTrackingSourceShipment> shipmentRows)
    {
        var latestShipment = shipmentRows.OrderByDescending(s => s.UpdatedAtUtc)
            .ThenByDescending(s => s.ShipmentId).FirstOrDefault();
        if (latestShipment is { Status: "Failed" or "Returned" }
            && kase.Status != CaseStatus.Cancelled)
        {
            return new CaseTrackingDelay("delivery-issue", "shipment", true, kase.DueDate,
                estimate.Kind == "planned" ? estimate.PlannedCompletionUtc : null,
                latestShipment.UpdatedAtUtc, null);
        }
        if (kase.Status is CaseStatus.Cancelled or CaseStatus.Rejected) return null;

        if (kase.Status == CaseStatus.Completed && latestShipment is { Status: "Delivered" })
            return null;

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (kase.DueDate is { } due && due < today)
        {
            return new CaseTrackingDelay("target-date-exceeded", "case-due-date", true,
                due, estimate.Kind == "planned" ? estimate.PlannedCompletionUtc : null,
                clock.UtcNow, null);
        }

        if (kase.DueDate is { } target && estimate.Kind == "planned"
            && estimate.PlannedCompletionUtc is { } planned)
        {
            var targetEnd = new DateTimeOffset(target.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
            if (planned > targetEnd)
            {
                return new CaseTrackingDelay("schedule-later-than-target", "schedule", true,
                    target, planned, estimate.SourceUpdatedAtUtc ?? clock.UtcNow, null);
            }
        }
        return null;
    }

    // ---------------------------------------------------------------------
    // Timeline, status history, diagnostics
    // ---------------------------------------------------------------------

    private static readonly IReadOnlyDictionary<string, (string Kind, string Category, string TitleKey)>
        CaseEventMap = new Dictionary<string, (string, string, string)>(StringComparer.Ordinal)
        {
            ["case.created"] = ("case.created", "submission", "trkEvtCaseCreated"),
            ["case.submitted"] = ("case.submitted", "submission", "trkEvtSubmitted"),
            ["case.accepted"] = ("case.accepted", "status", "trkEvtAccepted"),
            ["case.rejected"] = ("case.rejected", "status", "trkEvtRejected"),
            ["case.revised"] = ("case.revised", "status", "trkEvtRevised"),
            ["case.cancelled"] = ("case.cancelled", "status", "trkEvtCancelled"),
            ["case.completed"] = ("case.completed", "status", "trkEvtCompleted"),
            ["case.qc-passed"] = ("quality.passed", "quality", "trkEvtQcPassed"),
            ["case.qc-failed"] = ("quality.failed", "quality", "trkEvtQcFailed"),
            ["case.rework-created"] = ("production.rework", "production", "trkEvtRework"),
            ["case.operation-started"] = ("production.operation-started", "production", "trkEvtOperationStarted"),
            ["case.operation-completed"] = ("production.operation-completed", "production", "trkEvtOperationCompleted"),
            ["case.operation-skipped"] = ("production.operation-skipped", "production", "trkEvtOperationSkipped"),
            ["case.operation-recorded"] = ("production.operation-recorded", "production", "trkEvtOperationRecorded"),
            ["case.design-approved"] = ("design.approved", "status", "trkEvtDesignApproved"),
            ["case.design-revision-created"] = ("design.revision", "customer-action", "trkEvtDesignRevision"),
            ["case.review-requested"] = ("design.review-requested", "customer-action", "trkEvtReviewRequested")
        };

    private static List<CaseTrackingTimelineItem> BuildTimeline(
        Case kase, IReadOnlyList<CaseEvent> events, IReadOnlyList<CaseTrackingSourceTask> taskRows,
        IReadOnlyList<CaseTrackingSourceInspection> inspectionRows, IReadOnlyList<QualityHold> holdRows,
        IReadOnlyList<CaseTrackingSourceShipment> shipmentRows, IReadOnlyList<CaseNote> noteRows,
        IReadOnlyList<DigitalAsset> fileRows, IReadOnlyList<CaseRevision> revisionRows,
        IReadOnlyList<Domain.Intake.CaseIntakeClarification> clarificationRows)
    {
        var items = new List<CaseTrackingTimelineItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(string sourceId, string kind, string category, string titleKey,
            DateTimeOffset occurred, DateTimeOffset? recorded = null)
        {
            if (!seen.Add(sourceId)) return;
            items.Add(new CaseTrackingTimelineItem(
                Opaque(sourceId), kind, category, titleKey, occurred, recorded ?? occurred,
                Detail: null, RelatedType: null, RelatedId: null));
        }

        foreach (var e in events)
        {
            if (!CaseEventMap.TryGetValue(e.Action, out var map)) continue;
            Add($"event:{e.CaseEventId:N}", map.Kind, map.Category, map.TitleKey,
                e.CreatedAtUtc);
        }

        // Aggregate production milestones only: task titles are internal.
        var activeTasks = taskRows.Where(t => t.Status != "Cancelled").ToList();
        var started = activeTasks.Where(t => t.StartedAtUtc.HasValue)
            .OrderBy(t => t.StartedAtUtc).FirstOrDefault();
        if (started?.StartedAtUtc is { } startedAt)
            Add($"task:{started.TaskId:N}:started", "production.started", "production",
                "trkEvtProductionStarted", startedAt);
        if (activeTasks.Count > 0 && activeTasks.All(t => t.Status == "Completed"))
        {
            var completed = activeTasks.Max(t => t.CompletedAtUtc);
            if (completed is { } completedAt)
                Add($"production-completed:{kase.CaseId:N}",
                    "production.completed", "production", "trkEvtProductionCompleted", completedAt);
        }

        foreach (var i in inspectionRows)
        {
            if (i.ReviewStatus == "Approved" && i.ReviewedAtUtc is { } reviewed)
                Add($"inspection:{i.InspectionId:N}:approved", "quality.approved", "quality",
                    "trkEvtInspectionApproved", reviewed);
            else if (i.ReviewStatus is "Rejected" or "ChangesRequested" && i.ReviewedAtUtc is { } rejected)
                Add($"inspection:{i.InspectionId:N}:rejected", "quality.failed", "quality",
                    "trkEvtQcFailed", rejected);
        }

        foreach (var h in holdRows.OrderBy(h => h.CreatedAtUtc))
            Add($"hold:{h.HoldId:N}", "quality.hold", "quality", "trkEvtQualityHold",
                h.CreatedAtUtc);

        foreach (var s in shipmentRows.OrderBy(s => s.CreatedAtUtc))
        {
            Add($"shipment:{s.ShipmentId:N}:prepared", "shipment.prepared", "delivery",
                "trkEvtShipmentPrepared", s.CreatedAtUtc);
            if (s.HandedOverAtUtc is { } handed)
                Add($"shipment:{s.ShipmentId:N}:handed", "shipment.dispatched", "delivery",
                    "trkEvtDispatched", handed);
            if (s.DeliveredAtUtc is { } delivered)
                Add($"shipment:{s.ShipmentId:N}:delivered", "shipment.delivered", "delivery",
                    "trkEvtDelivered", delivered);
            if (s.Status is "Failed" or "Returned")
                Add($"shipment:{s.ShipmentId:N}:issue", "shipment.issue", "delivery",
                    "trkEvtDeliveryIssue", s.UpdatedAtUtc);
        }

        foreach (var n in noteRows.Where(n => n.Kind == "Message"))
            Add($"note:{n.CaseNoteId:N}", "comment", "messages", "trkEvtComment", n.CreatedAtUtc);

        foreach (var a in fileRows)
            Add($"asset:{a.AssetId:N}", "document", "documents", "trkEvtDocument", a.CreatedAtUtc);

        foreach (var c in clarificationRows)
        {
            Add($"clarification:{c.ClarificationId:N}:asked", "clarification.asked",
                "customer-action", "trkEvtClarificationAsked", c.AskedAtUtc);
            if (c.AnsweredAtUtc is { } answered)
                Add($"clarification:{c.ClarificationId:N}:answered", "clarification.answered",
                    "customer-action", "trkEvtClarificationAnswered", answered);
        }

        // Immutable revisions fill legacy gaps when no case.revised event exists.
        var revisedTimes = events.Where(e => e.Action == "case.revised")
            .Select(e => e.CreatedAtUtc).ToList();
        foreach (var r in revisionRows)
        {
            if (revisedTimes.Any(t => Math.Abs((t - r.CreatedAtUtc).TotalSeconds) <= 2)) continue;
            Add($"revision:{r.CaseRevisionId:N}", "case.revision", "status",
                "trkEvtCaseUpdated", r.CreatedAtUtc);
        }

        return items.OrderBy(i => i.OccurredAtUtc)
            .ThenBy(i => Rank(i.Category, i.Kind))
            .ThenBy(i => i.Id, StringComparer.Ordinal)
            .Take(MaxTimelineItems)
            .ToList();
    }

    private static IReadOnlyList<CaseTrackingStatusTransition> BuildStatusHistory(
        Case kase, IReadOnlyList<CaseTrackingTimelineItem> timeline, string currentStatus)
    {
        var list = new List<CaseTrackingStatusTransition>();
        string? previous = null;
        foreach (var item in timeline)
        {
            var next = StatusAfter(item.Kind);
            if (next is null || next == previous) continue;
            list.Add(new CaseTrackingStatusTransition(item.Id, previous, next,
                SourceOf(item.Kind), item.OccurredAtUtc, item.RecordedAtUtc));
            previous = next;
        }
        if (list.Count == 0 || list[^1].ToCode != currentStatus)
        {
            var at = kase.SubmittedAtUtc ?? kase.CreatedAtUtc;
            list.Add(new CaseTrackingStatusTransition(Opaque($"current:{kase.CaseId:N}"),
                previous, currentStatus, "projection", at, at));
        }
        return list;
    }

    private static string? StatusAfter(string kind) => kind switch
    {
        "case.created" => CaseTrackingStatuses.Draft,
        "case.submitted" => CaseTrackingStatuses.Received,
        "case.accepted" => CaseTrackingStatuses.Preparing,
        "case.rejected" => CaseTrackingStatuses.Rejected,
        "case.cancelled" => CaseTrackingStatuses.Cancelled,
        "case.completed" => CaseTrackingStatuses.ReadyForDispatch,
        "production.started" or "production.operation-started" => CaseTrackingStatuses.InProduction,
        "production.rework" => CaseTrackingStatuses.Rework,
        "production.completed" => CaseTrackingStatuses.Finishing,
        "quality.failed" => CaseTrackingStatuses.Rework,
        "quality.passed" or "quality.approved" => CaseTrackingStatuses.ReadyForDispatch,
        "quality.hold" => CaseTrackingStatuses.OnHold,
        "shipment.dispatched" => CaseTrackingStatuses.Dispatched,
        "shipment.delivered" => CaseTrackingStatuses.Delivered,
        "shipment.issue" => null,
        _ => null
    };

    private static string SourceOf(string kind) =>
        kind.StartsWith("case.", StringComparison.Ordinal) ? "case"
        : kind.StartsWith("production.", StringComparison.Ordinal) ? "production"
        : kind.StartsWith("quality.", StringComparison.Ordinal) ? "quality"
        : kind.StartsWith("shipment.", StringComparison.Ordinal) ? "shipment"
        : "case";

    private static int Rank(string category, string kind) => kind switch
    {
        _ when kind.StartsWith("case.", StringComparison.Ordinal) => 10,
        _ when kind.StartsWith("production.", StringComparison.Ordinal) => 20,
        _ when kind.StartsWith("quality.", StringComparison.Ordinal) => 30,
        _ when kind.StartsWith("shipment.", StringComparison.Ordinal) => 40,
        "comment" => 50,
        "document" => 60,
        _ when category == "customer-action" => 70,
        _ => 80
    };

    private static CaseTrackingTimelinePage PageTimeline(
        IReadOnlyList<CaseTrackingTimelineItem> all, int pageSize, string? cursor, string? category)
    {
        pageSize = Math.Clamp(pageSize <= 0 ? 25 : pageSize, 1, 100);
        IEnumerable<CaseTrackingTimelineItem> query = all;
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(i => string.Equals(i.Category, category, StringComparison.Ordinal));

        if (TryDecodeCursor(cursor, out var after))
            query = query.Where(i => Compare(i, after) > 0);

        var page = query.Take(pageSize + 1).ToList();
        var hasMore = page.Count > pageSize;
        if (hasMore) page = page.Take(pageSize).ToList();
        var next = hasMore && page.Count > 0 ? EncodeCursor(page[^1]) : null;
        return new CaseTrackingTimelinePage(page, next, hasMore, pageSize, "oldest-first");
    }

    private static int Compare(CaseTrackingTimelineItem item, (long Ticks, int Rank, string Id) after)
    {
        var ticks = item.OccurredAtUtc.UtcTicks.CompareTo(after.Ticks);
        if (ticks != 0) return ticks;
        var rank = Rank(item.Category, item.Kind).CompareTo(after.Rank);
        if (rank != 0) return rank;
        return string.CompareOrdinal(item.Id, after.Id);
    }

    private static string EncodeCursor(CaseTrackingTimelineItem item)
    {
        var raw = $"{item.OccurredAtUtc.UtcTicks}|{Rank(item.Category, item.Kind)}|{item.Id}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static bool TryDecodeCursor(string? cursor, out (long Ticks, int Rank, string Id) value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(cursor)) return false;
        try
        {
            var raw = cursor.Replace('-', '+').Replace('_', '/');
            raw = raw.PadRight(raw.Length + (4 - raw.Length % 4) % 4, '=');
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(raw)).Split('|');
            if (parts.Length != 3 || !long.TryParse(parts[0], out var ticks)
                || !int.TryParse(parts[1], out var rank)) return false;
            value = (ticks, rank, parts[2]);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string Opaque(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash)[..24].ToLowerInvariant();
    }

    private static DateTimeOffset? LastVerified(
        Case kase, IReadOnlyList<CaseEvent> events, IReadOnlyList<CaseTrackingSourceTask> tasks,
        IReadOnlyList<CaseTrackingSourceInspection> inspections, IReadOnlyList<QualityHold> holds,
        IReadOnlyList<CaseTrackingSourceShipment> shipments, IReadOnlyList<CaseNote> notes,
        IReadOnlyList<DigitalAsset> files, IReadOnlyList<CaseRevision> revisions,
        IReadOnlyList<Domain.Intake.CaseIntakeClarification> clarifications)
    {
        var points = new List<DateTimeOffset> { kase.CreatedAtUtc };
        if (kase.SubmittedAtUtc is { } submitted) points.Add(submitted);
        if (kase.DecidedAtUtc is { } decided) points.Add(decided);
        points.AddRange(events.Select(e => e.CreatedAtUtc));
        points.AddRange(tasks.SelectMany(t => new[] { t.CreatedAtUtc, t.StartedAtUtc, t.CompletedAtUtc }
            .Where(v => v.HasValue).Select(v => v!.Value)));
        points.AddRange(inspections.SelectMany(i => new[] { i.CreatedAtUtc, i.ReviewedAtUtc }
            .Where(v => v.HasValue).Select(v => v!.Value)));
        points.AddRange(holds.Select(h => h.CreatedAtUtc));
        points.AddRange(shipments.Select(s => s.UpdatedAtUtc));
        points.AddRange(notes.Select(n => n.CreatedAtUtc));
        points.AddRange(files.Select(f => f.CreatedAtUtc));
        points.AddRange(revisions.Select(r => r.CreatedAtUtc));
        points.AddRange(clarifications.SelectMany(c => new[]
        {
            c.AskedAtUtc, c.AnsweredAtUtc, c.ResolvedAtUtc
        }.Where(v => v.HasValue).Select(v => v!.Value)));
        return points.Max();
    }

    private async Task<List<CaseTrackingDiagnostic>> BuildDiagnosticsAsync(
        Guid orgId, Case kase, CaseTrackingView view, CancellationToken ct)
    {
        var diagnostics = new List<CaseTrackingDiagnostic>();
        var events = await history.ListEventsAsync(orgId, kase.CaseId, ct);
        foreach (var e in events)
        {
            var visible = CaseEventMap.ContainsKey(e.Action);
            diagnostics.Add(new CaseTrackingDiagnostic("case", e.Action,
                visible ? "CustomerVisible" : "InternalOnly", e.CreatedAtUtc, visible, e.CaseEventId));
        }
        var notes = await history.ListNotesAsync(orgId, kase.CaseId, ct);
        foreach (var n in notes)
        {
            var visible = n.Kind == "Message";
            diagnostics.Add(new CaseTrackingDiagnostic("note", n.Kind,
                visible ? "CustomerVisible" : "InternalOnly", n.CreatedAtUtc, visible, n.CaseNoteId));
        }
        var links = await assetLinks.ListLinksAsync(orgId, kase.CaseId, ct);
        foreach (var l in links)
            diagnostics.Add(new CaseTrackingDiagnostic("asset", "case.asset-link",
                l.PortalVisible ? "CustomerVisible" : "InternalOnly", l.CreatedAtUtc,
                l.PortalVisible, l.AssetId));
        return diagnostics.OrderByDescending(d => d.OccurredAtUtc).Take(200).ToList();
    }

    // ---------------------------------------------------------------------
    // Portal updates (in-app tracking notifications)
    // ---------------------------------------------------------------------

    public async Task<Result<CaseTrackingUpdatePage>> ListUpdatesAsync(
        MembershipContext ctx, int take, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is not { } clinicId)
            return Result<CaseTrackingUpdatePage>.Fail(Errors.Forbidden());
        var account = await accounts.GetByClinicAsync(ctx.OrgId, clinicId, ct);
        if (!CustomerAccountPolicy.AllowsPortalRead(account?.Status))
            return Result<CaseTrackingUpdatePage>.Fail(Errors.Forbidden(
                "This customer account is closed. Contact the laboratory for assistance."));
        take = Math.Clamp(take <= 0 ? 20 : take, 1, 50);
        var types = NotificationEvents.Tracking.Concat(NotificationEvents.Collaboration).ToList();
        var rows = await notificationStore.ListForRecipientTypesAsync(
            ctx.OrgId, ctx.UserId, types, take, ct);
        var caseNumbers = new Dictionary<Guid, string>();
        foreach (var caseId in rows.Where(r => r.CaseId.HasValue)
            .Select(r => r.CaseId!.Value).Distinct())
        {
            var kase = await cases.GetAsync(caseId, ct);
            if (kase is not null && kase.OrgId == ctx.OrgId && kase.ClinicId == clinicId)
                caseNumbers[caseId] = kase.CaseNumber;
        }
        var items = new List<CaseTrackingUpdate>();
        foreach (var r in rows)
        {
            if (!caseNumbers.ContainsKey(r.CaseId ?? Guid.Empty)) continue;
            if (NotificationEvents.Collaboration.Contains(r.EventType)
                && !await IsCollaborationVisibleAsync(ctx, r, ct)) continue;
            string? number = r.CaseId is { } cid && caseNumbers.TryGetValue(cid, out var n) ? n : null;
            items.Add(new CaseTrackingUpdate(
                r.NotificationId, r.EventType, r.CaseId, number, r.CreatedAtUtc, r.ReadAtUtc));
        }
        return Result<CaseTrackingUpdatePage>.Ok(new CaseTrackingUpdatePage(items,
            await notificationStore.CountUnreadForRecipientTypesAsync(
                ctx.OrgId, ctx.UserId, types, ct)));
    }

    /// <summary>Feature 39: collaboration rows are visible only while the
    /// underlying resource is still shared with the clinic.</summary>
    private async Task<bool> IsCollaborationVisibleAsync(
        MembershipContext ctx, Notification row,
        CancellationToken ct)
    {
        if (row.ResourceType == "review-session" && row.ResourceId.HasValue)
            return await reviewService.CanAccessSessionAsync(ctx, row.ResourceId.Value, ct);
        if (row.ResourceType == "ticket" && row.ResourceId.HasValue)
            return await supportDesk.CanAccessTicketAsync(ctx, row.ResourceId.Value, ct);
        if (row.ResourceType == "collab-conversation" && row.ResourceId.HasValue)
        {
            // Internal discussions never surface in clinic updates; clinic-visible
            // rows stay gated by the portal's own clinic scope.
            if (ctx.PortalClinicId is not { } clinicId) return false;
            var conversation = await collabStore.GetConversationAsync(ctx.OrgId, row.ResourceId.Value, ct);
            return conversation is not null && conversation.OrgId == ctx.OrgId
                && conversation.VisibilityScope == DentalLab.Domain.Collaboration.ConversationVisibilities.ClinicVisible
                && conversation.ClinicId == clinicId;
        }
        return true;
    }

    public async Task<Result> MarkUpdateReadAsync(
        MembershipContext ctx, Guid notificationId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result.Fail(Errors.Forbidden());
        var row = await notificationStore.GetAsync(notificationId, ct);
        if (row is null || row.OrgId != ctx.OrgId || row.RecipientUserId != ctx.UserId
            || !(NotificationEvents.Tracking.Contains(row.EventType)
                || NotificationEvents.Collaboration.Contains(row.EventType)))
            return Result.Fail(Errors.NotFound("notification", notificationId.ToString()));
        if (row.ReadAtUtc is null)
        {
            row.ReadAtUtc = clock.UtcNow;
            await uow.SaveChangesAsync(ct);
        }
        return Result.Ok();
    }

    // ---------------------------------------------------------------------
    // Notification integration (called by owner-domain services and monitor)
    // ---------------------------------------------------------------------

    private static readonly IReadOnlySet<string> NotifiedCaseActions = new HashSet<string>(StringComparer.Ordinal)
    {
        "case.accepted", "case.rejected", "case.cancelled", "case.completed",
        "case.revised", "case.qc-passed", "case.qc-failed", "case.rework-created"
    };

    public async Task CaseEventAsync(Guid orgId, Guid clinicId, Guid caseId,
        Guid caseEventId, string action, CancellationToken ct = default)
    {
        if (!NotifiedCaseActions.Contains(action)) return;
        if (!await PortalAccountActiveAsync(orgId, clinicId, ct)) return;
        await CreateForPortalUsersAsync(orgId, clinicId, caseId, NotificationEvents.TrackingUpdate,
            caseEventId.ToString("N"), ct);
    }

    public async Task LabReplyAsync(Guid orgId, Guid clinicId, Guid caseId, Guid noteId,
        CancellationToken ct = default)
    {
        if (!await PortalAccountActiveAsync(orgId, clinicId, ct)) return;
        await CreateForPortalUsersAsync(orgId, clinicId, caseId, NotificationEvents.TrackingReply,
            noteId.ToString("N"), ct);
    }

    public async Task CustomerCommentAsync(MembershipContext ctx, Case kase, Guid noteId,
        CancellationToken ct = default)
    {
        var membershipId = kase.AssignedMembershipId ?? kase.CreatedByMembershipId;
        if (membershipId == Guid.Empty) return;
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != MembershipStatus.Active
            || member.UserId == Guid.Empty || member.UserId == ctx.UserId) return;
        _ = await notifications.CreateAsync(ctx.OrgId, member.UserId,
            NotificationEvents.TrackingCustomerComment, "case", "case", kase.CaseId,
            kase.CaseId, ctx.MembershipId, ct,
            dedupeKey: $"{NotificationEvents.TrackingCustomerComment}:case:{noteId:N}:{member.UserId:N}");
        await uow.SaveChangesAsync(ct);
    }

    private async Task<bool> PortalAccountActiveAsync(Guid orgId, Guid clinicId, CancellationToken ct)
    {
        var account = await accounts.GetByClinicAsync(orgId, clinicId, ct);
        return CustomerAccountPolicy.AllowsPortalRead(account?.Status);
    }

    private async Task CreateForPortalUsersAsync(Guid orgId, Guid clinicId, Guid caseId,
        string eventType, string uniquePart, CancellationToken ct)
    {
        var scopes = await portalScopes.ListByClinicAsync(orgId, clinicId, ct);
        var recipients = new HashSet<Guid>();
        foreach (var scope in scopes)
        {
            var member = await memberships.GetAsync(scope.MembershipId, ct);
            if (member is null || member.OrgId != orgId
                || member.Status != MembershipStatus.Active || member.UserId == Guid.Empty)
                continue;
            recipients.Add(member.UserId);
        }
        foreach (var userId in recipients)
        {
            _ = await notifications.CreateAsync(orgId, userId, eventType, "case", "case",
                caseId, caseId, actorMembershipId: null, ct,
                dedupeKey: $"{eventType}:case:{caseId:N}:{uniquePart}:{userId:N}");
        }
        if (recipients.Count > 0) await uow.SaveChangesAsync(ct);
    }

    /// <summary>Evaluate the delay episode for one case and create idempotent
    /// in-app notifications. Called by the bounded monitor and by tests; it does
    /// not mutate any Case/production/shipment state.</summary>
    public async Task<int> EvaluateDelayNotificationsAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != orgId) return 0;
        if (!await PortalAccountActiveAsync(orgId, kase.ClinicId, ct)) return 0;

        var taskRows = (await tasks.SearchAsync(orgId, caseId, assignedTo: null,
            onlyUnassigned: false, status: null, kind: null, page: 1,
            pageSize: MaxSourceTasks, ct: ct)).Items.Select(t => new CaseTrackingSourceTask(
            t.TaskId, t.Status.ToString(), t.Kind.ToString(), t.CreatedAtUtc,
            t.StartedAtUtc, t.CompletedAtUtc)).ToList();
        var inspectionRows = (await inspections.ListForCaseAsync(orgId, caseId, ct))
            .Select(i => new CaseTrackingSourceInspection(i.InspectionId, i.Verdict.ToString(),
                i.ReviewStatus.ToString(), i.CreatedAtUtc, i.ReviewedAtUtc)).ToList();
        var shipmentRows = (await shipments.ListByCaseAsync(orgId, caseId, ct))
            .Select(s => new CaseTrackingSourceShipment(s.ShipmentId, s.ShipmentNumber,
                s.Status.ToString(), s.CreatedAtUtc, s.UpdatedAtUtc, s.HandedOverAtUtc,
                s.DeliveredAtUtc)).ToList();
        var holdRows = await holds.ListActiveForScopeAsync(orgId, HoldScopeKind.Case, caseId, ct);
        var allocations = await schedules.ListPublishedAllocationsForCaseAsync(orgId, caseId, ct);
        var estimate = BuildEstimate(kase, taskRows, allocations).Estimate;
        var delay = BuildDelay(kase, estimate, shipmentRows);

        if (delay is not null)
        {
            var fingerprint = $"{delay.Category}:{delay.TargetDate?.ToString("yyyyMMdd") ?? "none"}:{delay.PlannedCompletionUtc?.UtcTicks ?? 0}";
            await CreateForPortalUsersAsync(orgId, kase.ClinicId, caseId,
                NotificationEvents.TrackingDelay, fingerprint, ct);
            return 1;
        }

        var latest = await notificationStore.ListForCaseTypesAsync(orgId, caseId,
            [NotificationEvents.TrackingDelay, NotificationEvents.TrackingDelayResolved], 1, ct);
        if (latest.Count > 0 && latest[0].EventType == NotificationEvents.TrackingDelay)
        {
            await CreateForPortalUsersAsync(orgId, kase.ClinicId, caseId,
                NotificationEvents.TrackingDelayResolved,
                latest[0].NotificationId.ToString("N"), ct);
            return 1;
        }
        return 0;
    }
}
