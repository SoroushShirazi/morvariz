// Batch94: saved report configurations. Owner-private by product rule (same
// convention as TaskSavedView): the filter SHAPE is validated against the
// report contract; JSON keeps the row forward-compatible without schema churn.

namespace DentalLab.Domain.Analytics;

public static class ReportTypes
{
    public const string Executive = "executive";
    public const string Production = "production";
    public const string Quality = "quality";
    public const string Material = "material";
    public const string Finance = "finance";
    public const string Clinic = "clinic";
    public const string Supplier = "supplier";
    public const string Branch = "branch";

    public static readonly string[] All = [Executive, Production, Quality, Material, Finance, Clinic, Supplier, Branch];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class SavedReport
{
    public Guid ReportId { get; set; }
    public Guid OrgId { get; set; }
    public Guid OwnerMembershipId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ReportType { get; set; } = ReportTypes.Executive;
    public string? Dimension { get; set; }
    /// <summary>Validated filter preset: {branchId?,clinicId?,supplierId?,status?,from?,to?}.</summary>
    public string FiltersJson { get; set; } = "{}";
    /// <summary>Metric catalog version the configuration was saved against.</summary>
    public int MetricVersion { get; set; } = MetricVersions.Current;
    /// <summary>Feature 44: shared reports are visible to org members with
    /// reports.view. Owner-private otherwise.</summary>
    public bool IsShared { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class ReportRunStatuses
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public static readonly string[] All = [Queued, Running, Succeeded, Failed];
}

/// <summary>Feature 44: a persisted execution artifact of a saved report.
/// Bounded history (latest N per report); the executed snapshot is never
/// mutated, only superseded by newer runs.</summary>
public sealed class ReportRun
{
    public Guid RunId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ReportId { get; set; }
    public Guid TriggeredByMembershipId { get; set; }
    public bool ScheduledRun { get; set; }
    public string Status { get; set; } = ReportRunStatuses.Queued;
    /// <summary>Serialized ExecutedReport snapshot (null until Succeeded).</summary>
    public string? ResultJson { get; set; }
    public string? Error { get; set; }
    /// <summary>Feature 44b: the schedule cycle this run belongs to. Equality
    /// on (ReportId, TriggeredBy, ScheduledDueAtUtc) makes at-least-once
    /// redelivery idempotent per cycle (null for manual runs).</summary>
    public DateTimeOffset? ScheduledDueAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class ReportScheduleFrequencies
{
    public const string Daily = "Daily";
    public const string Weekly = "Weekly";
    public static readonly string[] All = [Daily, Weekly];
}

/// <summary>Feature 44: a recurring execution subscription for a saved report.
/// The monitor enqueues due schedules; delivery notifies the owner.</summary>
public sealed class ReportSchedule
{
    public Guid ScheduleId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ReportId { get; set; }
    public Guid OwnerMembershipId { get; set; }
    public string Frequency { get; set; } = ReportScheduleFrequencies.Daily;
    public bool Enabled { get; set; } = true;
    public DateTimeOffset NextRunAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Metric catalog versions. Bump when a calculation's semantics
/// change; saved reports keep the version they were written against so old
/// reports are never silently reinterpreted.</summary>
public static class MetricVersions
{
    // Feature 41: v2 adds customer-success segments; v1 metrics keep their meaning.
    public const int Current = 2;
}
