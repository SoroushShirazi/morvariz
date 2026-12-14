// Feature 37: customer-safe case tracking contracts. Every value here is a
// read projection over an existing source domain; no tracking record owns or
// mutates Case, production, quality, shipment or planning state.

using DentalLab.Application.Dispatch;

namespace DentalLab.Application.Portal;

/// <summary>Source facts are loaded by CaseTrackingService and never returned raw.</summary>
public sealed record CaseTrackingSourceTask(
    Guid TaskId, string Status, string Kind, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc);

public sealed record CaseTrackingSourceInspection(
    Guid InspectionId, string Verdict, string ReviewStatus,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? ReviewedAtUtc);

public sealed record CaseTrackingSourceShipment(
    Guid ShipmentId, string ShipmentNumber, string Status, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, DateTimeOffset? HandedOverAtUtc, DateTimeOffset? DeliveredAtUtc);

public sealed record CaseTrackingAction(
    string Code, string Href, string Method, bool Enabled);

public sealed record CaseTrackingMilestone(
    string Code, string State, bool Reopened, DateTimeOffset? CompletedAtUtc,
    string? Source, int Sequence);

public sealed record CaseTrackingTimelineItem(
    string Id, string Kind, string Category, string TitleKey,
    DateTimeOffset OccurredAtUtc, DateTimeOffset RecordedAtUtc,
    string? Detail, string? RelatedType, Guid? RelatedId);

public sealed record CaseTrackingTimelinePage(
    IReadOnlyList<CaseTrackingTimelineItem> Items, string? NextCursor, bool HasMore,
    int PageSize, string Order);

public sealed record CaseTrackingStatusTransition(
    string Id, string? FromCode, string ToCode, string Source,
    DateTimeOffset OccurredAtUtc, DateTimeOffset RecordedAtUtc);

public sealed record CaseTrackingEstimate(
    string Kind,
    DateTimeOffset? PlannedCompletionUtc,
    string? Source,
    string? SourceVersion,
    DateTimeOffset? SourceUpdatedAtUtc,
    string? UnavailableReason,
    int CoveredTaskCount,
    int ActiveTaskCount);

public sealed record CaseTrackingEstimateVersion(
    string VersionId, int VersionNumber, string? PlanName, DateTimeOffset? PublishedAtUtc,
    DateTimeOffset? PlannedEndUtc, int CoveredTaskCount, int ActiveTaskCount,
    bool IsCurrent, bool CoversActiveTasks);

public sealed record CaseTrackingDelay(
    string Category, string Source, bool Active,
    DateOnly? TargetDate, DateTimeOffset? PlannedCompletionUtc,
    DateTimeOffset DetectedAtUtc, string? SafeDetail);

public sealed record CaseTrackingItem(
    Guid CaseLineId, string Tooth, string Shade, string? ShadeSystem, string? Material,
    int Quantity, string Status, bool ProductionTracked);

public sealed record CaseTrackingClarification(
    Guid ClarificationId, string Question, string Status, DateTimeOffset AskedAtUtc,
    DateTimeOffset? AnsweredAtUtc);

public sealed record CaseTrackingSourceHealth(
    string Production, string Schedule, string Quality, string Shipment,
    DateTimeOffset? LastVerifiedAtUtc);

public sealed record CaseTrackingSummary(
    Guid CaseId, string CaseNumber, string PatientRef, string SourceStatus,
    string CustomerStatus, string StatusDescriptionKey, string? CurrentMilestoneCode,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? SubmittedAtUtc, DateOnly? DueDate,
    string Priority, DateTimeOffset? LastVerifiedAtUtc,
    bool ActionRequired, IReadOnlyList<CaseTrackingAction> AvailableActions,
    int CompletedMilestones, int ApplicableMilestones,
    int ProductionTaskCount, int CompletedProductionTaskCount,
    bool HasQualityHold, bool HasOpenRework,
    CaseTrackingEstimate Estimate, CaseTrackingDelay? Delay);

public sealed record CaseTrackingView(
    CaseTrackingSummary Summary,
    IReadOnlyList<CaseTrackingMilestone> Milestones,
    IReadOnlyList<CaseTrackingItem> Items,
    CaseTrackingTimelinePage Timeline,
    IReadOnlyList<CaseTrackingStatusTransition> StatusHistory,
    IReadOnlyList<CaseTrackingEstimateVersion> EstimateHistory,
    IReadOnlyList<PortalFile> Files,
    IReadOnlyList<PortalNote> Notes,
    IReadOnlyList<ShipmentDetails> Shipments,
    IReadOnlyList<CaseTrackingClarification> Clarifications,
    CaseTrackingSourceHealth SourceHealth);

/// <summary>Internal-only diagnostic view. Source actions and visibility are
/// shown to authorized laboratory staff, never to clinic users.</summary>
public sealed record CaseTrackingDiagnostic(
    string Source, string EventType, string Visibility, DateTimeOffset OccurredAtUtc,
    bool CustomerVisible, Guid? SourceId);

public sealed record CaseTrackingInternalView(
    CaseTrackingView CustomerView,
    string SourceStatus,
    string CustomerStatus,
    IReadOnlyList<CaseTrackingDiagnostic> Diagnostics);

public sealed record CaseTrackingUpdate(
    Guid NotificationId, string EventType, Guid? CaseId, string? CaseNumber,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? ReadAtUtc);

public sealed record CaseTrackingUpdatePage(IReadOnlyList<CaseTrackingUpdate> Items, int Unread);

public sealed record CaseTrackingDelayNotification(
    Guid OrgId, Guid ClinicId, Guid CaseId, string ClinicName, string CaseNumber,
    CaseTrackingDelay Delay);
