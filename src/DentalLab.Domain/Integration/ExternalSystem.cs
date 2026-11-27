// Batch86: vendor-neutral integration registry. External systems are
// organization-curated records — registration is not connectivity.
// LastSuccess/LastFailure derive ONLY from actual job executions, never
// from registration or timers. CredentialRef is a reference NAME (env var
// slot); values are never stored here (no secret manager exists in-repo).

namespace DentalLab.Domain.Integration;

public enum ExternalSystemCategory
{
    CadSoftware = 0,
    CamSoftware = 1,
    Scanner = 2,
    Mill = 3,
    Printer3D = 4,
    WashCure = 5,
    SinterFurnace = 6,
    FileExchange = 7,
    Other = 99
}

public enum ConnectorKind
{
    FileBased = 0,
    TestAdapter = 1
}

public enum ConnectorStatus
{
    Enabled = 0,
    Disabled = 1
}

public sealed class ExternalSystem
{
    public Guid ConnectorId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Vendor { get; set; }
    public ExternalSystemCategory Category { get; set; } = ExternalSystemCategory.Other;
    public ConnectorKind ConnectorKind { get; set; } = ConnectorKind.FileBased;
    /// <summary>Connector implementation version stamped at registration (never user-editable).</summary>
    public string ConnectorVersion { get; set; } = string.Empty;
    /// <summary>Declared capabilities, comma-separated, from the known vocabulary.</summary>
    public string Capabilities { get; set; } = string.Empty;
    /// <summary>Non-secret configuration JSON (validated keys only; secret-looking keys rejected).</summary>
    public string? ConfigJson { get; set; }
    public int ConfigVersion { get; set; } = 1;
    /// <summary>Auth method label only (None | CredentialReference). No values.</summary>
    public string AuthMethod { get; set; } = "None";
    /// <summary>Reference NAME (e.g. env var slot), never a secret value.</summary>
    public string? CredentialRef { get; set; }
    /// <summary>Optional link to a real equipment record (same org, validated).</summary>
    public Guid? EquipmentId { get; set; }
    public ConnectorStatus Status { get; set; } = ConnectorStatus.Enabled;
    public DateTimeOffset? LastSuccessAtUtc { get; set; }
    public DateTimeOffset? LastFailureAtUtc { get; set; }
    /// <summary>Truncated, redacted diagnostic (ids only; never config values).</summary>
    public string? LastError { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum PackageDirection
{
    Export = 0,
    Import = 1
}

public sealed class ExchangePackage
{
    public Guid PackageId { get; set; }
    public Guid OrgId { get; set; }
    public PackageDirection Direction { get; set; }
    public Guid CaseId { get; set; }
    public Guid? HandoffId { get; set; }
    public Guid AssetId { get; set; }
    public int AssetVersion { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    /// <summary>Versioned manifest JSON (internal-v1 mapping; see IntegrationManifest).</summary>
    public string ManifestJson { get; set; } = string.Empty;
    public string PackageVersion { get; set; } = "1.0";
    public Guid? ConnectorId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public enum IntegrationJobOperation
{
    ExportPackage = 0,
    ValidateImport = 1,
    TestConnection = 2,
    StatusQuery = 3
}

public enum IntegrationJobStatus
{
    Queued = 0,
    Running = 1,
    Succeeded = 2,
    Failed = 3,
    Cancelled = 4,
    /// <summary>Reserved for future async connectors; unreachable with current
    /// synchronous safe operations (documented, never fabricated).</summary>
    Unknown = 5
}

public sealed class IntegrationJob
{
    public Guid JobId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ConnectorId { get; set; }
    /// <summary>Connector implementation version that executed this job.</summary>
    public string ConnectorVersion { get; set; } = string.Empty;
    public IntegrationJobOperation Operation { get; set; }
    /// <summary>Client-supplied idempotency key (unique per org; replays return the original).</summary>
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? CaseId { get; set; }
    public Guid? PackageId { get; set; }
    public Guid? AssetId { get; set; }
    public Guid? HandoffId { get; set; }
    public IntegrationJobStatus Status { get; set; } = IntegrationJobStatus.Queued;
    public int AttemptCount { get; set; }
    /// <summary>Truncated, redacted diagnostic (ids only; never config values or secrets).</summary>
    public string? LastError { get; set; }
    /// <summary>External-system job id, when a real connector returns one. Null for
    /// file-based and simulated executions (never fabricated).</summary>
    public string? ExternalJobId { get; set; }
    public string? ResultSummary { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
