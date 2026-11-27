// MP24: document intelligence over the EXISTING DigitalAsset aggregate.
// A DigitalAsset remains the source of truth for bytes, hashing and file
// versioning. These rows add interpretation around that asset:
//   * DocumentProfile       — one logical document view per asset version.
//   * DocumentProcessingRun — append-only processing history per content hash.
//   * DocumentTextBlock     — page/section fragments of one run.
//   * DocumentMetadataCandidate / DocumentRelationship — suggestions, never facts.
//   * DocumentVerification  — explicit human decision pinned to asset + hash.
// No table stores file bytes, and no derived value may overwrite the original.

namespace DentalLab.Domain.Documents;

public enum DocumentFamily
{
    Unclassified = 0,
    Clinical = 1,
    Prescription = 2,
    Technical = 3,
    Manufacturer = 4,
    ProductDocumentation = 5,
    Manufacturing = 6,
    Quality = 7,
    Training = 8,
    Governance = 9,
    Commercial = 10,
    Administrative = 11,
    Supporting = 12
}

public enum DocumentSubtype
{
    Unknown = 0,
    OrderForm = 1,
    TechnicalSpecification = 2,
    InstructionsForUse = 3,
    ProductDatasheet = 4,
    SafetyDocument = 5,
    Certificate = 6,
    MaintenanceManual = 7,
    CalibrationRecord = 8,
    QualityReport = 9,
    InspectionReport = 10,
    WorkInstruction = 11,
    TrainingMaterial = 12,
    CaseReference = 13,
    Procedure = 14,
    Other = 99
}

public enum DocumentSourceType
{
    DirectUpload = 0,
    ClinicSubmission = 1,
    InternalUpload = 2,
    PartnerIntegration = 3,
    KnowledgeRepository = 4,
    ImportedArchive = 5,
    DerivedDocument = 6,
    GeneratedDocument = 7,
    ExternalSource = 8
}

public enum DocumentProcessingState
{
    Received = 0,
    Queued = 1,
    Processing = 2,
    Completed = 3,
    Partial = 4,
    Failed = 5,
    Unsupported = 6
}

public enum DocumentVerificationState
{
    Unverified = 0,
    PendingReview = 1,
    HumanVerified = 2,
    Rejected = 3
}

public enum DocumentClassificationSource
{
    Unknown = 0,
    UserSelected = 1,
    DeterministicRule = 2,
    ImportedMetadata = 3,
    HumanConfirmed = 4
}

public enum DocumentRunState
{
    Queued = 0,
    Running = 1,
    Completed = 2,
    Partial = 3,
    Failed = 4,
    Unsupported = 5
}

public static class DocumentVocab
{
    public static readonly string[] Families = Enum.GetNames<DocumentFamily>();
    public static readonly string[] Subtypes = Enum.GetNames<DocumentSubtype>();
    public static readonly string[] Sources = Enum.GetNames<DocumentSourceType>();

    public static bool TryFamily(string? value, out DocumentFamily parsed) =>
        Enum.TryParse(value, true, out parsed) && Enum.IsDefined(parsed);

    public static bool TrySubtype(string? value, out DocumentSubtype parsed) =>
        Enum.TryParse(value, true, out parsed) && Enum.IsDefined(parsed);

    public static bool TrySource(string? value, out DocumentSourceType parsed) =>
        Enum.TryParse(value, true, out parsed) && Enum.IsDefined(parsed);

    public static bool IsTerminal(DocumentProcessingState state) =>
        state is DocumentProcessingState.Completed or DocumentProcessingState.Partial
            or DocumentProcessingState.Failed or DocumentProcessingState.Unsupported;
}

/// <summary>Candidate lifecycle. Only human review moves a candidate to Accepted/
/// Corrected/Rejected; a later processing run may remove only Proposed rows.</summary>
public static class DocumentCandidateStatus
{
    public const string Proposed = "Proposed";
    public const string Accepted = "Accepted";
    public const string Corrected = "Corrected";
    public const string Rejected = "Rejected";

    public static bool IsOpen(string status) => status == Proposed;
    public static bool IsDecided(string status) =>
        status is Accepted or Corrected or Rejected;
}

public static class DocumentRelationshipStatus
{
    public const string Proposed = "Proposed";
    public const string Confirmed = "Confirmed";
    public const string Rejected = "Rejected";
}

/// <summary>How a relationship was established. Never collapse these into a score.</summary>
public static class DocumentRelationshipConfidence
{
    public const string ExplicitDatabase = "explicit-database";
    public const string ExactIdentifier = "exact-identifier";
    public const string DeterministicRule = "deterministic-rule";
    public const string Suggested = "suggested";
    public const string HumanConfirmed = "human-confirmed";
}

