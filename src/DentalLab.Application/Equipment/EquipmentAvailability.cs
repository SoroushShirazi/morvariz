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
    DateTimeOffset? SinceUtc);

public sealed record EquipmentAvailabilityView(
    string State,
    string Summary,
    IReadOnlyList<AvailabilityReasonView> Reasons,
    string DataCompleteness,
    IReadOnlyList<string> Unknowns,
    DateTimeOffset CalculatedAtUtc);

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

        if (equipment.Lifecycle == EquipmentLifecycle.Retired || equipment.Status == EquipmentStatus.Retired)
            reasons.Add(Block("retired", "This equipment is retired and is not an eligible production resource.",
                "equipment", equipment.EquipmentId));

        if (equipment.Lifecycle == EquipmentLifecycle.Registered)
            reasons.Add(Block("not-commissioned", "No commissioning completion is recorded for this equipment.",
                "equipment", equipment.EquipmentId));

        if (equipment.Status == EquipmentStatus.OutOfService)
            reasons.Add(Block("out-of-service",
                string.IsNullOrWhiteSpace(equipment.StatusReason)
                    ? "The equipment is marked out of service."
                    : $"The equipment is out of service: {equipment.StatusReason}",
                "equipment", equipment.EquipmentId));

        var openDowntime = facts.Downtime
            .Where(d => d.EquipmentId == equipment.EquipmentId && d.EndedAtUtc is null)
            .OrderByDescending(d => d.StartedAtUtc).FirstOrDefault();
        if (openDowntime is not null)
        {
            var expected = openDowntime.ExpectedEndAtUtc.HasValue
                ? $" Expected back: {openDowntime.ExpectedEndAtUtc:u}."
                : " No expected return time is recorded.";
            reasons.Add(Block("downtime-open", $"An open downtime interval is recorded: {openDowntime.Reason}.{expected}",
                "downtime", openDowntime.DowntimeId, openDowntime.StartedAtUtc));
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
            reasons.Add(Block(code,
                activeMaintenance.Status == MaintenanceStatus.AwaitingReturnToService
                    ? "Repair work is complete but an authorized return-to-service decision is still required."
                    : $"Maintenance is {activeMaintenance.Status}: {activeMaintenance.Title}.",
                "maintenance", activeMaintenance.OrderId, activeMaintenance.StartedAtUtc));
        }

        var overdueMaintenance = facts.Maintenance
            .Where(o => o.EquipmentId == equipment.EquipmentId && o.Status == MaintenanceStatus.Open
                && o.DueDate < today)
            .OrderBy(o => o.DueDate).FirstOrDefault();
        if (overdueMaintenance is not null && activeMaintenance is null)
            reasons.Add(Warn("maintenance-overdue",
                $"Preventive/inspection work is overdue since {overdueMaintenance.DueDate:yyyy-MM-dd}: {overdueMaintenance.Title}.",
                "maintenance", overdueMaintenance.OrderId, overdueMaintenance.CreatedAtUtc));

        var openIncident = facts.Incidents
            .Where(i => i.EquipmentId == equipment.EquipmentId
                && i.Status is not (EquipmentIncidentStatus.Resolved
                    or EquipmentIncidentStatus.Closed or EquipmentIncidentStatus.Cancelled))
            .OrderByDescending(i => i.ReportedAtUtc).FirstOrDefault();
        if (openIncident is not null && openDowntime is null
            && openIncident.Severity is EquipmentIncidentSeverity.High or EquipmentIncidentSeverity.Critical)
            reasons.Add(Warn("incident-open",
                $"A {openIncident.Severity} incident is still open: {openIncident.Description}",
                "incident", openIncident.IncidentId, openIncident.ReportedAtUtc));

        foreach (var restriction in facts.Restrictions
                     .Where(r => r.EquipmentId == equipment.EquipmentId && r.IsActive)
                     .OrderBy(r => r.AppliedAtUtc))
            reasons.Add(Block("restriction-active", $"{restriction.Kind} restriction: {restriction.Reason}",
                "restriction", restriction.RestrictionId, restriction.AppliedAtUtc));

        EvaluateCalibration(equipment, facts, today, reasons, unknowns);
        EvaluateWorkcell(equipment, facts, reasons);

        if (equipment.BranchId is null)
        {
            reasons.Add(Info("branch-unassigned", "No responsible branch is recorded.",
                "equipment", equipment.EquipmentId));
            unknowns.Add("Responsible branch is not assigned.");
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
        return new EquipmentAvailabilityView(state, summary, reasons, completeness, unknowns, now);
    }

    private static void EvaluateCalibration(DomainEquipment equipment, EquipmentCenterFacts facts,
        DateOnly today, List<AvailabilityReasonView> reasons, List<string> unknowns)
    {
        if (equipment.CalibrationApplicability == CalibrationApplicability.NotAssessed)
        {
            reasons.Add(Block("calibration-applicability-unassessed",
                "Calibration applicability has not been assessed for this equipment.",
                "equipment", equipment.EquipmentId));
            unknowns.Add("Calibration applicability is not assessed.");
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
                "calibration", null));
            unknowns.Add("No approved calibration record.");
            return;
        }
        if (latest.Result is CalibrationResult.Failed or CalibrationResult.OutOfTolerance)
        {
            reasons.Add(Block("calibration-failed",
                $"The latest approved calibration result is {latest.Result}. The equipment is restricted pending recalibration and review.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc));
            return;
        }
        if (latest.Result != CalibrationResult.Passed)
        {
            reasons.Add(Block("calibration-result-incomplete",
                "The latest approved calibration record does not contain a passing result.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc));
            unknowns.Add("Calibration result is not a passing result.");
            return;
        }
        if (!latest.DueAt.HasValue)
        {
            reasons.Add(Block("calibration-due-unknown",
                "The approved calibration has no recorded due date; validity cannot be established.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc));
            unknowns.Add("Calibration due date is unknown.");
            return;
        }
        if (latest.DueAt.Value < today)
        {
            reasons.Add(Block("calibration-expired",
                $"Calibration expired on {latest.DueAt:yyyy-MM-dd}.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc));
            return;
        }
        if (latest.DueAt.Value <= today.AddDays(30))
            reasons.Add(Warn("calibration-due-soon",
                $"Calibration is due on {latest.DueAt:yyyy-MM-dd}.",
                "calibration", latest.CalibrationId, latest.ReviewedAtUtc));

        var pending = facts.Calibrations
            .Where(c => c.EquipmentId == equipment.EquipmentId
                && c.ReviewStatus == CalibrationReviewStatus.Pending
                && c.PerformedAtUtc > (latest.PerformedAtUtc))
            .OrderByDescending(c => c.PerformedAtUtc).ThenByDescending(c => c.CreatedAtUtc).FirstOrDefault();
        if (pending is not null)
            reasons.Add(Warn("calibration-review-pending",
                "A newer calibration record is waiting for review; the approved record above remains authoritative.",
                "calibration", pending.CalibrationId, pending.PerformedAtUtc));
    }

    private static void EvaluateWorkcell(DomainEquipment equipment, EquipmentCenterFacts facts,
        List<AvailabilityReasonView> reasons)
    {
        var links = facts.WorkcellLinks.Where(l => l.EquipmentId == equipment.EquipmentId).ToList();
        if (links.Count == 0)
        {
            reasons.Add(Info("workcell-unassigned", "No Workcell is assigned.", "workcell", null));
            return;
        }
        var cells = facts.Workcells.Where(w => links.Any(l => l.WorkcellId == w.WorkcellId)).ToList();
        var active = cells.Where(w => w.IsActive).ToList();
        if (cells.Count == 0 || active.Count == 0)
        {
            reasons.Add(Block("workcell-inactive", "Every assigned Workcell is inactive or unavailable.",
                "workcell", links[0].WorkcellId));
            return;
        }
        if (active.Count > 1)
            reasons.Add(Warn("multiple-workcells",
                "More than one active Workcell is assigned; the current production resource is ambiguous.",
                "workcell", active[1].WorkcellId));
    }

    private static AvailabilityReasonView Block(string code, string message, string sourceKind,
        Guid? sourceId, DateTimeOffset? since = null) =>
        new(code, message, ReasonSeverity.Blocking, sourceKind, sourceId, since);

    private static AvailabilityReasonView Warn(string code, string message, string sourceKind,
        Guid? sourceId, DateTimeOffset? since = null) =>
        new(code, message, ReasonSeverity.Warning, sourceKind, sourceId, since);

    private static AvailabilityReasonView Info(string code, string message, string sourceKind,
        Guid? sourceId, DateTimeOffset? since = null) =>
        new(code, message, ReasonSeverity.Info, sourceKind, sourceId, since);
}
