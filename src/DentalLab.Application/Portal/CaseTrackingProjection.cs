// Feature 37: one authoritative internal-to-customer projection. This file is
// deliberately pure (Case + source facts in, display state out) so every
// mapping is unit-testable and the frontend never re-implements status rules.

using DentalLab.Domain.Cases;

namespace DentalLab.Application.Portal;

public static class CaseTrackingStatuses
{
    public const string Draft = "Draft";
    public const string Received = "Received";
    public const string Preparing = "Preparing";
    public const string Scheduled = "Scheduled";
    public const string InProduction = "InProduction";
    public const string Paused = "Paused";
    public const string Rework = "Rework";
    public const string Finishing = "Finishing";
    public const string QualityReview = "QualityReview";
    public const string OnHold = "OnHold";
    public const string ReadyForDispatch = "ReadyForDispatch";
    public const string Dispatched = "Dispatched";
    public const string Delivered = "Delivered";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public const string Unknown = "Unknown";
}

public static class CaseTrackingMilestoneStates
{
    public const string Completed = "Completed";
    public const string Current = "Current";
    public const string Upcoming = "Upcoming";
    public const string Blocked = "Blocked";
    public const string Unknown = "Unknown";
    public const string NotApplicable = "NotApplicable";
}

public sealed record CaseTrackingProjection(
    string CustomerStatus,
    string StatusDescriptionKey,
    IReadOnlyList<CaseTrackingMilestone> Milestones,
    string? CurrentMilestoneCode,
    bool HasOpenRework,
    int ProductionTaskCount,
    int CompletedProductionTaskCount,
    bool HasPendingInspection,
    bool HasApprovedInspection,
    bool LatestInspectionFailed);

public static class CaseTrackingProjectionBuilder
{
    public static readonly IReadOnlyList<string> MilestoneCodes =
        ["submitted", "accepted", "production", "quality", "ready", "dispatched", "delivered"];

    public static CaseTrackingProjection Build(
        Case kase,
        IReadOnlyList<CaseTrackingSourceTask> tasks,
        IReadOnlyList<CaseTrackingSourceInspection> inspections,
        IReadOnlyList<CaseTrackingSourceShipment> shipments,
        bool hasActiveQualityHold,
        bool hasPlannedSchedule)
    {
        var activeTasks = tasks.Where(t => !string.Equals(t.Status, "Cancelled", StringComparison.Ordinal)).ToList();
        var completedTasks = activeTasks.Where(t => string.Equals(t.Status, "Completed", StringComparison.Ordinal)).ToList();
        var allTasksCompleted = activeTasks.Count > 0 && completedTasks.Count == activeTasks.Count;
        var anyBlocked = activeTasks.Any(t => string.Equals(t.Status, "Blocked", StringComparison.Ordinal));
        var anyInProgress = activeTasks.Any(t => string.Equals(t.Status, "InProgress", StringComparison.Ordinal));
        var anyStarted = activeTasks.Any(t => t.StartedAtUtc.HasValue);
        var openRework = activeTasks.Any(t => string.Equals(t.Kind, "Rework", StringComparison.Ordinal)
            && !string.Equals(t.Status, "Completed", StringComparison.Ordinal));

        var latestInspection = inspections
            .OrderByDescending(i => i.CreatedAtUtc)
            .ThenByDescending(i => i.InspectionId)
            .FirstOrDefault();
        var latestFailed = latestInspection is not null
            && (string.Equals(latestInspection.Verdict, "Fail", StringComparison.Ordinal)
                || latestInspection.ReviewStatus is "Rejected" or "ChangesRequested");
        var pendingInspection = latestInspection is null || latestInspection.ReviewStatus == "PendingReview";
        var approvedInspection = latestInspection is not null
            && string.Equals(latestInspection.Verdict, "Pass", StringComparison.Ordinal)
            && latestInspection.ReviewStatus == "Approved";

        var latestShipment = shipments
            .OrderByDescending(s => s.UpdatedAtUtc)
            .ThenByDescending(s => s.ShipmentId)
            .FirstOrDefault();
        var shipmentStatus = latestShipment?.Status ?? string.Empty;

        var customerStatus = MapStatus(kase.Status, activeTasks.Count, allTasksCompleted,
            anyBlocked, anyInProgress, anyStarted, openRework, pendingInspection,
            latestInspection is not null, latestFailed, approvedInspection, hasActiveQualityHold,
            hasPlannedSchedule, shipmentStatus);

        var milestones = BuildMilestones(kase, activeTasks, allTasksCompleted, anyBlocked,
            anyInProgress, anyStarted, openRework, inspections, latestInspection,
            pendingInspection, latestFailed, approvedInspection, latestShipment,
            shipmentStatus);

        var current = milestones.FirstOrDefault(m => m.State is
            CaseTrackingMilestoneStates.Current or CaseTrackingMilestoneStates.Blocked
            or CaseTrackingMilestoneStates.Upcoming or CaseTrackingMilestoneStates.Unknown);
        var currentCode = current?.Code;
        if (currentCode is null && milestones.All(m => m.State == CaseTrackingMilestoneStates.NotApplicable))
            currentCode = null;

        return new CaseTrackingProjection(customerStatus, $"trkSt{customerStatus}Hint",
            milestones, currentCode, openRework, activeTasks.Count, completedTasks.Count,
            pendingInspection, approvedInspection, latestFailed);
    }

