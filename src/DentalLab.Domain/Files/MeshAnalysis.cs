// MP14: immutable technical analysis of one exact asset version.
// Rows reference an asset/version and an analyzer version; they never modify the
// source asset. Findings are separate rows so human dispositions can be recorded
// without rewriting the algorithm result. No clinical/manufacturing semantics.

namespace DentalLab.Domain.Files;

public sealed class MeshAnalysis
{
    public Guid AnalysisId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AssetId { get; set; }
    public int AssetVersion { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string DetectedFormat { get; set; } = string.Empty;
    /// <summary>Completed, Unsupported, or Failed.</summary>
    public string Status { get; set; } = string.Empty;
    public string AnalyzerVersion { get; set; } = string.Empty;
    public string SourceSha256 { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public int FindingCount { get; set; }
    public string MetricsJson { get; set; } = "{}";
    public string ChecksJson { get; set; } = "[]";
    public string MetadataJson { get; set; } = "{}";
}

public sealed class MeshAnalysisFinding
{
    public Guid FindingId { get; set; }
    public Guid AnalysisId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string? Evidence { get; set; }
    /// <summary>Open, Acknowledged, or NotApplicable. A disposition never changes
    /// the original severity/detail — it is a human annotation on top.</summary>
    public string Disposition { get; set; } = "Open";
    public string? ReviewNote { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class MeshAnalysisStatuses
{
    public const string Completed = "Completed";
    public const string Unsupported = "Unsupported";
    public const string Failed = "Failed";
}

public static class MeshFindingDispositions
{
    public const string Open = "Open";
    public const string Acknowledged = "Acknowledged";
    public const string NotApplicable = "NotApplicable";
    public static readonly string[] All = [Open, Acknowledged, NotApplicable];
    public static bool IsSupported(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

/// <summary>MP14: provenance for a conservative derived asset. The source row is
/// never modified; the derived row points at a new DigitalAsset that supersedes it.</summary>
public sealed class MeshDerivedAsset
{
    public Guid DerivedId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SourceAssetId { get; set; }
    public int SourceVersion { get; set; }
    public Guid AnalysisId { get; set; }
    public Guid DerivedAssetId { get; set; }
    public int DerivedVersion { get; set; }
    /// <summary>Closed allowlist; currently drop-degenerate-triangles.</summary>
    public string Operation { get; set; } = string.Empty;
    public string AlgorithmVersion { get; set; } = string.Empty;
    public int RemovedTriangleCount { get; set; }
    public int RemainingTriangleCount { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public static class MeshDerivedOperations
{
    public const string DropDegenerateTriangles = "drop-degenerate-triangles";
    public static readonly string[] All = [DropDegenerateTriangles];
    public static bool IsSupported(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}
