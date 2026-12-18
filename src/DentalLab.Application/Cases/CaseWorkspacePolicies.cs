// Module 04: pure Case 360 policies (stage/due derivation, explainable attention,
// timeline visibility and permission filtering). No side effects, no fake
// metrics or health scores; every output is derived from persisted facts.

using DentalLab.Application.Identity;

namespace DentalLab.Application.Cases;

public static class CaseWorkspaceSectionRunner
{
    /// <summary>Runs one optional section query without letting its failure break
    /// the whole workspace; callers see a truthful Unavailable state, never an
    /// empty successful section.</summary>
    public static async Task<CaseWorkspaceSection<T>> RunAsync<T>(
        Func<Task<CaseWorkspaceSection<T>>> loader, CancellationToken ct = default)
    {
        try
        {
            var result = await loader();
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return CaseWorkspaceSection<T>.Failed();
        }
    }
}

public static class CaseWorkspaceDerivation
{
    public static string DueState(string caseStatus, DateOnly? dueDate, DateOnly today)
    {
        if (dueDate is null) return "None";
        if (caseStatus is "Completed" or "Cancelled" or "Rejected") return "Closed";
        if (caseStatus == "Draft") return "NotSubmitted";
        if (dueDate.Value < today) return "Overdue";
        if (dueDate.Value <= today.AddDays(3)) return "DueSoon";
        return "OnTrack";
    }

    /// <summary>Operational stage label derived from persisted module states for
    /// grouping only. It never replaces Case.Status or any owning module state.</summary>
    public static string Stage(
        string caseStatus,
        IReadOnlyList<string>? deliveryStatuses = null,
        int blockedTasks = 0,
        int openTasks = 0,
        bool hasInspection = false,
        bool hasFailedInspection = false,
        bool hasOpenRework = false,
        bool hasPendingInspectionReview = false,
        bool hasApprovedInspection = false)
    {
        if (caseStatus == "Draft") return "Draft";
        if (caseStatus == "Submitted") return "AwaitingAcceptance";
        if (caseStatus is "Rejected" or "Cancelled") return "Closed";
        if (deliveryStatuses?.Any(s => s == "Delivered") == true) return "Delivered";
        if (caseStatus == "Completed") return "Completed";
        if (caseStatus != "Accepted") return "Unknown";
        if (blockedTasks > 0) return "ProductionBlocked";
        if (hasFailedInspection || hasOpenRework) return "Rework";
        if (openTasks > 0) return "Production";
        if (hasPendingInspectionReview) return "QualityReview";
        if (hasApprovedInspection) return "ReadyForDispatch";
        if (hasInspection) return "QualityReview";
        return "AcceptedPlanning";
    }
}

public sealed record CaseAttentionContext(
    MembershipContext Ctx,
    Guid CaseId,
    string CaseNumber,
    string CaseStatus,
    DateOnly? DueDate,
    DateOnly Today,
    Guid? AssignedMembershipId,
    bool OrgWritable,
    bool PortalCanWrite,
    CaseWorkspacePrescriptionSummaryView? Prescription,
    CaseWorkspaceFilesSummaryView? Files,
    CaseWorkspaceCollaborationSummaryView? Collaboration,
    CaseWorkspaceProductionSummaryView? Production,
    CaseWorkspaceQualitySummaryView? Quality,
    CaseWorkspaceApprovalSummaryView? Approvals,
    CaseWorkspaceDeliverySummaryView? Delivery,
    CaseWorkspaceFinancialSummaryView? Finance);

public static class CaseAttentionPolicy
{
    public const string High = "High";
    public const string Medium = "Medium";
    public const string Low = "Low";

