// Phase 32: one authoritative availability calculation. It combines only
// authoritative facts already persisted by the platform: operational status,
// administrative lifecycle, open downtime, active maintenance, approved
// calibration records, equipment restrictions and Workcell state. It never
// invents capacity, telemetry, utilization or compliance.

using DentalLab.Application.Equipment.Ports;
using DentalLab.Domain.Equipment;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.Application.Equipment;

public static class AvailabilityStates
{
    public const string Available = "Available";
    public const string Restricted = "Restricted";
    public const string Unavailable = "Unavailable";
    public const string RequiresReview = "RequiresReview";
}

public static class ReasonSeverity
{
    public const string Blocking = "Blocking";
    public const string Warning = "Warning";
    public const string Info = "Info";
}

public sealed record AvailabilityReasonView(
    string Code,
    string Message,
    string Severity,
    string SourceKind,
    Guid? SourceId,
    DateTimeOffset? SinceUtc,
    // Stable sentence key and its values; clients render Message from their own
    // locale dictionary and keep Message only as a fallback.
    string? MessageCode = null,
    IReadOnlyDictionary<string, string>? Values = null);

public sealed record EquipmentAvailabilityView(
    string State,
    string Summary,
    IReadOnlyList<AvailabilityReasonView> Reasons,
    string DataCompleteness,
    IReadOnlyList<string> Unknowns,
    DateTimeOffset CalculatedAtUtc,
    // Stable key for Summary and one per Unknowns entry.
    string? SummaryCode = null,
    IReadOnlyDictionary<string, string>? SummaryValues = null,
    IReadOnlyList<string>? UnknownCodes = null);

