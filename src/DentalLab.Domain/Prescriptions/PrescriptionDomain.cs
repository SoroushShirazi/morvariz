// Module 03: Smart Prescription Builder domain.
// Separates reusable configurable templates (immutable published versions)
// from clinic drafts/submissions and preserves every submitted snapshot.
// Tenant == OrgId; cross-domain references are Guid ids validated by services
// (ADR-0008 no cross-schema FKs). No arbitrary code or expressions are stored:
// template schemas are declarative JSON interpreted by the safe validator.

namespace DentalLab.Domain.Prescriptions;

public static class PrescriptionTemplateStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Archived = "Archived";
    public static readonly string[] All = [Draft, Published, Archived];
    public static bool IsKnown(string? value) => value is Draft or Published or Archived;
}

public static class PrescriptionVersionStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Archived = "Archived";
    public static readonly string[] All = [Draft, Published, Archived];
}

public static class PrescriptionDraftStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Discarded = "Discarded";
}

public static class PrescriptionAmendmentStatuses
{
    public const string Open = "Open";
    public const string Submitted = "Submitted";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Open, Submitted, Cancelled];
}

public static class PrescriptionLookupKinds
{
    public const string ShadeSystem = "ShadeSystem";
    public const string ShadeValue = "ShadeValue";
    public static readonly string[] All = [ShadeSystem, ShadeValue];
}

public static class PrescriptionLimits
{
    public const int MaxSections = 40;
    public const int MaxFieldsPerTemplate = 160;
    public const int MaxFieldsPerSection = 60;
    public const int MaxOptionsPerField = 100;
    public const int MaxRules = 40;
    public const int MaxConditionDepth = 5;
    public const int MaxConditionNodes = 120;
    public const int MaxSchemaBytes = 256 * 1024;
    public const int MaxValuesBytes = 256 * 1024;
    public const int MaxAttachmentsPerSubmission = 20;
    public const int MaxAttachmentBytes = 200 * 1024 * 1024;
    public const int MaxTitle = 120;
    public const int MaxDescription = 2000;
    public const int MaxLabel = 160;
    public const int MaxHelp = 500;
    public const int MaxStaticText = 4000;
    public const int MaxKeyLength = 64;
    public const int SupportedLanguagesCount = 5;
    public static readonly string[] Languages = ["fa", "en", "ar", "de", "ru"];
}

public sealed class PrescriptionTemplate
{
    public Guid TemplateId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ProductCategory { get; set; } = "General";
    public string DefaultLanguage { get; set; } = "fa";
    public string SupportedLanguagesCsv { get; set; } = "fa,en,ar,de,ru";
    public string Status { get; set; } = PrescriptionTemplateStatuses.Draft;
    public Guid? CurrentPublishedVersionId { get; set; }
    public Guid? DraftVersionId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? ArchivedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PrescriptionTemplateVersion
{
    public Guid VersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid TemplateId { get; set; }
    public int VersionNumber { get; set; }
    public string Status { get; set; } = PrescriptionVersionStatuses.Draft;
    /// <summary>Declarative schema JSON (validated before publication).</summary>
    public string SchemaJson { get; set; } = "{}";
    public string SchemaHash { get; set; } = string.Empty;
    public string? VersionNotes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public Guid? PublishedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Org-scoped configurable lookup option (currently shade systems and
/// shade values; materials/catalog/teeth come from existing authoritative stores).</summary>
public sealed class PrescriptionLookupOption
{
    public Guid OptionId { get; set; }
    public Guid OrgId { get; set; }
    public string Kind { get; set; } = PrescriptionLookupKinds.ShadeSystem;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>For ShadeValue: owning shade system code.</summary>
    public string? ParentCode { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PrescriptionDraft
{
    public Guid DraftId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public Guid TemplateId { get; set; }
    public Guid TemplateVersionId { get; set; }
    public int TemplateVersionNumber { get; set; }
    public string Status { get; set; } = PrescriptionDraftStatuses.Draft;
    public string? PatientRef { get; set; }
    public string ValuesJson { get; set; } = "{}";
    public string? IdempotencyKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? SubmissionId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PrescriptionSubmission
{
    public Guid SubmissionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public Guid CaseId { get; set; }
    public Guid TemplateId { get; set; }
    public Guid TemplateVersionId { get; set; }
    public int TemplateVersionNumber { get; set; }
    /// <summary>1 = initial submission; 2+ = amendments.</summary>
    public int RevisionNumber { get; set; } = 1;
    public Guid? ParentSubmissionId { get; set; }
    public string? RevisionReason { get; set; }
    public Guid? AmendmentRequestId { get; set; }
    public string Status { get; set; } = "Submitted";
    public string PatientRef { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public DateOnly? DueDate { get; set; }
    public string ValuesJson { get; set; } = "{}";
    public string DisplayValuesJson { get; set; } = "{}";
    public string SchemaSnapshotJson { get; set; } = "{}";
    public string ValidationSnapshotJson { get; set; } = "{}";
    public string ValuesHash { get; set; } = string.Empty;
    public string? IdempotencyKey { get; set; }
    public Guid SubmittedByMembershipId { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PrescriptionSubmissionValue
{
    public Guid SubmissionId { get; set; }
    public string FieldKey { get; set; } = string.Empty;
    public Guid OrgId { get; set; }
    public string SectionKey { get; set; } = string.Empty;
    public string FieldType { get; set; } = string.Empty;
    public string ValueJson { get; set; } = "null";
    public string? DisplayText { get; set; }
}

public sealed class PrescriptionSubmissionAttachment
{
    public Guid SubmissionId { get; set; }
    public Guid AssetId { get; set; }
    public Guid OrgId { get; set; }
    public string FieldKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public int AssetVersion { get; set; } = 1;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class PrescriptionAmendmentRequest
{
    public Guid AmendmentRequestId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public Guid CaseId { get; set; }
    public Guid SubmissionId { get; set; }
    public Guid TemplateId { get; set; }
    public Guid TemplateVersionId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = PrescriptionAmendmentStatuses.Open;
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public Guid? ResolvedByMembershipId { get; set; }
    public Guid? AmendmentSubmissionId { get; set; }
    public string? IdempotencyKey { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