    public static IReadOnlyList<CaseAttentionItem> Build(CaseAttentionContext c)
    {
        var items = new List<CaseAttentionItem>();
        var isPortal = c.Ctx.PortalClinicId.HasValue;
        var staffSection = isPortal ? "portal-workspace-" : "workspace-";
        var permissions = new HashSet<string>(c.Ctx.Permissions, StringComparer.Ordinal);
        bool Can(string permission) => c.Ctx.IsOwner || permissions.Contains(permission);
        var prefix = isPortal ? "portal-" : "staff-";
        void Add(string code, string category, string priority, string section, string reason,
            Guid? relatedId = null, string? relatedType = null, string? href = null,
            Dictionary<string, string>? parameters = null)
        {
            items.Add(new CaseAttentionItem(code, category, priority, section, reason,
                relatedId, relatedType, href, parameters ?? new Dictionary<string, string>()));
        }

        var openStatus = c.CaseStatus is "Submitted" or "Accepted";
        if (openStatus && c.DueDate is { } due)
        {
            if (due < c.Today)
            {
                var days = c.Today.DayNumber - due.DayNumber;
                Add("case.due-overdue", "case", High, "header",
                    $"Case is {days} day(s) past its due date {due:yyyy-MM-dd}.",
                    href: isPortal ? $"/portal/cases/{c.CaseId}" : $"/org/{c.Ctx.OrgId}/cases/{c.CaseId}",
                    parameters: new() { ["days"] = days.ToString(), ["dueDate"] = due.ToString("yyyy-MM-dd") });
            }
            else if (due <= c.Today.AddDays(3))
            {
                var days = due.DayNumber - c.Today.DayNumber;
                Add("case.due-soon", "case", Medium, "header",
                    $"Case is due within {days} day(s) on {due:yyyy-MM-dd}.",
                    href: isPortal ? $"/portal/cases/{c.CaseId}" : $"/org/{c.Ctx.OrgId}/cases/{c.CaseId}",
                    parameters: new() { ["days"] = days.ToString(), ["dueDate"] = due.ToString("yyyy-MM-dd") });
            }
        }

        if (c.Prescription is { OpenAmendmentRequestId: { } amendmentId } p && p.OpenAmendmentSubmissionId is { } submissionId)
        {
            var href = isPortal && c.PortalCanWrite
                ? $"/portal/prescriptions/submissions/{submissionId}/amend?amendmentId={amendmentId}"
                : isPortal
                    ? $"/portal/prescriptions/submissions/{submissionId}"
                    : $"/org/{c.Ctx.OrgId}/cases/{c.CaseId}#case-prescriptions";
            Add("prescription.amendment-open", "prescription",
                isPortal ? High : Medium, "prescription",
                isPortal
                    ? "The laboratory requested a prescription revision."
                    : "Prescription amendment is waiting for the clinic.",
                amendmentId, "prescription-amendment", href,
                new() { ["submissionId"] = submissionId.ToString(), ["amendmentId"] = amendmentId.ToString() });
        }

        if (c.Collaboration is { UnreadCount: > 0 } collab)
        {
            Add("collaboration.unread", "collaboration", Low, "collaboration",
                $"{collab.UnreadCount} unread conversation(s) require reading.",
                href: isPortal ? "#portal-workspace-collaboration" : "#workspace-collaboration",
                parameters: new() { ["count"] = collab.UnreadCount.ToString() });
        }

        if (c.Delivery is { Shipments.Count: > 0 } delivery)
        {
            var latest = delivery.Shipments.OrderByDescending(s => s.CreatedAtUtc).First();
            if (latest.Status == "Failed")
                Add("delivery.failed", "delivery", High, "delivery",
                    $"Shipment {latest.ShipmentNumber} failed delivery.",
                    latest.ShipmentId, "shipment",
                    isPortal ? "#portal-workspace-delivery" : "#workspace-delivery",
                    new() { ["shipmentNumber"] = latest.ShipmentNumber });
            else if (latest.Status == "Returned")
                Add("delivery.returned", "delivery", Medium, "delivery",
                    $"Shipment {latest.ShipmentNumber} was returned.",
                    latest.ShipmentId, "shipment",
                    isPortal ? "#portal-workspace-delivery" : "#workspace-delivery",
                    new() { ["shipmentNumber"] = latest.ShipmentNumber });
        }

        if (c.Finance is { OverdueInvoiceCount: > 0 } finance)
        {
            Add("finance.invoice-overdue", "finance", isPortal ? Medium : High, "financial",
                $"{finance.OverdueInvoiceCount} overdue invoice(s) have an outstanding balance.",
                href: isPortal ? "#portal-workspace-financial" : "#workspace-financial",
                parameters: new() { ["count"] = finance.OverdueInvoiceCount.ToString() });
        }

        if (!isPortal)
        {
            if (c.CaseStatus == "Submitted" && Can("orders.approve"))
            {
                Add("case.awaiting-acceptance", "case", High, "header",
                    "Case was submitted and awaits laboratory acceptance.",
                    href: $"/org/{c.Ctx.OrgId}/cases/{c.CaseId}#case-status");
            }
            if (c.CaseStatus == "Accepted" && c.AssignedMembershipId is null && Can("cases.assign"))
            {
                Add("case.unassigned", "case", Medium, "header",
                    "Accepted case has no assigned responsible member.",
                    href: $"/org/{c.Ctx.OrgId}/cases/{c.CaseId}#case-details");
            }
            if (c.CaseStatus == "Accepted" && c.OrgWritable && Can("assets.upload")
                && c.Files is { TotalAssets: 0 })
            {
                Add("files.missing-source", "files", Medium, "files",
                    "Accepted case has no linked source files.",
                    href: "#workspace-files");
            }
            if (c.Production is { } production)
            {
                if (production.Blocked > 0)
                {
                    var first = production.Tasks.FirstOrDefault(t => t.Status == "Blocked");
                    Add("production.task-blocked", "production", High, "production",
                        first is null
                            ? $"{production.Blocked} production task(s) are blocked."
                            : $"Task '{first.Title}' is blocked{(string.IsNullOrWhiteSpace(first.StatusNote) ? "." : $": {first.StatusNote}")}",
                        first?.TaskId, "task", "#workspace-production",
                        new() { ["count"] = production.Blocked.ToString(), ["subject"] = first?.Title ?? string.Empty });
                }
                if (production.OverdueOpen > 0)
                {
                    var earliest = production.Tasks
                        .Where(t => t.DueDate.HasValue && t.Status is "Open" or "InProgress" or "Blocked"
                            && t.DueDate.Value < c.Today)
                        .OrderBy(t => t.DueDate).FirstOrDefault();
                    Add("production.task-overdue", "production", Medium, "production",
                        earliest is null
                            ? $"{production.OverdueOpen} open production task(s) are overdue."
                            : $"Task '{earliest.Title}' is past its due date {earliest.DueDate:yyyy-MM-dd}.",
                        earliest?.TaskId, "task", "#workspace-production",
                        new()
                        {
                            ["count"] = production.OverdueOpen.ToString(),
                            ["subject"] = earliest?.Title ?? string.Empty,
                            ["dueDate"] = earliest?.DueDate?.ToString("yyyy-MM-dd") ?? string.Empty
                        });
                }
            }
            if (c.Quality is { } quality)
            {
                var activeHold = quality.ActiveHolds.FirstOrDefault();
                if (quality.ActiveHolds.Count > 0)
                {
                    Add("quality.hold-active", "quality", High, "quality",
                        activeHold is null
                            ? $"{quality.ActiveHolds.Count} active quality hold(s)."
                            : $"Active quality hold: {activeHold.Reason}",
                        activeHold?.HoldId, "quality-hold", "#workspace-quality",
                        new() { ["count"] = quality.ActiveHolds.Count.ToString(), ["subject"] = activeHold?.Reason ?? string.Empty });
                }
                var latestInspection = quality.Inspections.OrderByDescending(i => i.CreatedAtUtc).FirstOrDefault();
                if (latestInspection is not null)
                {
                    var failed = latestInspection.Verdict == "Fail"
                        || latestInspection.ReviewStatus is "Rejected" or "ChangesRequested";
                    if (failed)
                    {
                        var hasOpenRework = c.Production?.Tasks.Any(t =>
                            t.Kind == "Rework" && t.SourceInspectionId == latestInspection.InspectionId
                            && t.Status is "Open" or "InProgress" or "Blocked" or "Completed") == true;
                        var reworkMissing = c.Production is not null && !hasOpenRework;
                        Add(reworkMissing ? "quality.rework-missing" : "quality.inspection-failed",
                            "quality", High, "quality",
                            reworkMissing
                                ? "Failed quality inspection has no rework task yet."
                                : $"Latest inspection failed{(string.IsNullOrWhiteSpace(latestInspection.Reason) ? "." : $": {latestInspection.Reason}")}",
                            latestInspection.InspectionId, "inspection", "#workspace-quality",
                            new() { ["subject"] = latestInspection.Reason ?? string.Empty });
                    }
                    else if (latestInspection.ReviewStatus == "PendingReview")
                    {
                        Add("quality.inspection-pending-review", "quality", Medium, "quality",
                            "Latest quality inspection awaits review.",
                            latestInspection.InspectionId, "inspection", "#workspace-quality");
                    }
                }
                var openNcr = quality.Nonconformances.FirstOrDefault(n => n.Status is not "Resolved" and not "Closed");
                if (openNcr is not null)
                {
                    Add("quality.ncr-open", "quality", Medium, "quality",
                        $"Open nonconformance: {openNcr.Title}",
                        openNcr.NcrId, "nonconformance", "#workspace-quality",
                        new() { ["subject"] = openNcr.Title });
                }
                var pendingRelease = quality.Releases
                    .OrderByDescending(r => r.RequestedAtUtc)
                    .FirstOrDefault();
                if (pendingRelease is not null
                    && pendingRelease.Status is "Pending" or "Rejected" or "Restricted")
                {
                    Add(pendingRelease.Status == "Pending" ? "quality.release-pending" : "quality.release-attention",
                        "quality", pendingRelease.Status == "Restricted" ? High : Medium, "quality",
                        pendingRelease.Status == "Pending"
                            ? "Quality release awaits a decision."
                            : $"Quality release is {pendingRelease.Status}.",
                        pendingRelease.ReleaseId, "quality-release", "#workspace-quality",
                        new() { ["status"] = pendingRelease.Status });
                }
            }
            if (c.Approvals is { } approvals)
            {
                var openRequests = approvals.RevisionRequests.Count(r => r.Status == "Open");
                if (openRequests > 0)
                {
                    Add("approval.revision-pending", "approvals", Medium, "approvals",
                        $"{openRequests} design revision request(s) are still open.",
                        href: "#workspace-approvals",
                        parameters: new() { ["count"] = openRequests.ToString() });
                }
            }
        }

        return items
            .OrderByDescending(i => PriorityRank(i.Priority))
            .ThenBy(i => i.Code, StringComparer.Ordinal)
            .ThenBy(i => i.RelatedId)
            .ToList();
    }