public static class DocumentRelationshipType
{
    public const string BelongsToCase = "belongs-to-case";
    public const string DescribesProduct = "describes-product";
    public const string IssuedByManufacturer = "issued-by-manufacturer";
    public const string IsKnowledgeRevision = "is-knowledge-revision";
    public const string LinksInventoryItem = "links-inventory-item";
    public const string LinksEquipment = "links-equipment";
    public const string LinksCatalogItem = "links-catalog-item";
    public const string IsAssetVersion = "is-asset-version";
}

public static class DocumentTargetKind
{
    public const string Case = "case";
    public const string Manufacturer = "manufacturer";
    public const string Product = "product";
    public const string KnowledgeDocument = "knowledge-document";
    public const string InventoryItem = "inventory-item";
    public const string Equipment = "equipment";
    public const string CatalogItem = "catalog-item";
    public const string Asset = "asset";
}

public static class DocumentQualityStatus
{
    public const string Pass = "PASS";
    public const string Warning = "WARNING";
    public const string Error = "ERROR";
    public const string NeedsReview = "NEEDS_REVIEW";
    public const string NotSupported = "NOT_SUPPORTED";
    public const string NotAssessed = "NOT_ASSESSED";
}

public static class DocumentQualityCheckKey
{
    public const string FileReadable = "file-readable";
    public const string FormatSupported = "format-supported";
    public const string NotEmpty = "not-empty";
    public const string TextAvailable = "text-available";
    public const string PageCountKnown = "page-count-known";
    public const string HashRecorded = "hash-recorded";
    public const string MetadataFound = "metadata-found";
    public const string RevisionFound = "revision-found";
    public const string DuplicateCandidate = "duplicate-candidate";
    public const string PartialExtraction = "partial-extraction";
}

public static class DocumentMetadataField
{
    public const string Title = "title";
    public const string DocumentNumber = "documentNumber";
    public const string DeclaredRevision = "declaredRevision";
    public const string PublicationDate = "publicationDate";
    public const string EffectiveDate = "effectiveDate";
    public const string ExpirationDate = "expirationDate";
    public const string ManufacturerName = "manufacturerName";
    public const string ProductName = "productName";
    public const string ProductCode = "productCode";
    public const string Language = "language";
    public const string Family = "classification.family";
    public const string Subtype = "classification.subtype";

    public static readonly string[] All =
    [
        Title, DocumentNumber, DeclaredRevision, PublicationDate, EffectiveDate,
        ExpirationDate, ManufacturerName, ProductName, ProductCode, Language,
        Family, Subtype
    ];
}

public static class DocumentVerificationDecision
{
    public const string Verified = "Verified";
    public const string Rejected = "Rejected";
}