public static class EquipmentAvailabilityCalculator
{
    public static EquipmentAvailabilityView Evaluate(
        DomainEquipment equipment,
        EquipmentCenterFacts facts,
        DateOnly today,
        DateTimeOffset now)
    {
        var reasons = new List<AvailabilityReasonView>();
        var unknowns = new List<string>();
        var unknownCodes = new List<string>();
        void Unknown(string code, string text)
        {
            unknownCodes.Add(code);
            unknowns.Add(text);
        }

        if (equipment.Lifecycle == EquipmentLifecycle.Retired || equipment.Status == EquipmentStatus.Retired)
            reasons.Add(Block("retired", "This equipment is retired and is not an eligible production resource.",
                "equipment", equipment.EquipmentId, messageCode: "equipment.avail.retired"));

        if (equipment.Lifecycle == EquipmentLifecycle.Registered)
            reasons.Add(Block("not-commissioned", "No commissioning completion is recorded for this equipment.",
                "equipment", equipment.EquipmentId, messageCode: "equipment.avail.notCommissioned"));

        if (equipment.Status == EquipmentStatus.OutOfService)
        {
            var hasReason = !string.IsNullOrWhiteSpace(equipment.StatusReason);
            reasons.Add(Block("out-of-service",
                hasReason
                    ? $"The equipment is out of service: {equipment.StatusReason}"
                    : "The equipment is marked out of service.",
                "equipment", equipment.EquipmentId,
                messageCode: hasReason ? "equipment.avail.outOfServiceReason" : "equipment.avail.outOfService",
                values: hasReason ? V(("reason", equipment.StatusReason!)) : null));
        }

        var openDowntime = facts.Downtime
            .Where(d => d.EquipmentId == equipment.EquipmentId && d.EndedAtUtc is null)
            .OrderByDescending(d => d.StartedAtUtc).FirstOrDefault();
        if (openDowntime is not null)
        {
            var expected = openDowntime.ExpectedEndAtUtc.HasValue
                ? $" Expected back: {openDowntime.ExpectedEndAtUtc:u}."
                : " No expected return time is recorded.";
            reasons.Add(Block("downtime-open", $"An open downtime interval is recorded: {openDowntime.Reason}.{expected}",
                "downtime", openDowntime.DowntimeId, openDowntime.StartedAtUtc,
                messageCode: openDowntime.ExpectedEndAtUtc.HasValue
                    ? "equipment.avail.downtimeOpenExpected" : "equipment.avail.downtimeOpen",
                values: openDowntime.ExpectedEndAtUtc.HasValue
                    ? V(("reason", openDowntime.Reason), ("date", openDowntime.ExpectedEndAtUtc.Value.ToString("yyyy-MM-dd")))
                    : V(("reason", openDowntime.Reason))));
        }

        var activeMaintenance = facts.Maintenance
            .Where(o => o.EquipmentId == equipment.EquipmentId
                && o.Status is MaintenanceStatus.InProgress or MaintenanceStatus.Blocked
                    or MaintenanceStatus.AwaitingParts or MaintenanceStatus.AwaitingService
                    or MaintenanceStatus.AwaitingReturnToService)
            .OrderBy(o => o.DueDate).FirstOrDefault();
        if (activeMaintenance is not null)
        {
            var code = activeMaintenance.Status == MaintenanceStatus.AwaitingReturnToService
                ? "awaiting-return-to-service"
                : "maintenance-active";
            var awaitingRts = activeMaintenance.Status == MaintenanceStatus.AwaitingReturnToService;
            reasons.Add(Block(code,
                awaitingRts
                    ? "Repair work is complete but an authorized return-to-service decision is still required."
                    : $"Maintenance is {activeMaintenance.Status}: {activeMaintenance.Title}.",
                "maintenance", activeMaintenance.OrderId, activeMaintenance.StartedAtUtc,
                messageCode: awaitingRts ? "equipment.avail.awaitingReturnToService" : "equipment.avail.maintenanceActive",
                values: awaitingRts ? null : V(("status", activeMaintenance.Status.ToString()),
                    ("title", activeMaintenance.Title))));
        }

        var overdueMaintenance = facts.Maintenance
            .Where(o => o.EquipmentId == equipment.EquipmentId && o.Status == MaintenanceStatus.Open
                && o.DueDate < today)
            .OrderBy(o => o.DueDate).FirstOrDefault();
        if (overdueMaintenance is not null && activeMaintenance is null)
            reasons.Add(Warn("maintenance-overdue",
                $"Preventive/inspection work is overdue since {overdueMaintenance.DueDate:yyyy-MM-dd}: {overdueMaintenance.Title}.",
                "maintenance", overdueMaintenance.OrderId, overdueMaintenance.CreatedAtUtc,
                "equipment.avail.maintenanceOverdue",
                V(("date", overdueMaintenance.DueDate.ToString("yyyy-MM-dd")), ("title", overdueMaintenance.Title))));

        var openIncident = facts.Incidents
            .Where(i => i.EquipmentId == equipment.EquipmentId
                && i.Status is not (EquipmentIncidentStatus.Resolved
                    or EquipmentIncidentStatus.Closed or EquipmentIncidentStatus.Cancelled))
            .OrderByDescending(i => i.ReportedAtUtc).FirstOrDefault();
        if (openIncident is not null && openDowntime is null
            && openIncident.Severity is EquipmentIncidentSeverity.High or EquipmentIncidentSeverity.Critical)
            reasons.Add(Warn("incident-open",
                $"A {openIncident.Severity} incident is still open: {openIncident.Description}",
                "incident", openIncident.IncidentId, openIncident.ReportedAtUtc,
                "equipment.avail.incidentOpen",
                V(("severity", openIncident.Severity.ToString()), ("description", openIncident.Description))));

        foreach (var restriction in facts.Restrictions
                     .Where(r => r.EquipmentId == equipment.EquipmentId && r.IsActive)
                     .OrderBy(r => r.AppliedAtUtc))
            reasons.Add(Block("restriction-active", $"{restriction.Kind} restriction: {restriction.Reason}",
                "restriction", restriction.RestrictionId, restriction.AppliedAtUtc,
                "equipment.avail.restrictionActive",
                V(("kind", restriction.Kind.ToString()), ("reason", restriction.Reason))));

        EvaluateCalibration(equipment, facts, today, reasons, unknowns, unknownCodes);
        EvaluateWorkcell(equipment, facts, reasons);

        if (equipment.BranchId is null)
        {
            reasons.Add(Info("branch-unassigned", "No responsible branch is recorded.",
                "equipment", equipment.EquipmentId, messageCode: "equipment.avail.branchUnassigned"));
            Unknown("equipment.avail.unknown.branch", "Responsible branch is not assigned.");
        }

        var blocking = reasons.Where(r => r.Severity == ReasonSeverity.Blocking).ToList();
        var warnings = reasons.Where(r => r.Severity == ReasonSeverity.Warning).ToList();
        var state = blocking.Count > 0
            ? AvailabilityStates.Unavailable
            : unknowns.Count > 0 ? AvailabilityStates.RequiresReview
            : warnings.Count > 0 ? AvailabilityStates.Restricted
            : AvailabilityStates.Available;
        var completeness = unknowns.Count > 0 ? "Incomplete"
            : reasons.Any(r => r.Severity == ReasonSeverity.Warning) ? "Partial"
            : "Complete";
        var summary = reasons.Count == 0
            ? "No blocking restriction is recorded. This is a data-derived availability state, not a certification."
            : reasons[0].Message;
        var summaryCode = reasons.Count == 0 ? "equipment.avail.summaryNone" : reasons[0].MessageCode;
        return new EquipmentAvailabilityView(state, summary, reasons, completeness, unknowns, now,
            summaryCode, reasons.Count == 0 ? null : reasons[0].Values, unknownCodes);
    }

