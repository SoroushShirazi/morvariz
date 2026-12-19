// B68: in-app notification service. Inbox rows are per-recipient (RecipientUserId
// always comes from the server-side MembershipContext, never the client), created
// in the same unit of work as the triggering business change so the operation stays
// authoritative. Creation is idempotent per stable DedupeKey (check-then-insert with
// a unique backstop); repeated delivery resolves to the existing row, never a duplicate.
// Reads pin (OrgId, RecipientUserId); foreign ids are blind 404s, never cross-user leaks.
// Mark-read is a write: suspended organizations block it, like other user-scoped writes.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Notifications;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Notifications;

/// <summary>Stable event types. The frontend renders localized templates per type and
/// falls back generically for unknown types (never crashes, never raw HTML).</summary>
public static class NotificationEvents
{
    public const string CaseAssigned = "case-assigned";
    public const string TaskAssigned = "task-assigned";
    public const string QcFailed = "qc-failed";
    public const string ReworkCreated = "rework-created";
    public const string ReviewRequested = "review-requested";
    public const string ReviewResolved = "review-resolved";
    public const string ReviewRejected = "review-rejected";
    public const string ReviewSessionInvited = "review-session-invited";
    public const string ReviewItemAssigned = "review-item-assigned";
    public const string ReviewCommentAdded = "review-comment-added";
    public const string ReviewSessionClosed = "review-session-closed";
    public const string TicketAssigned = "ticket-assigned";
    public const string TicketResolved = "ticket-resolved";
    public const string TicketClosed = "ticket-closed";
    public const string TrainingEnrolled = "training-enrolled";
    public const string AssessmentAssigned = "assessment-assigned";
    public const string AssessmentDecided = "assessment-decided";
    public const string AuthorizationDecided = "authorization-decided";
    public const string AcknowledgmentRequired = "acknowledgment-required";
    // Feature 37/38/39: tracking + collaboration event types.
    public const string TrackingUpdate = "tracking-update";
    public const string TrackingDelay = "tracking-delay";
    public const string TrackingDelayResolved = "tracking-delay-resolved";
    public const string TrackingReply = "tracking-reply";
    public const string TrackingCustomerComment = "tracking-customer-comment";
    public const string TicketWaiting = "ticket-waiting";
    public const string TicketResponded = "ticket-responded";
    public const string ReviewAnnotationAdded = "review-annotation-added";
    public const string ReviewAnnotationResolved = "review-annotation-resolved";
    public const string CollaborationFileShared = "collab-file-shared";
    public const string CollaborationApprovalDecided = "collab-approval-decided";
    // Module 02: case collaboration center events. Kept in Collaboration so
    // the existing portal notification preferences category applies.
    public const string CollabMessage = "collab-message";
    public const string CollabReply = "collab-reply";
    public const string CollabMention = "collab-mention";
    // Module 03: smart prescription builder events.
    public const string PrescriptionSubmitted = "prescription-submitted";
    public const string PrescriptionAmendmentRequested = "prescription-amendment-requested";
    public const string PrescriptionAmendmentSubmitted = "prescription-amendment-submitted";
    // Feature 44: scheduled report artifact delivered to its owner.
    public const string ReportReady = "report-ready";
    // Feature 45: subscription/billing lifecycle update.
    public const string BillingUpdate = "billing-update";
    // 2026-11-12: configurable workflow engine events.
    public const string WorkflowTaskAssigned = "workflow-task-assigned";
    // Module 05: advanced production optimization proposal lifecycle events.
    public const string ProductionScheduleProposed = "production-schedule-proposed";
    public const string ProductionScheduleSubmitted = "production-schedule-submitted";
    public const string ProductionScheduleApproved = "production-schedule-approved";
    public const string ProductionScheduleRejected = "production-schedule-rejected";
    public const string ProductionSchedulePublished = "production-schedule-published";
    public const string ProductionScheduleSuperseded = "production-schedule-superseded";
    // Delivery broker: a new member accepted an invitation (producer:
    // MembershipService.AcceptAsync via the in-app channel).
    public const string MemberJoined = "member-joined";
    // Module 06: workforce & skills management events.
    public const string WorkforceCompetencySubmitted = "workforce-competency-submitted";
    public const string WorkforceEvidenceRequested = "workforce-evidence-requested";
    public const string WorkforceAssessmentScheduled = "workforce-assessment-scheduled";
    public const string WorkforceAssessmentCompleted = "workforce-assessment-completed";
    public const string WorkforceCompetencyVerified = "workforce-competency-verified";
    public const string WorkforceCompetencyRejected = "workforce-competency-rejected";
    public const string WorkforceCompetencySuspended = "workforce-competency-suspended";
    public const string WorkforceCompetencyExpired = "workforce-competency-expired";
    public const string WorkforceCertificationSubmitted = "workforce-certification-submitted";
    public const string WorkforceCertificationVerified = "workforce-certification-verified";
    public const string WorkforceCertificationRejected = "workforce-certification-rejected";
    public const string WorkforceCertificationSuspended = "workforce-certification-suspended";
    public const string WorkforceCertificationExpiring = "workforce-certification-expiring";
    public const string WorkforceCertificationExpired = "workforce-certification-expired";
    public const string WorkforceCertificationRenewalSubmitted = "workforce-certification-renewal-submitted";
    public const string WorkforceCertificationRenewalDecided = "workforce-certification-renewal-decided";
    public const string WorkforceAvailabilitySubmitted = "workforce-availability-submitted";
    public const string WorkforceAvailabilityDecided = "workforce-availability-decided";
    public const string WorkforceDevelopmentMilestoneDue = "workforce-development-milestone-due";
    public const string WorkforceDevelopmentPlanOverdue = "workforce-development-plan-overdue";
    public const string WorkforceCoverageRisk = "workforce-coverage-risk";
    public const string WorkforceScheduleRevalidationRequired = "workforce-schedule-revalidation-required";
    // Module 07: advanced quality plan events.
    public const string QualityPlanPublished = "quality-plan-published";
    public const string QualityInspectionAssigned = "quality-inspection-assigned";
    public const string QualityInspectionSubmitted = "quality-inspection-submitted";
    public const string QualityInspectionPassed = "quality-inspection-passed";
    public const string QualityInspectionFailed = "quality-inspection-failed";
    public const string QualityReviewRequired = "quality-review-required";
    public const string QualityEvidenceRequested = "quality-evidence-requested";
    public const string QualityReinspectionRequested = "quality-reinspection-requested";
    public const string QualityNonconformanceCreated = "quality-nonconformance-created";
    public const string QualityReworkAssigned = "quality-rework-assigned";
    public const string QualityHoldCreated = "quality-hold-created";
    public const string QualityHoldReleased = "quality-hold-released";
    public const string QualityReleaseRequested = "quality-release-requested";
    public const string QualityReleaseApproved = "quality-release-approved";
    public const string QualityReleaseRejected = "quality-release-rejected";
    // Module 08: CAPA & root cause analysis events (best-effort in-app copy, no confidential evidence previews).
    public const string CapaCreated = "capa-created";
    public const string CapaSubmitted = "capa-submitted";
    public const string CapaAssigned = "capa-assigned";
    public const string CapaRiskEscalated = "capa-risk-escalated";
    public const string CapaContainmentCreated = "capa-containment-created";
    public const string CapaContainmentOverdue = "capa-containment-overdue";
    public const string CapaContainmentCompleted = "capa-containment-completed";
    public const string CapaInvestigationStarted = "capa-investigation-started";
    public const string CapaFindingSubmitted = "capa-finding-submitted";
    public const string CapaRootCauseProposed = "capa-rootcause-proposed";
    public const string CapaRootCauseApproved = "capa-rootcause-approved";
    public const string CapaRootCauseRejected = "capa-rootcause-rejected";
    public const string CapaActionCreated = "capa-action-created";
    public const string CapaActionAssigned = "capa-action-assigned";
    public const string CapaActionOverdue = "capa-action-overdue";
    public const string CapaActionBlocked = "capa-action-blocked";
    public const string CapaActionCompleted = "capa-action-completed";
    public const string CapaPreventiveActionApproved = "capa-preventive-action-approved";
    public const string CapaEffectivenessDue = "capa-effectiveness-due";
    public const string CapaEffectivenessFailed = "capa-effectiveness-failed";
    public const string CapaEffectivenessApproved = "capa-effectiveness-approved";
    public const string CapaClosureRequested = "capa-closure-requested";
    public const string CapaClosed = "capa-closed";
    public const string CapaReopened = "capa-reopened";
    public const string CapaRelatedIncidentDetected = "capa-related-incident-detected";
    public const string CapaRecurrenceReviewDue = "capa-recurrence-review-due";
    // Module 09: job costing & profitability events (generic copy only; amounts are never placed in notifications).
    public const string CostingEstimateCreated = "costing-estimate-created";
    public const string CostingEstimateSubmitted = "costing-estimate-submitted";
    public const string CostingEstimateRevised = "costing-estimate-revised";
    public const string CostingEstimateApproved = "costing-estimate-approved";
    public const string CostingVarianceDetected = "costing-variance-detected";
    public const string CostingSourceReceived = "costing-source-received";
    public const string CostingEntryCreated = "costing-entry-created";
    public const string CostingEntryAdjusted = "costing-entry-adjusted";
    public const string CostingEntryReversed = "costing-entry-reversed";
    public const string CostingMaterialUpdated = "costing-material-updated";
    public const string CostingLaborRecorded = "costing-labor-recorded";
    public const string CostingEquipmentRecorded = "costing-equipment-recorded";
    public const string CostingOverheadAllocated = "costing-overhead-allocated";
    public const string CostingFinalizationReady = "costing-finalization-ready";
    public const string CostingFinalized = "costing-finalized";
    public const string CostingReopened = "costing-reopened";
    public const string CostingReconciliationFailed = "costing-reconciliation-failed";
    public const string CostingLowMargin = "costing-low-margin";
    public const string CostingNegativeMargin = "costing-negative-margin";
    public const string CostingMissingData = "costing-missing-data";
    public const string CostingPolicyApproved = "costing-policy-approved";
    public const string CostingRateApproved = "costing-rate-approved";
    // Module 10: advanced inventory & traceability events (generic copy; no amounts or supplier secrets).
    public const string InventoryReceiptCreated = "inventory-receipt-created";
    public const string InventoryReceiptAwaitingInspection = "inventory-receipt-awaiting-inspection";
    public const string InventoryReceiptAccepted = "inventory-receipt-accepted";
    public const string InventoryReceiptRejected = "inventory-receipt-rejected";
    public const string InventoryBatchCreated = "inventory-batch-created";
    public const string InventoryBatchOpened = "inventory-batch-opened";
    public const string InventoryBatchExpiring = "inventory-batch-expiring";
    public const string InventoryBatchExpired = "inventory-batch-expired";
    public const string InventoryBatchQuarantined = "inventory-batch-quarantined";
    public const string InventoryBatchReleased = "inventory-batch-released";
    public const string InventoryBatchRecalled = "inventory-batch-recalled";
    public const string InventoryReservationCreated = "inventory-reservation-created";
    public const string InventoryReservationAllocated = "inventory-reservation-allocated";
    public const string InventoryReservationReleased = "inventory-reservation-released";
    public const string InventoryShortageDetected = "inventory-shortage-detected";
    public const string InventoryMaterialIssued = "inventory-material-issued";
    public const string InventoryMaterialConsumed = "inventory-material-consumed";
    public const string InventoryMaterialReturned = "inventory-material-returned";
    public const string InventoryWasteRecorded = "inventory-waste-recorded";
    public const string InventoryTransferDispatched = "inventory-transfer-dispatched";
    public const string InventoryTransferReceived = "inventory-transfer-received";
    public const string InventoryTransferDiscrepancy = "inventory-transfer-discrepancy";
    public const string InventoryAdjustmentRequested = "inventory-adjustment-requested";
    public const string InventoryAdjustmentApproved = "inventory-adjustment-approved";
    public const string InventoryCountCompleted = "inventory-count-completed";
    public const string InventoryReconciliationFailed = "inventory-reconciliation-failed";
    public const string InventoryReplenishmentAlert = "inventory-replenishment-alert";
    public const string InventoryStorageDeviation = "inventory-storage-deviation";
    public const string InventoryRecallImpactUpdated = "inventory-recall-impact-updated";

