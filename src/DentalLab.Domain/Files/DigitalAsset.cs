// M07: digital assets (files) owned by an organization and optionally attached to a case.
// Bytes live in IFileStore (never in SQL); this entity holds metadata + the opaque storage key.
// Deletion is soft (IsDeleted + retention window) so case history never points at nothing,
// while the bytes are removed by the service. Tenant == OrgId; no cross-schema FKs (ADR-0008).

namespace DentalLab.Domain.Files;

public sealed class DigitalAsset
{
    public Guid AssetId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Original client filename, sanitized for display only — never a path.</summary>
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    /// <summary>Lowercase hex SHA-256 of the stored bytes (integrity + dedupe evidence).</summary>
    public string Sha256 { get; set; } = string.Empty;
    /// <summary>Opaque store key (tenant-prefixed, generated) — the only path-shaped value.</summary>
    public string StorageKey { get; set; } = string.Empty;
    public Guid UploadedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    /// <summary>
    /// G09-S1 file versions: optional link to the asset this upload supersedes.
    /// Chains only (one successor per asset, enforced by a filtered unique index);
    /// no auto-attach — the new version is linked to cases only by explicit action.
    /// </summary>
    public Guid? SupersedesAssetId { get; set; }
    /// <summary>Denormalized chain depth: 1 for an original upload, predecessor + 1 otherwise.</summary>
    public int Version { get; set; } = 1;
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Explicit many-to-many between a case and an asset (an asset may serve several cases).</summary>
public sealed class CaseAssetLink
{
    public Guid CaseAssetLinkId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid AssetId { get; set; }
    /// <summary>Batch106: dental scan role of THIS link (upper-arch, prepared-tooth,
    /// antagonist, ...). Null = unassigned. Case-scoped on purpose: the asset row
    /// stays immutable and reusable; the role is an explicit human decision.</summary>
    public string? Role { get; set; }
    /// <summary>Feature 37 (M115): whether the portal can show this link to the
    /// clinic. Never inferred from roles — an explicit, audited decision.</summary>
    public bool PortalVisible { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
}

/// <summary>Batch106: controlled scan-role vocabulary for case-asset links.
/// Closed allowlist (IsSupported) — no free-text roles, no "Other 1..3".</summary>
public static class AssetScanRole
{
    public const string UpperArch = "upper-arch";
    public const string LowerArch = "lower-arch";
    public const string Antagonist = "antagonist";
    public const string BiteRegistration = "bite-registration";
    public const string PreparedTooth = "prepared-tooth";
    public const string PreOperative = "pre-operative";
    public const string ImplantScanBody = "implant-scan-body";
    public const string Gingival = "gingival";
    public const string Die = "die";
    public const string ModelScan = "model-scan";
    public const string WaxUp = "wax-up";
    public const string ExistingRestoration = "existing-restoration";
    public const string Reference = "reference";

    public static readonly string[] All =
    [
        UpperArch, LowerArch, Antagonist, BiteRegistration, PreparedTooth,
        PreOperative, ImplantScanBody, Gingival, Die, ModelScan, WaxUp,
        ExistingRestoration, Reference
    ];

    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}