    private static void EvaluateCalibration(DomainEquipment equipment, EquipmentCenterFacts facts,
        DateOnly today, List<AvailabilityReasonView> reasons, List<string> unknowns,
        List<string> unknownCodes)
    {
        void Unknown(string code, string text)
        {
            unknownCodes.Add(code);
            unknowns.Add(text);
        }

        if (equipment.CalibrationApplicability == CalibrationApplicability.NotAssessed)
        {
            reasons.Add(Block("calibration-applicability-unassessed",
                "Calibration applicability has not been assessed for this equipment.",
                "equipment", equipment.EquipmentId,
                messageCode: "equipment.avail.calibrationUnassessed"));
            Unknown("equipment.avail.unknown.calibrationApplicability",
                "Calibration applicability is not assessed.");
            return;
        }
        if (equipment.CalibrationApplicability == CalibrationApplicability.NotRequired) return;

        var approved = facts.Calibrations
            .Where(c => c.EquipmentId == equipment.EquipmentId
                && c.ReviewStatus == CalibrationReviewStatus.Approved)
            .OrderByDescending(c => c.PerformedAtUtc).ThenByDescending(c => c.CreatedAtUtc).ToList();
        var latest = approved.FirstOrDefault();
        if (latest is null)
        {
            reasons.Add(Block("calibration-missing",
                "This equipment requires calibration but no approved calibration record exists.",
                "calibration", null, messageCode: "equipment.avail.calibrationMissing"));
            Unknown("equipment.avail.unknown.calibrationRecord", "No approved calibration record.");
            return;
        }
        if (latest.Result is CalibrationResult.Failed or CalibrationResult.OutOfTolerance)
        {
            reasons.Add(Block("calibration-failed",
                $"The latest approved calibration result is {latest.Result}. The equipment is restricted pending recalibration and review.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc,
                "equipment.avail.calibrationFailed",
                V(("result", latest.Result.ToString()))));
            return;
        }
        if (latest.Result != CalibrationResult.Passed)
        {
            reasons.Add(Block("calibration-result-incomplete",
                "The latest approved calibration record does not contain a passing result.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc,
                messageCode: "equipment.avail.calibrationIncomplete"));
            Unknown("equipment.avail.unknown.calibrationResult",
                "Calibration result is not a passing result.");
            return;
        }
        if (!latest.DueAt.HasValue)
        {
            reasons.Add(Block("calibration-due-unknown",
                "The approved calibration has no recorded due date; validity cannot be established.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc,
                messageCode: "equipment.avail.calibrationDueUnknown"));
            Unknown("equipment.avail.unknown.calibrationDue", "Calibration due date is unknown.");
            return;
        }
        if (latest.DueAt.Value < today)
        {
            reasons.Add(Block("calibration-expired",
                $"Calibration expired on {latest.DueAt:yyyy-MM-dd}.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc,
                "equipment.avail.calibrationExpired",
                V(("date", latest.DueAt.Value.ToString("yyyy-MM-dd")))));
            return;
        }
        if (latest.DueAt.Value <= today.AddDays(30))
            reasons.Add(Warn("calibration-due-soon",
                $"Calibration is due on {latest.DueAt:yyyy-MM-dd}.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc,
                "equipment.avail.calibrationDueSoon",
                V(("date", latest.DueAt.Value.ToString("yyyy-MM-dd")))));

        var pending = facts.Calibrations
            .Where(c => c.EquipmentId == equipment.EquipmentId
                && c.ReviewStatus == CalibrationReviewStatus.Pending
                && c.PerformedAtUtc > (latest.PerformedAtUtc))
            .OrderByDescending(c => c.PerformedAtUtc).ThenByDescending(c => c.CreatedAtUtc).FirstOrDefault();
        if (pending is not null)
            reasons.Add(Warn("calibration-review-pending",
                "A newer calibration record is waiting for review; the approved record above remains authoritative.",
                "calibration", pending.CalibrationId, pending.PerformedAtUtc,
                "equipment.avail.calibrationReviewPending"));
    }