    public static readonly IReadOnlySet<string> Tracking = new HashSet<string>(StringComparer.Ordinal)
    {
        TrackingUpdate, TrackingDelay, TrackingDelayResolved, TrackingReply, TrackingCustomerComment
    };

    public static readonly IReadOnlySet<string> Collaboration = new HashSet<string>(StringComparer.Ordinal)
    {
        ReviewSessionInvited, ReviewItemAssigned, ReviewCommentAdded, ReviewResolved,
        ReviewRejected, ReviewSessionClosed, ReviewAnnotationAdded, ReviewAnnotationResolved,
        TicketAssigned, TicketWaiting, TicketResponded, TicketResolved, TicketClosed,
        CollaborationFileShared, CollaborationApprovalDecided,
        CollabMessage, CollabReply, CollabMention, PrescriptionAmendmentRequested
    };

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        CaseAssigned, TaskAssigned, QcFailed, ReworkCreated, ReviewRequested,
        ReviewResolved, ReviewRejected, TicketAssigned, TicketResolved, TicketClosed,
        TrainingEnrolled, AssessmentAssigned, AssessmentDecided, AuthorizationDecided,
        AcknowledgmentRequired, ReviewSessionInvited, ReviewItemAssigned,
        ReviewCommentAdded, ReviewSessionClosed,
        TrackingUpdate, TrackingDelay, TrackingDelayResolved, TrackingReply, TrackingCustomerComment,
        TicketWaiting, TicketResponded, ReviewAnnotationAdded, ReviewAnnotationResolved,
        CollaborationFileShared, CollaborationApprovalDecided,
        CollabMessage, CollabReply, CollabMention, PrescriptionSubmitted,
        PrescriptionAmendmentRequested, PrescriptionAmendmentSubmitted,
        ReportReady, BillingUpdate,
        WorkflowTaskAssigned, MemberJoined,
        ProductionScheduleProposed, ProductionScheduleSubmitted, ProductionScheduleApproved,
        ProductionScheduleRejected, ProductionSchedulePublished, ProductionScheduleSuperseded,
        WorkforceCompetencySubmitted, WorkforceEvidenceRequested, WorkforceAssessmentScheduled,
        WorkforceAssessmentCompleted, WorkforceCompetencyVerified, WorkforceCompetencyRejected,
        WorkforceCompetencySuspended, WorkforceCompetencyExpired, WorkforceCertificationSubmitted, WorkforceCertificationVerified,
        WorkforceCertificationRejected, WorkforceCertificationSuspended, WorkforceCertificationExpiring, WorkforceCertificationExpired,
        WorkforceCertificationRenewalSubmitted, WorkforceCertificationRenewalDecided,
        WorkforceAvailabilitySubmitted, WorkforceAvailabilityDecided,
        WorkforceDevelopmentMilestoneDue, WorkforceDevelopmentPlanOverdue, WorkforceCoverageRisk,
        WorkforceScheduleRevalidationRequired,
        QualityPlanPublished, QualityInspectionAssigned, QualityInspectionSubmitted,
        QualityInspectionPassed, QualityInspectionFailed, QualityReviewRequired,
        QualityEvidenceRequested, QualityReinspectionRequested, QualityNonconformanceCreated,
        QualityReworkAssigned, QualityHoldCreated, QualityHoldReleased, QualityReleaseRequested,
        QualityReleaseApproved, QualityReleaseRejected,
        CapaCreated, CapaSubmitted, CapaAssigned, CapaRiskEscalated, CapaContainmentCreated,
        CapaContainmentOverdue, CapaContainmentCompleted, CapaInvestigationStarted,
        CapaFindingSubmitted, CapaRootCauseProposed, CapaRootCauseApproved, CapaRootCauseRejected,
        CapaActionCreated, CapaActionAssigned, CapaActionOverdue, CapaActionBlocked,
        CapaActionCompleted, CapaPreventiveActionApproved, CapaEffectivenessDue,
        CapaEffectivenessFailed, CapaEffectivenessApproved, CapaClosureRequested, CapaClosed,
        CapaReopened, CapaRelatedIncidentDetected, CapaRecurrenceReviewDue,
        CostingEstimateCreated, CostingEstimateSubmitted, CostingEstimateRevised, CostingEstimateApproved,
        CostingVarianceDetected, CostingSourceReceived, CostingEntryCreated, CostingEntryAdjusted,
        CostingEntryReversed, CostingMaterialUpdated, CostingLaborRecorded, CostingEquipmentRecorded,
        CostingOverheadAllocated, CostingFinalizationReady, CostingFinalized, CostingReopened,
        CostingReconciliationFailed, CostingLowMargin, CostingNegativeMargin, CostingMissingData,
        CostingPolicyApproved, CostingRateApproved,
        InventoryReceiptCreated, InventoryReceiptAwaitingInspection, InventoryReceiptAccepted, InventoryReceiptRejected,
        InventoryBatchCreated, InventoryBatchOpened, InventoryBatchExpiring, InventoryBatchExpired,
        InventoryBatchQuarantined, InventoryBatchReleased, InventoryBatchRecalled,
        InventoryReservationCreated, InventoryReservationAllocated, InventoryReservationReleased, InventoryShortageDetected,
        InventoryMaterialIssued, InventoryMaterialConsumed, InventoryMaterialReturned, InventoryWasteRecorded,
        InventoryTransferDispatched, InventoryTransferReceived, InventoryTransferDiscrepancy,
        InventoryAdjustmentRequested, InventoryAdjustmentApproved, InventoryCountCompleted,
        InventoryReconciliationFailed, InventoryReplenishmentAlert, InventoryStorageDeviation, InventoryRecallImpactUpdated
    };

    public static readonly IReadOnlySet<string> Categories = new HashSet<string>(StringComparer.Ordinal)
    {
        "case", "production", "quality", "design", "support", "workforce", "analytics", "billing", "workflow"
    };
}

