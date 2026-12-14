// Batch85: controlled technical documents. A document is an identity +
// lifecycle state; each revision is an immutable snapshot pointing at
// either an uploaded file (DigitalAsset, tenant-isolated, hashed) or an
// external URL (reference only, never fetched). Verification is an explicit
// human act recorded per revision — upload never implies verification.

namespace DentalLab.Domain.Knowledge;

public enum TechDocType
{
    DataSheet = 0,
    InstructionsForUse = 1,
    SafetyDataSheet = 2,
    Catalog = 3,
    EquipmentManual = 4,
    MaintenanceInstruction = 5,
    CalibrationCertificate = 6,
    HandlingInstruction = 7,
    IntegrationGuide = 8,
    Procedure = 9,
    InspectionProcedure = 10,
    Training = 11,
    QualityTemplate = 12,
    Other = 99
}

public enum TechDocStatus
{
    Draft = 0,
    InReview = 1,
    Approved = 2,
    Released = 3,
    Superseded = 4,
    Archived = 5
}

public enum TechDocAccess
{
    Internal = 0,
    Restricted = 1
}

public enum DocSourceType
{
    OfficialManufacturer = 0,
    AuthorizedDistributor = 1,
    Internal = 2,
    UserUpload = 3,
    PublicReference = 4,
    Unverified = 5
}

public enum DocVerification
{
    Unverified = 0,
    PendingVerification = 1,
    Verified = 2,
    Rejected = 3
}

public enum DocTargetKind
{
    InventoryItem = 0,
    Equipment = 1,
    CatalogItem = 2,
    ProcedureDoc = 3
}

public sealed class TechDocument
{
    public Guid DocId { get; set; }
    public Guid OrgId { get; set; }
    public string Title { get; set; } = string.Empty;
    public TechDocType Type { get; set; } = TechDocType.Other;
    public TechDocAccess Access { get; set; } = TechDocAccess.Internal;
    public TechDocStatus Status { get; set; } = TechDocStatus.Draft;
    /// <summary>Current (latest accepted) revision. Null until the first upload.</summary>
    public Guid? CurrentRevisionId { get; set; }
    /// <summary>Doc this one supersedes, if any (same org, any status except Archived).</summary>
    public Guid? SupersedesDocId { get; set; }
    /// <summary>Reviewer requested at submit time, if any. Advisory only.</summary>
    public Guid? ReviewerMembershipId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TechDocRevision
{
    public Guid RevisionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocId { get; set; }
    public int RevisionNumber { get; set; }
    /// <summary>Title snapshot at upload time.</summary>
    public string Title { get; set; } = string.Empty;
    /// <summary>Uploaded file (DigitalAsset, same org, never deleted). Null for URL-only references.</summary>
    public Guid? AssetId { get; set; }
    /// <summary>External reference. Displayed as a link, never proxied or fetched.</summary>
    public string? ExternalUrl { get; set; }
    public DocSourceType SourceType { get; set; } = DocSourceType.Unverified;
    public string? SourceUrl { get; set; }
    public DateTimeOffset? RetrievedAtUtc { get; set; }
    public DateOnly? PublicationDate { get; set; }
    public string? Language { get; set; }
    public DocVerification Verification { get; set; } = DocVerification.Unverified;
    public Guid? VerifiedByMembershipId { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public string? LicenseNote { get; set; }
    /// <summary>Why this revision was created.</summary>
    public string? Reason { get; set; }
    public Guid? SupersedesRevisionId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class TechDocStep
{
    public Guid StepId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocId { get; set; }
    public Guid RevisionId { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = string.Empty;
}

public sealed class TechDocLink
{
    public Guid LinkId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocId { get; set; }
    public DocTargetKind TargetKind { get; set; }
    /// <summary>Bare Guid; the target must exist in the same org at link time.</summary>
    public Guid TargetId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