    private static void EvaluateWorkcell(DomainEquipment equipment, EquipmentCenterFacts facts,
        List<AvailabilityReasonView> reasons)
    {
        var links = facts.WorkcellLinks.Where(l => l.EquipmentId == equipment.EquipmentId).ToList();
        if (links.Count == 0)
        {
            reasons.Add(Info("workcell-unassigned", "No Workcell is assigned.", "workcell", null,
                messageCode: "equipment.avail.workcellUnassigned"));
            return;
        }
        var cells = facts.Workcells.Where(w => links.Any(l => l.WorkcellId == w.WorkcellId)).ToList();
        var active = cells.Where(w => w.IsActive).ToList();
        if (cells.Count == 0 || active.Count == 0)
        {
            reasons.Add(Block("workcell-inactive", "Every assigned Workcell is inactive or unavailable.",
                "workcell", links[0].WorkcellId, messageCode: "equipment.avail.workcellInactive"));
            return;
        }
        if (active.Count > 1)
            reasons.Add(Warn("multiple-workcells",
                "More than one active Workcell is assigned; the current production resource is ambiguous.",
                "workcell", active[1].WorkcellId, messageCode: "equipment.avail.multipleWorkcells"));
    }

    private static IReadOnlyDictionary<string, string> V(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value);

    private static AvailabilityReasonView Block(string code, string message, string sourceKind,
        Guid? sourceId, DateTimeOffset? since = null, string? messageCode = null,
        IReadOnlyDictionary<string, string>? values = null) =>
        new(code, message, ReasonSeverity.Blocking, sourceKind, sourceId, since, messageCode, values);

    private static AvailabilityReasonView Warn(string code, string message, string sourceKind,
        Guid? sourceId, DateTimeOffset? since = null, string? messageCode = null,
        IReadOnlyDictionary<string, string>? values = null) =>
        new(code, message, ReasonSeverity.Warning, sourceKind, sourceId, since, messageCode, values);

    private static AvailabilityReasonView Info(string code, string message, string sourceKind,
        Guid? sourceId, DateTimeOffset? since = null, string? messageCode = null,
        IReadOnlyDictionary<string, string>? values = null) =>
        new(code, message, ReasonSeverity.Info, sourceKind, sourceId, since, messageCode, values);
}
