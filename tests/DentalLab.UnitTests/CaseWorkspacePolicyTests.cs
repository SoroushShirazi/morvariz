// Module 04: unit tests for pure Case 360 workspace policies. No database,
// no mocks of domain workflows: derivation, attention explainability, section
// partial-availability states and timeline visibility rules are exercised
// directly.

using DentalLab.Application.Cases;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Identity;

namespace DentalLab.UnitTests;

public sealed class CaseWorkspacePolicyTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid MembershipId = Guid.NewGuid();
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid CaseId = Guid.NewGuid();
    private static readonly Guid ClinicId = Guid.NewGuid();
    private static readonly Guid AssignedId = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static MembershipContext Staff(params string[] permissions) =>
        new(UserId, MembershipId, OrgId, null, false, permissions, 1);

    private static MembershipContext Owner() =>
        new(UserId, MembershipId, OrgId, null, true, [], 1);

    private static MembershipContext Portal(params string[] permissions) =>
        new(UserId, MembershipId, OrgId, null, false, ["portal.read", .. permissions], 1, ClinicId);

    private static readonly CaseWorkspacePrescriptionSummaryView EmptyPrescription = new(
        null, null, null, null, null, null, null, null, null, null, null, null, null,
        [], [], [], null, null, null);

    private static readonly CaseWorkspaceFilesSummaryView EmptyFiles = new(0, 0, 0, []);

    private static readonly CaseWorkspaceCollaborationSummaryView EmptyCollaboration = new(0, 0, 0, 0, []);

    private static readonly CaseWorkspaceProductionSummaryView EmptyProduction = new(
        0, 0, 0, 0, 0, 0, 0, 0, [], [], []);

    private static readonly CaseWorkspaceQualitySummaryView EmptyQuality = new(
        0, 0, 0, 0, 0, 0, 0, [], [], [], []);

    private static readonly CaseWorkspaceApprovalSummaryView EmptyApprovals = new(0, 0, 0, null, [], []);

    private static readonly CaseWorkspaceDeliverySummaryView EmptyDelivery = new(null, 0, []);

    private static readonly CaseWorkspaceFinancialSummaryView EmptyFinance = new([], [], 0);

    private static CaseAttentionContext Context(
        MembershipContext ctx,
        string status = "Accepted",
        DateOnly? dueDate = null,
        Guid? assigned = null)
    {
        return new CaseAttentionContext(
            ctx, CaseId, "C-2026-0001", status, dueDate ?? Today.AddDays(14), Today,
            assigned ?? AssignedId, true, false,
            EmptyPrescription, EmptyFiles, EmptyCollaboration, EmptyProduction,
            EmptyQuality, EmptyApprovals, EmptyDelivery, EmptyFinance);
    }

    private static ShipmentDetails Shipment(string status, DateTimeOffset? createdAt = null) => new(
        Guid.NewGuid(), "SHP-001", CaseId, "C-2026-0001", ClinicId, "Clinic", status,
        "CourierManual", null, null, null, null, null, null, null, null, createdAt ?? Now);

    // ------------------------------------------------------------------
    // Section runner: Available / Forbidden / Unavailable are distinct.
    // ------------------------------------------------------------------

    [Fact]
    public async Task Section_runner_returns_available_and_preserves_empty_data()
    {
        var ok = await CaseWorkspaceSectionRunner.RunAsync(
            () => Task.FromResult(CaseWorkspaceSection<string>.Ok("ready")));
        Assert.True(ok.IsAvailable);
        Assert.Equal(CaseWorkspaceSectionStatuses.Available, ok.Status);
        Assert.Equal("ready", ok.Data);
        Assert.Null(ok.ErrorCode);

        var empty = await CaseWorkspaceSectionRunner.RunAsync(
            () => Task.FromResult(CaseWorkspaceSection<List<string>>.Ok([])));
        Assert.True(empty.IsAvailable);
        Assert.NotNull(empty.Data);
        Assert.Empty(empty.Data!);
    }

    [Fact]
    public async Task Section_runner_isolates_exceptions_as_unavailable_never_empty_success()
    {
        var failed = await CaseWorkspaceSectionRunner.RunAsync<string>(
            () => Task.FromException<CaseWorkspaceSection<string>>(new InvalidOperationException("db down")));
        Assert.False(failed.IsAvailable);
        Assert.Equal(CaseWorkspaceSectionStatuses.Unavailable, failed.Status);
        Assert.Equal("section_unavailable", failed.ErrorCode);
        Assert.Null(failed.Data);

        var denied = await CaseWorkspaceSectionRunner.RunAsync(
            () => Task.FromResult(CaseWorkspaceSection<string>.Denied()));
        Assert.False(denied.IsAvailable);
        Assert.Equal(CaseWorkspaceSectionStatuses.Forbidden, denied.Status);
        Assert.Equal("forbidden", denied.ErrorCode);
        Assert.Null(denied.Data);
        Assert.NotEqual(failed.Status, denied.Status);
    }

    [Fact]
    public async Task Section_runner_propagates_caller_cancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CaseWorkspaceSectionRunner.RunAsync<int>(() =>
                Task.FromException<CaseWorkspaceSection<int>>(new OperationCanceledException(cts.Token)),
                cts.Token));
    }

    // ------------------------------------------------------------------
    // Due date + stage derivation (honest, no scores).
    // ------------------------------------------------------------------

    [Fact]
    public void Due_state_is_derived_from_status_and_due_date()
    {
        Assert.Equal("None", CaseWorkspaceDerivation.DueState("Accepted", null, Today));
        Assert.Equal("Closed", CaseWorkspaceDerivation.DueState("Completed", Today.AddDays(-5), Today));
        Assert.Equal("Closed", CaseWorkspaceDerivation.DueState("Cancelled", Today.AddDays(-1), Today));
        Assert.Equal("Closed", CaseWorkspaceDerivation.DueState("Rejected", Today, Today));
        Assert.Equal("NotSubmitted", CaseWorkspaceDerivation.DueState("Draft", Today.AddDays(-2), Today));
        Assert.Equal("Overdue", CaseWorkspaceDerivation.DueState("Submitted", Today.AddDays(-1), Today));
        Assert.Equal("Overdue", CaseWorkspaceDerivation.DueState("Accepted", Today.AddDays(-1), Today));
        Assert.Equal("DueSoon", CaseWorkspaceDerivation.DueState("Submitted", Today, Today));
        Assert.Equal("DueSoon", CaseWorkspaceDerivation.DueState("Accepted", Today.AddDays(3), Today));
        Assert.Equal("OnTrack", CaseWorkspaceDerivation.DueState("Accepted", Today.AddDays(4), Today));
    }

    [Fact]
    public void Stage_is_derived_from_persisted_module_states()
    {
        Assert.Equal("Draft", CaseWorkspaceDerivation.Stage("Draft"));
        Assert.Equal("AwaitingAcceptance", CaseWorkspaceDerivation.Stage("Submitted"));
        Assert.Equal("Closed", CaseWorkspaceDerivation.Stage("Rejected"));
        Assert.Equal("Closed", CaseWorkspaceDerivation.Stage("Cancelled"));
        Assert.Equal("Delivered", CaseWorkspaceDerivation.Stage("Accepted", ["Delivered"]));
        Assert.Equal("Completed", CaseWorkspaceDerivation.Stage("Completed"));
        Assert.Equal("ProductionBlocked", CaseWorkspaceDerivation.Stage(
            "Accepted", [], blockedTasks: 1, openTasks: 2, hasInspection: true, hasFailedInspection: true));
        Assert.Equal("Rework", CaseWorkspaceDerivation.Stage(
            "Accepted", [], 0, 2, hasInspection: true, hasFailedInspection: true));
        Assert.Equal("Rework", CaseWorkspaceDerivation.Stage(
            "Accepted", [], 0, 2, hasOpenRework: true));
        Assert.Equal("Production", CaseWorkspaceDerivation.Stage(
            "Accepted", [], 0, 2, hasPendingInspectionReview: true));
        Assert.Equal("QualityReview", CaseWorkspaceDerivation.Stage(
            "Accepted", [], 0, 0, hasInspection: true, hasPendingInspectionReview: true));
        Assert.Equal("ReadyForDispatch", CaseWorkspaceDerivation.Stage(
            "Accepted", [], 0, 0, hasInspection: true, hasApprovedInspection: true));
        Assert.Equal("QualityReview", CaseWorkspaceDerivation.Stage(
            "Accepted", [], 0, 0, hasInspection: true));
        Assert.Equal("AcceptedPlanning", CaseWorkspaceDerivation.Stage("Accepted"));
    }

    // ------------------------------------------------------------------
    // Attention policy: staff vs portal, explainability, priority ordering.
    // ------------------------------------------------------------------

    [Fact]
    public void Healthy_case_has_no_attention_items()
    {
        var healthy = Context(Owner()) with
        {
            Files = EmptyFiles with { TotalAssets = 1, LatestVersion = 1, PortalVisibleCount = 1 }
        };
        Assert.Empty(CaseAttentionPolicy.Build(healthy));
    }

    [Fact]
    public void Submitted_overdue_case_raises_explainable_staff_attention_in_priority_order()
    {
        var items = CaseAttentionPolicy.Build(Context(Owner(), "Submitted", Today.AddDays(-2)));
        Assert.Equal(2, items.Count);
        Assert.Equal(CaseAttentionPolicy.High, items[0].Priority);
        Assert.Contains(items, i => i.Code == "case.due-overdue" && i.Section == "header"
            && i.Reason.Contains("2 day(s) past", StringComparison.Ordinal)
            && i.Parameters["days"] == "2" && i.Parameters["dueDate"] == "2026-12-16"
            && i.Href == $"/org/{OrgId}/cases/{CaseId}");
        Assert.Contains(items, i => i.Code == "case.awaiting-acceptance" && i.Priority == CaseAttentionPolicy.High
            && i.Href == $"/org/{OrgId}/cases/{CaseId}#case-status");
        // Ordered by priority then code.
        Assert.Equal("case.awaiting-acceptance", items[0].Code);
        Assert.Equal("case.due-overdue", items[1].Code);
    }

    [Fact]
    public void Staff_attention_respects_permissions_and_data_availability()
    {
        var submittedNoApprove = CaseAttentionPolicy.Build(Context(Staff("cases.read"), "Submitted"));
        Assert.DoesNotContain(submittedNoApprove, i => i.Code == "case.awaiting-acceptance");

        var unassignedNoAssign = CaseAttentionPolicy.Build(Context(
            Staff("cases.read"), "Accepted", assigned: Guid.Empty) with { AssignedMembershipId = null });
        Assert.DoesNotContain(unassignedNoAssign, i => i.Code == "case.unassigned");

        var unassignedWithAssign = CaseAttentionPolicy.Build(Context(
            Staff("cases.read", "cases.assign"), "Accepted", assigned: Guid.Empty) with
        {
            AssignedMembershipId = null
        });
        Assert.Contains(unassignedWithAssign, i => i.Code == "case.unassigned" && i.Priority == "Medium");

        var filesNoUpload = CaseAttentionPolicy.Build(Context(Staff("cases.read", "assets.read")));
        Assert.DoesNotContain(filesNoUpload, i => i.Code == "files.missing-source");

        var filesWithUpload = CaseAttentionPolicy.Build(Context(Staff("cases.read", "assets.upload")));
        Assert.Contains(filesWithUpload, i => i.Code == "files.missing-source"
            && i.Href == "#workspace-files");

        // Unavailable optional sections are null (not data) and never invent attention.
        var suspendedOrg = CaseAttentionPolicy.Build(Context(Owner()) with { OrgWritable = false });
        Assert.DoesNotContain(suspendedOrg, i => i.Code == "files.missing-source");
    }

    [Fact]
    public void Staff_production_and_quality_attention_uses_real_persisted_facts()
    {
        var blockedTask = new CaseWorkspaceTaskView(
            Guid.NewGuid(), "Mill zirconia unit", "Standard", "Blocked", "High",
            null, null, AssignedId, "Tech", null, Today.AddDays(-1), "Waiting for blank",
            Now.AddDays(-3), null, null, true);
        var overdueOpen = new CaseWorkspaceTaskView(
            Guid.NewGuid(), "Sinter cycle", "Standard", "Open", "Normal",
            null, null, null, null, null, Today.AddDays(-2), null,
            Now.AddDays(-2), null, null, true);
        var production = EmptyProduction with
        {
            TotalTasks = 2,
            Open = 1,
            Blocked = 1,
            OverdueOpen = 2,
            Tasks = [blockedTask, overdueOpen]
        };

        var failedInspection = new CaseWorkspaceInspectionView(
            Guid.NewGuid(), null, null, "Fail", "Margin open", AssignedId, "Inspector",
            Now.AddDays(-1), null, null, "PendingReview", null, null, null, null, []);
        var hold = new CaseWorkspaceQualityHoldView(Guid.NewGuid(), "Case", CaseId, "Awaiting shade confirmation", Now);
        var ncr = new CaseWorkspaceNonconformanceView(
            Guid.NewGuid(), failedInspection.InspectionId, null, "Finish", "Open margin",
            "Margin discrepancy", "Open", null, null, null, null, null, Now.AddHours(-2));
        var release = new CaseWorkspaceQualityReleaseView(
            Guid.NewGuid(), "Pending", failedInspection.InspectionId, null, null,
            AssignedId, "Tech", Now, null, null, null, null, null, null, null, null, null);
        var quality = EmptyQuality with
        {
            TotalInspections = 1,
            Failed = 1,
            PendingReview = 1,
            OpenNonconformances = 1,
            Inspections = [failedInspection],
            Releases = [release],
            Nonconformances = [ncr],
            ActiveHolds = [hold]
        };

        var ctx = Context(Owner()) with { Production = production, Quality = quality };
        var items = CaseAttentionPolicy.Build(ctx);

        var blocked = Assert.Single(items, i => i.Code == "production.task-blocked");
        Assert.Equal(blockedTask.TaskId, blocked.RelatedId);
        Assert.Equal("task", blocked.RelatedType);
        Assert.Contains("Waiting for blank", blocked.Reason);
        Assert.Equal("1", blocked.Parameters["count"]);

        var overdue = Assert.Single(items, i => i.Code == "production.task-overdue");
        Assert.Equal("2", overdue.Parameters["count"]);
        Assert.Contains("Sinter cycle", overdue.Reason);

        // The same failed inspection is reported once: missing rework when no
        // rework task exists (never duplicate attention items for one root fact).
        var missing = Assert.Single(items, i => i.Code == "quality.rework-missing");
        Assert.Equal(failedInspection.InspectionId, missing.RelatedId);
        Assert.Equal("quality", missing.Section);
        Assert.DoesNotContain(items, i => i.Code == "quality.inspection-failed");
        Assert.Contains(items, i => i.Code == "quality.hold-active"
            && i.Reason.Contains("Awaiting shade confirmation") && i.Priority == "High");
        Assert.Contains(items, i => i.Code == "quality.ncr-open"
            && i.Reason.Contains("Open margin") && i.RelatedId == ncr.NcrId);
        Assert.Contains(items, i => i.Code == "quality.release-pending"
            && i.RelatedId == release.ReleaseId && i.Parameters["status"] == "Pending");
        // None of these are health scores or percentages.
        Assert.All(items, i => Assert.False(string.IsNullOrWhiteSpace(i.Reason)));
    }

    [Fact]
    public void Failed_inspection_with_open_rework_does_not_claim_rework_missing()
    {
        var inspectionId = Guid.NewGuid();
        var failedInspection = new CaseWorkspaceInspectionView(
            inspectionId, null, null, "Fail", "Occlusion high", AssignedId, "Inspector",
            Now, null, null, "Approved", null, null, null, null, []);
        var reworkTask = new CaseWorkspaceTaskView(
            Guid.NewGuid(), "Rework occlusion", "Rework", "InProgress", "High",
            null, inspectionId, AssignedId, "Tech", null, Today.AddDays(2), null,
            Now, Now, null, false);
        var production = EmptyProduction with { TotalTasks = 1, InProgress = 1, ReworkActive = 1, Tasks = [reworkTask] };
        var quality = EmptyQuality with { TotalInspections = 1, Failed = 1, Inspections = [failedInspection] };
        var items = CaseAttentionPolicy.Build(Context(Owner()) with { Production = production, Quality = quality });
        Assert.DoesNotContain(items, i => i.Code == "quality.rework-missing");
        Assert.Contains(items, i => i.Code == "quality.inspection-failed");
    }

    [Fact]
    public void Latest_release_decides_release_attention_not_historical_rejections()
    {
        var rejected = new CaseWorkspaceQualityReleaseView(
            Guid.NewGuid(), "Rejected", null, null, null, AssignedId, "Tech", Now.AddDays(-2),
            null, AssignedId, "Lead", Now.AddDays(-1), "Not ready", null, null, null, null);
        var approved = new CaseWorkspaceQualityReleaseView(
            Guid.NewGuid(), "Approved", null, null, null, AssignedId, "Tech", Now,
            null, AssignedId, "Lead", Now.AddHours(1), "OK", null, null, null, null);
        var quality = EmptyQuality with { Releases = [approved, rejected] };
        var items = CaseAttentionPolicy.Build(Context(Owner()) with { Quality = quality });
        Assert.DoesNotContain(items, i => i.Section == "quality" && i.Code.StartsWith("quality.release", StringComparison.Ordinal));

        var latestRejected = EmptyQuality with
        {
            Releases =
            [
                rejected with { RequestedAtUtc = Now.AddHours(2) }
            ]
        };
        var items2 = CaseAttentionPolicy.Build(Context(Owner()) with { Quality = latestRejected });
        Assert.Contains(items2, i => i.Code == "quality.release-attention"
            && i.Priority == "Medium" && i.Parameters["status"] == "Rejected");
    }

    [Fact]
    public void Portal_attention_is_strictly_clinic_safe_and_uses_portal_routes()
    {
        var submissionId = Guid.NewGuid();
        var amendmentId = Guid.NewGuid();
        var prescription = EmptyPrescription with
        {
            LatestSubmissionId = submissionId,
            OpenAmendmentRequestId = amendmentId,
            OpenAmendmentSubmissionId = submissionId
        };
        var collab = EmptyCollaboration with { UnreadCount = 2 };
        var delivery = EmptyDelivery with
        {
            LatestStatus = "Failed",
            TotalShipments = 1,
            Shipments = [Shipment("Failed")]
        };
        var finance = EmptyFinance with { OverdueInvoiceCount = 1 };

        var ctx = Context(Portal("portal.invoices.read"), "Submitted", Today.AddDays(10)) with
        {
            AssignedMembershipId = null,
            PortalCanWrite = true,
            Prescription = prescription,
            Collaboration = collab,
            Delivery = delivery,
            Finance = finance
        };
        var items = CaseAttentionPolicy.Build(ctx);

        Assert.DoesNotContain(items, i => i.Code is "case.awaiting-acceptance" or "case.unassigned"
            or "files.missing-source" or "production.task-blocked" or "quality.hold-active");
        Assert.Equal(
            ["delivery.failed", "prescription.amendment-open", "finance.invoice-overdue", "collaboration.unread"],
            items.Select(i => i.Code).ToArray());
        var amend = Assert.Single(items, i => i.Code == "prescription.amendment-open");
        Assert.Equal(
            $"/portal/prescriptions/submissions/{submissionId}/amend?amendmentId={amendmentId}",
            amend.Href);
        Assert.Equal(amendmentId, amend.RelatedId);
        var delivered = Assert.Single(items, i => i.Code == "delivery.failed");
        Assert.Equal("#portal-workspace-delivery", delivered.Href);
        Assert.Equal("SHP-001", delivered.Parameters["shipmentNumber"]);
        var overdueFinance = Assert.Single(items, i => i.Code == "finance.invoice-overdue");
        Assert.Equal("#portal-workspace-financial", overdueFinance.Href);
        Assert.Equal("1", overdueFinance.Parameters["count"]);
        var dueSoon = CaseAttentionPolicy.Build(ctx with { CaseStatus = "Accepted", DueDate = Today.AddDays(1) });
        Assert.Contains(dueSoon, i => i.Code == "case.due-soon"
            && i.Href == $"/portal/cases/{CaseId}");
        var amendReadOnly = CaseAttentionPolicy.Build(ctx with { PortalCanWrite = false });
        var readOnlyItem = Assert.Single(amendReadOnly, i => i.Code == "prescription.amendment-open");
        Assert.Equal($"/portal/prescriptions/submissions/{submissionId}", readOnlyItem.Href);
        Assert.Equal("1", Assert.Single(items, i => i.Code == "finance.invoice-overdue").Parameters["count"]);
    }

    [Fact]
    public void Portal_attention_hides_finance_when_invoices_section_is_forbidden()
    {
        var ctx = Context(Portal(), "Accepted") with
        {
            Finance = null,
            Delivery = null,
            Collaboration = null,
            Prescription = null
        };
        var items = CaseAttentionPolicy.Build(ctx);
        Assert.DoesNotContain(items, i => i.Section is "financial" or "delivery" or "collaboration" or "prescription");
    }

    // ------------------------------------------------------------------
    // Timeline visibility policy.
    // ------------------------------------------------------------------

    [Fact]
    public void Clinic_visible_case_actions_are_explicit_and_conservative()
    {
        Assert.True(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.submitted"));
        Assert.True(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.accepted"));
        Assert.True(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.qc-failed"));
        Assert.True(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.design-revision-created"));
        Assert.True(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.review-requested"));

        // Existing tracking projection exposes aggregate operation milestones
        // to clinics, but never task titles or internal task lifecycle events.
        Assert.True(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.operation-started"));
        Assert.False(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.task-created"));
        Assert.False(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.task-blocked"));
        Assert.False(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.asset-attached"));
        Assert.False(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.design-approved"));
        Assert.False(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.quality-release-approved"));
        Assert.False(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("prescription.submitted"));
        Assert.False(CaseWorkspaceTimelinePolicy.IsClinicVisibleCaseAction("case.intake-corrected"));
    }

    [Fact]
    public void Staff_timeline_actions_require_the_owning_domain_permission()
    {
        var casesOnly = Staff("cases.read");
        Assert.True(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.submitted", casesOnly));
        Assert.True(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.completed", casesOnly));
        Assert.False(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.task-created", casesOnly));
        Assert.False(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.operation-started", casesOnly));
        Assert.False(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.rework-created", casesOnly));
        Assert.False(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.qc-failed", casesOnly));
        Assert.False(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.quality-release-approved", casesOnly));
        Assert.False(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.asset-attached", casesOnly));

        var full = Owner();
        Assert.True(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.task-created", full));
        Assert.True(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.qc-failed", full));
        Assert.True(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.asset-attached", full));

        var taskAndQuality = Staff("tasks.read", "quality.read");
        Assert.True(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.task-created", taskAndQuality));
        Assert.True(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.qc-failed", taskAndQuality));
        Assert.False(CaseWorkspaceTimelinePolicy.CanStaffSeeCaseAction("case.asset-attached", taskAndQuality));
    }

    [Fact]
    public void Timeline_categories_follow_the_owning_domain()
    {
        Assert.Equal("quality", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.qc-failed"));
        Assert.Equal("quality", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.quality-release-approved"));
        Assert.Equal("quality", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.rework-created"));
        Assert.Equal("production", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.task-blocked"));
        Assert.Equal("production", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.operation-started"));
        Assert.Equal("files", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.asset-attached"));
        Assert.Equal("approvals", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.design-approved"));
        Assert.Equal("approvals", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.review-requested"));
        Assert.Equal("case", CaseWorkspaceTimelinePolicy.CategoryOfAction("case.accepted"));
    }
}
