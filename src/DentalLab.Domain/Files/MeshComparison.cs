// MP16: immutable model-comparison execution and result provenance.
// One row = one exact reference/target pair + algorithm/configuration.
// Historical rows are never overwritten; a new algorithm/config creates a new row.

namespace DentalLab.Domain.Files;

public static class MeshComparisonStatuses
{
    public const string Completed = "Completed";
    public const string CompletedWithLimitations = "CompletedWithLimitations";
    public const string Incompatible = "Incompatible";
    public const string Failed = "Failed";
    public static readonly string[] All = [Completed, CompletedWithLimitations, Incompatible, Failed];
}

public static class MeshComparisonCompatibility
{
    public const string SameBinary = "same-binary";
    public const string DirectRaw = "direct-raw-coordinates";
    public const string DirectDeclared = "direct-declared-units";
    public const string UnitMismatch = "unit-mismatch";
    public const string Unsupported = "unsupported";
    public const string Failed = "failed";
    public static readonly string[] All = [SameBinary, DirectRaw, DirectDeclared, UnitMismatch, Unsupported, Failed];
}

public static class MeshComparisonAlgorithms
{
    public const string Version = "mp16.1";
    /// <summary>Deterministic sampled nearest-surface comparison. No registration; no signed distance.</summary>
    public const string SampledNearestSurface = "sampled-nearest-surface";
    public const string Configuration = "bidirectional;alignment=none;samples<=1200;heatmap<=4000;stride=ceil(n/max);unsigned";
}

public sealed class MeshComparison
{
    public Guid ComparisonId { get; set; }
    public Guid OrgId { get; set; }

    public Guid ReferenceAssetId { get; set; }
    public int ReferenceVersion { get; set; }
    public string ReferenceSha256 { get; set; } = string.Empty;
    public string ReferenceFileName { get; set; } = string.Empty;

    public Guid TargetAssetId { get; set; }
    public int TargetVersion { get; set; }
    public string TargetSha256 { get; set; } = string.Empty;
    public string TargetFileName { get; set; } = string.Empty;

    public string Status { get; set; } = MeshComparisonStatuses.Failed;
    public string Compatibility { get; set; } = MeshComparisonCompatibility.Failed;
    public string AlgorithmVersion { get; set; } = MeshComparisonAlgorithms.Version;
    public string ConfigurationHash { get; set; } = string.Empty;
    public string ConfigurationJson { get; set; } = "{}";

    public string? FileJson { get; set; }
    public string? MetadataJson { get; set; }
    public string? StructureJson { get; set; }
    public string? GeometryJson { get; set; }
    public string? FindingsJson { get; set; }

    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
