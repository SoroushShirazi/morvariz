// G44 (fazes 431-440): catalog CSV import jobs.
// A job parses + validates a CSV into normalized rows WITHOUT persisting catalog
// records (preview), then applies them on explicit execute via CatalogService
// (the authoritative validator). File bytes are NEVER persisted — only name,
// size, and SHA-256 (privacy + retention by design). Re-execution and re-upload
// are safe: existing codes are skipped as duplicates, never duplicated.
// Tenant == OrgId; cross-org/unknown ids are blind 404s.

namespace DentalLab.Domain.Import;

public enum ImportJobStatus
{
    Draft = 0,
    Previewed = 1,
    Executed = 2,
    Failed = 3
}

public sealed class ImportJob
{
    public Guid JobId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Only "catalog-item" is supported; other entities stay NOT_STARTED.</summary>
    public string Entity { get; set; } = "catalog-item";
    public string FileName { get; set; } = string.Empty;
    public string FileHash { get; set; } = string.Empty;
    public long FileSize { get; set; }
    /// <summary>Field → zero-based column index JSON (validated at upload).</summary>
    public string MappingJson { get; set; } = "{}";
    public ImportJobStatus Status { get; set; } = ImportJobStatus.Draft;
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int InvalidRows { get; set; }
    public int DuplicateRows { get; set; }
    /// <summary>Normalized valid rows JSON (capped at MaxRows); drives execute.</summary>
    public string RowsJson { get; set; } = "[]";
    /// <summary>Preview row outcomes JSON (valid/invalid/duplicate with errors).</summary>
    public string PreviewJson { get; set; } = "[]";
    /// <summary>Per-row execute outcomes JSON (empty until executed).</summary>
    public string ResultsJson { get; set; } = "[]";
    public int CreatedCount { get; set; }
    public int SkippedCount { get; set; }
    public int FailedCount { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ExecutedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