    private static string MapStatus(
        CaseStatus status, int activeTaskCount, bool allTasksCompleted, bool anyBlocked,
        bool anyInProgress, bool anyStarted, bool openRework, bool pendingInspection,
        bool hasAnyInspection, bool latestFailed, bool approvedInspection, bool hasHold,
        bool hasPlannedSchedule, string shipmentStatus)
    {
        if (status == CaseStatus.Draft) return CaseTrackingStatuses.Draft;
        if (status == CaseStatus.Rejected) return CaseTrackingStatuses.Rejected;
        if (status == CaseStatus.Cancelled) return CaseTrackingStatuses.Cancelled;
        if (status == CaseStatus.Submitted) return CaseTrackingStatuses.Received;

        if (status == CaseStatus.Completed)
        {
            if (shipmentStatus == "Delivered") return CaseTrackingStatuses.Delivered;
            if (shipmentStatus == "HandedOver") return CaseTrackingStatuses.Dispatched;
            return CaseTrackingStatuses.ReadyForDispatch;
        }

        if (status != CaseStatus.Accepted) return CaseTrackingStatuses.Unknown;

        if (hasHold) return CaseTrackingStatuses.OnHold;
        if (anyBlocked) return CaseTrackingStatuses.Paused;
        if (latestFailed || openRework) return CaseTrackingStatuses.Rework;
        if (activeTaskCount == 0) return CaseTrackingStatuses.Preparing;
        if (allTasksCompleted)
        {
            if (!hasAnyInspection) return CaseTrackingStatuses.Finishing;
            if (latestFailed) return CaseTrackingStatuses.Rework;
            if (pendingInspection) return CaseTrackingStatuses.QualityReview;
            if (approvedInspection) return CaseTrackingStatuses.ReadyForDispatch;
            return CaseTrackingStatuses.Finishing;
        }
        if (anyInProgress || anyStarted) return CaseTrackingStatuses.InProduction;
        if (hasPlannedSchedule) return CaseTrackingStatuses.Scheduled;
        return CaseTrackingStatuses.Preparing;
    }