    private static int PriorityRank(string priority) => priority switch
    {
        High => 3,
        Medium => 2,
        Low => 1,
        _ => 0
    };
}

public static class CaseWorkspaceTimelinePolicy
{
    /// <summary>Explicit clinic-visible case event allowlist (history isolation is
    /// enforced before the response is built, never in the browser).</summary>
    public static readonly IReadOnlySet<string> ClinicVisibleCaseActions = new HashSet<string>(StringComparer.Ordinal)
    {
        "case.created", "case.submitted", "case.accepted", "case.rejected", "case.revised",
        "case.cancelled", "case.completed", "case.qc-passed", "case.qc-failed",
        "case.rework-created", "case.operation-started", "case.operation-completed",
        "case.operation-skipped", "case.operation-recorded",
        "case.design-revision-created", "case.review-requested"
    };

    public static bool IsClinicVisibleCaseAction(string action) => ClinicVisibleCaseActions.Contains(action);

    public static bool CanStaffSeeCaseAction(string action, MembershipContext ctx)
    {
        if (action.StartsWith("case.qc-", StringComparison.Ordinal)
            || action.StartsWith("case.quality-release-", StringComparison.Ordinal))
            return ctx.Has("quality.read");
        if (action.StartsWith("case.task-", StringComparison.Ordinal)
            || action.StartsWith("case.operation-", StringComparison.Ordinal)
            || action == "case.rework-created")
            return ctx.Has("tasks.read");
        if (action.StartsWith("case.asset-", StringComparison.Ordinal))
            return ctx.Has("assets.read");
        return ctx.Has("cases.read");
    }

    public static string CategoryOfAction(string action)
    {
        if (action.StartsWith("case.qc-", StringComparison.Ordinal)
            || action.StartsWith("case.quality-release-", StringComparison.Ordinal)
            || action == "case.rework-created") return "quality";
        if (action.StartsWith("case.task-", StringComparison.Ordinal)
            || action.StartsWith("case.operation-", StringComparison.Ordinal)
            || action.StartsWith("case.handoff-", StringComparison.Ordinal)) return "production";
        if (action.StartsWith("case.asset-", StringComparison.Ordinal)) return "files";
        if (action.StartsWith("case.design-", StringComparison.Ordinal)
            || action.StartsWith("case.review-", StringComparison.Ordinal)) return "approvals";
        return "case";
    }
}