public sealed class DocumentProfile
{
    public Guid DocumentId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>The immutable source of truth for bytes (same org). One profile per asset version.</summary>
    public Guid AssetId { get; set; }
    /// <summary>Asset SHA-256 snapshot; revision conflicts compare content, never upload time.</summary>
    public string ContentHash { get; set; } = string.Empty;
    /// <summary>Display title. Original filename is always kept on the asset; this is a separate value.</summary>
    public string Title { get; set; } = string.Empty;
    public DocumentFamily Family { get; set; } = DocumentFamily.Unclassified;
    public DocumentSubtype Subtype { get; set; } = DocumentSubtype.Unknown;
    public DocumentClassificationSource ClassificationSource { get; set; } = DocumentClassificationSource.Unknown;
    public DocumentSourceType SourceType { get; set; } = DocumentSourceType.DirectUpload;
    public DocumentProcessingState ProcessingState { get; set; } = DocumentProcessingState.Received;
    public DocumentVerificationState VerificationState { get; set; } = DocumentVerificationState.Unverified;
    /// <summary>Revision DECLARED by the source document (never the asset version).</summary>
    public string? DeclaredRevision { get; set; }
    /// <summary>Source document identifier declared in its content/user entry.</summary>
    public string? DocumentNumber { get; set; }
    public Guid? ManufacturerId { get; set; }
    public Guid? ProductId { get; set; }
    /// <summary>Extracted identity text kept even when no catalog match exists.</summary>
    public string? ManufacturerName { get; set; }
    public string? ProductName { get; set; }
    /// <summary>Only set when explicitly declared/selected; never guessed from the UI locale.</summary>
    public string? LanguageCode { get; set; }
    public string? LanguageBasis { get; set; }
    public int PageCount { get; set; }
    public int BlockCount { get; set; }
    public int ExtractedCharCount { get; set; }
    public string? ExtractionMethod { get; set; }
    public string? ProcessingVersion { get; set; }
    /// <summary>Run whose text blocks are the current evidence set for this profile.</summary>
    public Guid? CurrentRunId { get; set; }
    /// <summary>Derived technical quality summary (never clinical/regulatory validity).</summary>
    public string? QualityStatus { get; set; }
    public string? SummaryText { get; set; }
    public string? SummaryMethod { get; set; }
    public string? FailureCategory { get; set; }
    public string? FailureDetail { get; set; }
    public bool IsSuperseded { get; set; }
    public Guid? SupersededByDocumentId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DocumentProcessingRun
{
    public Guid RunId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocumentId { get; set; }
    public Guid AssetId { get; set; }
    /// <summary>Asset hash at processing time; binds the run to exact bytes.</summary>
    public string ContentHash { get; set; } = string.Empty;
    public int AttemptNumber { get; set; }
    public DocumentRunState State { get; set; } = DocumentRunState.Queued;
    public string Stage { get; set; } = "queued";
    public string? Method { get; set; }
    public string? Engine { get; set; }
    public string? EngineVersion { get; set; }
    public string? PolicyVersion { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public int PageCount { get; set; }
    public int BlockCount { get; set; }
    public int CharCount { get; set; }
    public string? ResultCode { get; set; }
    public string? ErrorCategory { get; set; }
    public string? ErrorMessage { get; set; }
    public Guid? TriggeredByMembershipId { get; set; }
    public Guid? RetryOfRunId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DocumentTextBlock
{
    public Guid BlockId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocumentId { get; set; }
    public Guid RunId { get; set; }
    /// <summary>1-based source page. 0 means the format has no page concept.</summary>
    public int PageNumber { get; set; }
    public int Ordinal { get; set; }
    /// <summary>paragraph | heading | table-row | line.</summary>
    public string Kind { get; set; } = "paragraph";
    public string? SectionTitle { get; set; }
    public string Text { get; set; } = string.Empty;
    public int CharCount { get; set; }
}

public sealed class DocumentMetadataCandidate
{
    public Guid CandidateId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocumentId { get; set; }
    public Guid RunId { get; set; }
    public string FieldKey { get; set; } = string.Empty;
    /// <summary>Exact source characters, preserved verbatim.</summary>
    public string? OriginalValue { get; set; }
    /// <summary>Deterministic normalization only when a verified rule applies; otherwise null.</summary>
    public string? NormalizedValue { get; set; }
    public string? SourceText { get; set; }
    public int? PageNumber { get; set; }
    /// <summary>regex-line-v1 | user-entry | exact-catalog-match ...</summary>
    public string Method { get; set; } = string.Empty;
    /// <summary>extracted-text | database | user | imported-metadata.</summary>
    public string SourceKind { get; set; } = "extracted-text";
    public string Status { get; set; } = DocumentCandidateStatus.Proposed;
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class DocumentRelationship
{
    public Guid RelationshipId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocumentId { get; set; }
    public string RelationshipType { get; set; } = string.Empty;
    public string TargetKind { get; set; } = string.Empty;
    public Guid TargetId { get; set; }
    /// <summary>Snapshot label at detection time; detail views re-verify the target still exists.</summary>
    public string TargetLabel { get; set; } = string.Empty;
    public string Confidence { get; set; } = DocumentRelationshipConfidence.Suggested;
    public string Status { get; set; } = DocumentRelationshipStatus.Proposed;
    public string? EvidenceText { get; set; }
    public int? EvidencePage { get; set; }
    public string? Method { get; set; }
    public Guid? ConfirmedByMembershipId { get; set; }
    public DateTimeOffset? ConfirmedAtUtc { get; set; }
    public Guid? CreatedByRunId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class DocumentVerification
{
    public Guid VerificationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocumentId { get; set; }
    /// <summary>Exact asset + hash + declared revision reviewed by the human.</summary>
    public Guid AssetId { get; set; }
    public string ContentHash { get; set; } = string.Empty;
    public string? DeclaredRevision { get; set; }
    public string Decision { get; set; } = DocumentVerificationDecision.Verified;
    /// <summary>What was verified (e.g. source-authenticity, document-identity). Not clinical approval.</summary>
    public string Scope { get; set; } = "document-identity";
    public string? Note { get; set; }
    public Guid ReviewerMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class DocumentClassificationReview
{
    public Guid ReviewId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocumentId { get; set; }
    public string? ProposedFamily { get; set; }
    public string? ProposedSubtype { get; set; }
    public string? Source { get; set; }
    public string Decision { get; set; } = "Confirmed";
    public DocumentFamily FinalFamily { get; set; }
    public DocumentSubtype FinalSubtype { get; set; }
    public string? Note { get; set; }
    public Guid ReviewerMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class DocumentQualityCheck
{
    public Guid CheckId { get; set; }
    public Guid OrgId { get; set; }
    public Guid DocumentId { get; set; }
    public Guid RunId { get; set; }
    public string CheckKey { get; set; } = string.Empty;
    public string Status { get; set; } = DocumentQualityStatus.NotAssessed;
    public string? Detail { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