    private static IReadOnlyList<CaseTrackingMilestone> BuildMilestones(
        Case kase, IReadOnlyList<CaseTrackingSourceTask> activeTasks, bool allTasksCompleted,
        bool anyBlocked, bool anyInProgress, bool anyStarted, bool openRework,
        IReadOnlyList<CaseTrackingSourceInspection> inspections,
        CaseTrackingSourceInspection? latestInspection, bool pendingInspection,
        bool latestFailed, bool approvedInspection, CaseTrackingSourceShipment? latestShipment,
        string shipmentStatus)
    {
        var list = new List<CaseTrackingMilestone>();

        // 1. Submitted.
        var submittedAt = kase.SubmittedAtUtc;
        var submittedState = submittedAt.HasValue
            ? CaseTrackingMilestoneStates.Completed
            : kase.Status == CaseStatus.Draft
                ? CaseTrackingMilestoneStates.Upcoming
                : CaseTrackingMilestoneStates.Unknown;
        list.Add(New("submitted", submittedState, submittedAt, "case", 1, false));

        // 2. Accepted.
        var acceptedState =
            kase.Status is CaseStatus.Accepted or CaseStatus.Completed ? CaseTrackingMilestoneStates.Completed
            : kase.Status == CaseStatus.Rejected ? CaseTrackingMilestoneStates.Blocked
            : kase.Status == CaseStatus.Cancelled && !kase.DecidedAtUtc.HasValue ? CaseTrackingMilestoneStates.NotApplicable
            : kase.Status == CaseStatus.Submitted ? CaseTrackingMilestoneStates.Current
            : kase.Status == CaseStatus.Draft ? CaseTrackingMilestoneStates.Upcoming
            : CaseTrackingMilestoneStates.Unknown;
        var acceptedAt = kase.Status is CaseStatus.Accepted or CaseStatus.Completed ? kase.DecidedAtUtc : null;
        list.Add(New("accepted", acceptedState, acceptedAt, "case", 2, false));

        // 3. Production.
        string productionState;
        DateTimeOffset? productionAt = null;
        var reopened = false;
        if (activeTasks.Count == 0)
        {
            productionState = kase.Status is CaseStatus.Accepted or CaseStatus.Completed
                ? CaseTrackingMilestoneStates.Upcoming
                : kase.Status is CaseStatus.Rejected or CaseStatus.Cancelled
                    ? CaseTrackingMilestoneStates.NotApplicable
                    : CaseTrackingMilestoneStates.Upcoming;
        }
        else if (allTasksCompleted)
        {
            productionState = CaseTrackingMilestoneStates.Completed;
            productionAt = activeTasks.Max(t => t.CompletedAtUtc);
        }
        else if (anyBlocked)
        {
            productionState = CaseTrackingMilestoneStates.Blocked;
        }
        else if (anyStarted || anyInProgress || openRework)
        {
            productionState = CaseTrackingMilestoneStates.Current;
            reopened = openRework && activeTasks.Any(t => t.Kind == "Rework" && t.Status == "Completed");
        }
        else
        {
            productionState = CaseTrackingMilestoneStates.Upcoming;
        }
        list.Add(New("production", productionState, productionAt, "production", 3, reopened));

        // 4. Quality.
        string qualityState;
        DateTimeOffset? qualityAt = null;
        if (latestInspection is null)
        {
            qualityState = kase.Status == CaseStatus.Completed
                ? CaseTrackingMilestoneStates.Unknown
                : kase.Status is CaseStatus.Rejected or CaseStatus.Cancelled
                    ? CaseTrackingMilestoneStates.NotApplicable
                    : CaseTrackingMilestoneStates.Upcoming;
        }
        else if (latestFailed)
        {
            qualityState = CaseTrackingMilestoneStates.Blocked;
        }
        else if (pendingInspection)
        {
            qualityState = CaseTrackingMilestoneStates.Current;
        }
        else if (approvedInspection)
        {
            qualityState = CaseTrackingMilestoneStates.Completed;
            qualityAt = latestInspection.ReviewedAtUtc ?? latestInspection.CreatedAtUtc;
        }
        else
        {
            qualityState = CaseTrackingMilestoneStates.Current;
        }
        list.Add(New("quality", qualityState, qualityAt, "quality", 4, false));

        // 5. Ready for dispatch (laboratory work complete).
        string readyState;
        if (kase.Status == CaseStatus.Completed)
            readyState = CaseTrackingMilestoneStates.Completed;
        else if (kase.Status is CaseStatus.Cancelled or CaseStatus.Rejected)
            readyState = CaseTrackingMilestoneStates.NotApplicable;
        else if (allTasksCompleted && approvedInspection)
            readyState = CaseTrackingMilestoneStates.Current;
        else
            readyState = CaseTrackingMilestoneStates.Upcoming;
        list.Add(New("ready", readyState, kase.Status == CaseStatus.Completed ? kase.DecidedAtUtc : null,
            "case", 5, false));

        // 6. Dispatched.
        string dispatchState;
        DateTimeOffset? dispatchAt = null;
        if (shipmentStatus is "HandedOver" or "Delivered")
        {
            dispatchState = CaseTrackingMilestoneStates.Completed;
            dispatchAt = latestShipment?.HandedOverAtUtc ?? latestShipment?.UpdatedAtUtc;
        }
        else if (shipmentStatus is "Failed" or "Returned")
        {
            dispatchState = CaseTrackingMilestoneStates.Blocked;
        }
        else if (kase.Status == CaseStatus.Completed)
        {
            dispatchState = CaseTrackingMilestoneStates.Current;
        }
        else if (kase.Status is CaseStatus.Cancelled or CaseStatus.Rejected)
        {
            dispatchState = CaseTrackingMilestoneStates.NotApplicable;
        }
        else
        {
            dispatchState = CaseTrackingMilestoneStates.Upcoming;
        }
        list.Add(New("dispatched", dispatchState, dispatchAt, "shipment", 6, false));

        // 7. Delivered.
        string deliveredState;
        DateTimeOffset? deliveredAt = null;
        if (shipmentStatus == "Delivered")
        {
            deliveredState = CaseTrackingMilestoneStates.Completed;
            deliveredAt = latestShipment?.DeliveredAtUtc ?? latestShipment?.UpdatedAtUtc;
        }
        else if (shipmentStatus is "Failed" or "Returned")
        {
            deliveredState = CaseTrackingMilestoneStates.Blocked;
        }
        else if (kase.Status is CaseStatus.Cancelled or CaseStatus.Rejected)
        {
            deliveredState = CaseTrackingMilestoneStates.NotApplicable;
        }
        else
        {
            deliveredState = CaseTrackingMilestoneStates.Upcoming;
        }
        list.Add(New("delivered", deliveredState, deliveredAt, "shipment", 7, false));

        return list;
    }

    private static CaseTrackingMilestone New(
        string code, string state, DateTimeOffset? at, string source, int sequence, bool reopened) =>
        new(code, state, reopened, at, source, sequence);
}