public sealed record NotificationDetails(
    Guid NotificationId, Guid OrgId, string EventType, string Category,
    string? ResourceType, Guid? ResourceId, Guid? CaseId, Guid? ActorMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? ReadAtUtc);

public sealed record NotificationPageResult(IReadOnlyList<NotificationDetails> Items, int Total);

public sealed class NotificationService(
    INotificationStore notifications,
    IOrganizationStore orgs,
    IUnitOfWork uow,
    IClock clock)
{
    /// <summary>Idempotent creation for business services. Same DedupeKey returns the
    /// existing row (success, not a conflict) so endpoint retries never duplicate.
    /// Callers add the row to the ambient unit of work; the caller commits.</summary>
    public async Task<Result<NotificationDetails>> CreateAsync(
        Guid orgId, Guid recipientUserId, string eventType, string category,
        string? resourceType, Guid? resourceId, Guid? caseId, Guid? actorMembershipId,
        CancellationToken ct = default, string? dedupeKey = null)
    {
        if (recipientUserId == Guid.Empty)
            return Result<NotificationDetails>.Fail(Errors.Validation("A notification requires a recipient."));
        if (!NotificationEvents.All.Contains(eventType))
            return Result<NotificationDetails>.Fail(Errors.Validation("Unknown notification event type."));
        if (!NotificationEvents.Categories.Contains(category))
            return Result<NotificationDetails>.Fail(Errors.Validation("Unknown notification category."));

        var key = string.IsNullOrWhiteSpace(dedupeKey)
            ? $"{eventType}:{resourceType ?? "none"}:{resourceId?.ToString("N") ?? "none"}:{recipientUserId:N}"
            : dedupeKey;
        var existing = await notifications.FindByKeyAsync(orgId, recipientUserId, key, ct);
        if (existing is not null) return Result<NotificationDetails>.Ok(ToDetails(existing));

        var row = new Notification
        {
            NotificationId = Guid.NewGuid(),
            OrgId = orgId,
            RecipientUserId = recipientUserId,
            EventType = eventType,
            Category = category,
            ResourceType = resourceType,
            ResourceId = resourceId,
            CaseId = caseId,
            ActorMembershipId = actorMembershipId,
            DedupeKey = key,
            CreatedAtUtc = clock.UtcNow
        };
        await notifications.AddAsync(row, ct);
        return Result<NotificationDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<NotificationPageResult>> ListAsync(
        MembershipContext ctx, string? category, bool? unreadOnly,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("notifications.read")) return Result<NotificationPageResult>.Fail(Errors.Forbidden());
        if (page <= 0) page = 1;
        if (pageSize is < 1 or > 200) pageSize = 50;
        if (!string.IsNullOrEmpty(category) && !NotificationEvents.Categories.Contains(category))
            return Result<NotificationPageResult>.Fail(Errors.Validation("Unknown notification category."));
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
            return Result<NotificationPageResult>.Fail(Errors.Validation("The start date must be before the end date."));

        var result = await notifications.ListAsync(new NotificationQuery(
            ctx.OrgId, ctx.UserId, category, unreadOnly, fromUtc, toUtc, page, pageSize), ct);
        return Result<NotificationPageResult>.Ok(new NotificationPageResult(
            result.Items.Select(ToDetails).ToList(), result.Total));
    }

    public async Task<Result<int>> CountUnreadAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("notifications.read")) return Result<int>.Fail(Errors.Forbidden());
        return Result<int>.Ok(await notifications.CountUnreadAsync(ctx.OrgId, ctx.UserId, ct));
    }

    public async Task<Result<NotificationDetails>> SetReadAsync(
        MembershipContext ctx, Guid notificationId, bool read, CancellationToken ct = default)
    {
        if (!ctx.Has("notifications.read")) return Result<NotificationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<NotificationDetails>.Fail(writable.Error);
        var row = await notifications.GetAsync(notificationId, ct);
        if (row is null || row.OrgId != ctx.OrgId || row.RecipientUserId != ctx.UserId)
            return Result<NotificationDetails>.Fail(Errors.NotFound("notification", notificationId.ToString()));
        row.ReadAtUtc = read ? clock.UtcNow : null;
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<NotificationDetails>.Fail(Errors.Conflict("Notification changed concurrently; refresh and retry.")); }
        return Result<NotificationDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<int>> MarkAllReadAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("notifications.read")) return Result<int>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<int>.Fail(writable.Error);
        var affected = await notifications.MarkAllReadAsync(ctx.OrgId, ctx.UserId, clock.UtcNow, ct);
        return Result<int>.Ok(affected);
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static NotificationDetails ToDetails(Notification n) => new(
        n.NotificationId, n.OrgId, n.EventType, n.Category, n.ResourceType,
        n.ResourceId, n.CaseId, n.ActorMembershipId, n.CreatedAtUtc, n.ReadAtUtc);
}
