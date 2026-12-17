// Module 03: explicit API/service contracts. Domain entities never leave the
// application boundary; historical snapshots are exposed via safe DTOs.

using System.Text.Json;
using DentalLab.Domain.Common;
using DentalLab.Domain.Prescriptions;

namespace DentalLab.Application.Prescriptions;

public sealed class PrescriptionTemplateCreateInput
{
    public string Code { get; set; } = string.Empty;
    public PrescriptionTemplateSchema Schema { get; set; } = new();
}

public sealed class PrescriptionTemplateDraftInput
{
    public PrescriptionTemplateSchema Schema { get; set; } = new();
}

public sealed class PrescriptionTemplatePreviewInput
{
    public Dictionary<string, JsonElement>? Values { get; set; }
}

public sealed class PrescriptionTemplatePublishInput
{
    public string? VersionNotes { get; set; }
}

public sealed class PrescriptionTemplateDuplicateInput
{
    public string Code { get; set; } = string.Empty;
    public string? Name { get; set; }
}

public sealed class PrescriptionLookupOptionInput
{
    public string Kind { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ParentCode { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class PrescriptionDraftCreateInput
{
    public Guid TemplateId { get; set; }
    public Dictionary<string, JsonElement>? Values { get; set; }
}

public sealed class PrescriptionDraftUpdateInput
{
    public Dictionary<string, JsonElement>? Values { get; set; }
    public string? ExpectedRowVersion { get; set; }
}

public sealed class PrescriptionAmendmentSubmitInput
{
    public Dictionary<string, JsonElement>? Values { get; set; }
}

public sealed class PrescriptionAmendmentRequestInput
{
    public string Reason { get; set; } = string.Empty;
}

public sealed record PrescriptionTemplateVersionSummary(
    Guid VersionId, int VersionNumber, string Status, string SchemaHash, string? VersionNotes,
    Guid? PublishedByMembershipId, DateTimeOffset? PublishedAtUtc, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, int SectionCount, int FieldCount);

public sealed record PrescriptionTemplateSummary(
    Guid TemplateId, Guid OrgId, string Code, string Name, string Description,
    string ProductCategory, string DefaultLanguage, IReadOnlyList<string> SupportedLanguages,
    string Status, Guid? CurrentPublishedVersionId, int? CurrentPublishedVersionNumber,
    Guid? DraftVersionId, int? DraftVersionNumber, int SectionCount, int FieldCount,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, DateTimeOffset? ArchivedAtUtc);

public sealed record PrescriptionTemplateVersionDetail(
    Guid VersionId, Guid TemplateId, Guid OrgId, string TemplateCode, int VersionNumber,
    string Status, PrescriptionTemplateSchema Schema, string SchemaHash, string? VersionNotes,
    Guid? PublishedByMembershipId, DateTimeOffset? PublishedAtUtc,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record PrescriptionTemplateDetails(
    PrescriptionTemplateSummary Template,
    PrescriptionTemplateVersionDetail? Draft,
    PrescriptionTemplateVersionDetail? Published);

public sealed record PrescriptionTemplateValidateView(
    bool Valid, IReadOnlyList<PrescriptionValidationIssue> Errors,
    IReadOnlyList<PrescriptionValidationIssue> Warnings,
    int SectionCount, int FieldCount, IReadOnlyList<string> Bindings,
    IReadOnlyList<string> MissingPublishBindings);

public sealed record PrescriptionTemplatePreviewView(
    bool Valid, string Source, int VersionNumber,
    IReadOnlyList<PrescriptionValidationIssue> Errors,
    IReadOnlyList<PrescriptionValidationIssue> Warnings,
    Dictionary<string, object?> NormalizedValues,
    Dictionary<string, string> DisplayValues,
    int HiddenFieldCount, string? PatientRef, int CaseLineCount);

public sealed record PrescriptionVersionCompareView(
    int FromVersionNumber, int ToVersionNumber, PrescriptionSchemaDiffResult Diff);

public sealed record PrescriptionLookupOptionView(
    Guid OptionId, string Kind, string Code, string Name, string? ParentCode,
    int SortOrder, bool IsActive);

public sealed record PrescriptionFieldTypeDescriptor(
    string Type, string Category, bool Multiple, bool RequiresOptions,
    IReadOnlyList<string> AllowedBindings);

public sealed record PrescriptionBindingDescriptor(
    string Binding, IReadOnlyList<string> CompatibleTypes, bool RequiredForPublish);

public sealed record PrescriptionLookupCatalog(
    IReadOnlyList<PrescriptionFieldTypeDescriptor> FieldTypes,
    IReadOnlyList<PrescriptionBindingDescriptor> Bindings,
    IReadOnlyList<string> ProductCategories,
    IReadOnlyList<PrescriptionCatalogItemOption> CatalogItems,
    IReadOnlyList<PrescriptionMaterialOption> Materials,
    IReadOnlyList<PrescriptionShadeSystemOption> ShadeSystems,
    IReadOnlyList<PrescriptionShadeOption> ShadeValues,
    IReadOnlyList<PrescriptionToothOption> Teeth,
    IReadOnlyList<PrescriptionLookupOptionView> Options);

public sealed record PortalPrescriptionTemplateSummary(
    Guid TemplateId, string Code, string Name, string Description, string ProductCategory,
    Guid VersionId, int VersionNumber, string DefaultLanguage,
    IReadOnlyList<string> SupportedLanguages, int FieldCount, int SectionCount,
    int RequiredAttachmentFieldCount, DateTimeOffset PublishedAtUtc);

public sealed record PortalPrescriptionTemplateDetails(
    Guid TemplateId, string Code, string Name, string Description, string ProductCategory,
    Guid VersionId, int VersionNumber, string DefaultLanguage,
    IReadOnlyList<string> SupportedLanguages, PrescriptionTemplateSchema Schema,
    PrescriptionLookupCatalog Lookups, DateTimeOffset PublishedAtUtc);

public sealed record PrescriptionUploadView(
    Guid AssetId, string FileName, string ContentType, long SizeBytes, int Version);

public sealed record PrescriptionDraftDetails(
    Guid DraftId, Guid TemplateId, Guid TemplateVersionId, int TemplateVersionNumber,
    string TemplateCode, string TemplateName, string ProductCategory, string Status,
    Dictionary<string, JsonElement> Values, string? PatientRef,
    IReadOnlyList<PrescriptionUploadView> Attachments,
    bool TemplateStale, Guid? CurrentPublishedVersionId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, DateTimeOffset? SubmittedAtUtc,
    Guid? SubmissionId, string RowVersion);

public sealed record PrescriptionDraftSummary(
    Guid DraftId, Guid TemplateId, Guid TemplateVersionId, int TemplateVersionNumber,
    string TemplateCode, string TemplateName, string ProductCategory, string Status,
    string? PatientRef, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record PrescriptionDisplayField(
    string SectionKey, string SectionLabel, string FieldKey, string Label, string Type,
    string DisplayValue, string? ValueJson);

public sealed record PrescriptionAttachmentView(
    Guid AssetId, string FieldKey, string FileName, string ContentType, long SizeBytes, int Version);

public sealed record PrescriptionAmendmentView(
    Guid AmendmentRequestId, Guid SubmissionId, Guid CaseId, Guid TemplateId,
    Guid TemplateVersionId, string Reason, string Status, Guid? RequestedByMembershipId,
    DateTimeOffset RequestedAtUtc, DateTimeOffset? ResolvedAtUtc, Guid? AmendmentSubmissionId);

public sealed record PrescriptionSubmissionDetails(
    Guid SubmissionId, Guid OrgId, Guid ClinicId, Guid CaseId, string? CaseNumber, string? CaseStatus,
    Guid TemplateId, string TemplateCode, string TemplateName, string ProductCategory,
    Guid TemplateVersionId, int TemplateVersionNumber, string TemplateVersionStatus,
    int RevisionNumber, Guid? ParentSubmissionId, bool IsCurrent, string Status,
    string PatientRef, string Priority, DateOnly? DueDate, DateTimeOffset SubmittedAtUtc,
    Guid? SubmittedByMembershipId,
    Dictionary<string, JsonElement> Values, Dictionary<string, string> DisplayValues,
    IReadOnlyList<PrescriptionDisplayField> Fields,
    IReadOnlyList<PrescriptionAttachmentView> Attachments,
    IReadOnlyList<PrescriptionAmendmentView> Amendments,
    PrescriptionAmendmentView? OpenAmendment,
    PrescriptionTemplateSchema Schema,
    IReadOnlyList<string> SupportedLanguages, string DefaultLanguage);

public sealed record PrescriptionSubmissionSummary(
    Guid SubmissionId, Guid CaseId, string? CaseNumber, Guid TemplateId, string TemplateCode,
    string TemplateName, string ProductCategory, int TemplateVersionNumber, int RevisionNumber,
    string Status, string PatientRef, DateTimeOffset SubmittedAtUtc, bool IsCurrent,
    bool HasOpenAmendment);

public sealed record PrescriptionCaseView(
    Guid CaseId, IReadOnlyList<PrescriptionSubmissionDetails> Submissions,
    IReadOnlyList<PrescriptionAmendmentView> Amendments);

public sealed record PortalSubmissionListView(
    IReadOnlyList<PrescriptionSubmissionSummary> Items, int Total, int Page, int PageSize);

public sealed record PrescriptionDraftListView(
    IReadOnlyList<PrescriptionDraftSummary> Items, int Total, int Page, int PageSize);

public sealed record PrescriptionDraftValidationView(
    bool Valid, bool TemplateStale,
    IReadOnlyList<PrescriptionValidationIssue> Errors,
    IReadOnlyList<PrescriptionValidationIssue> Warnings,
    Dictionary<string, string> DisplayValues);

public sealed class PrescriptionOutcome<T>
{
    public T? Value { get; private init; }
    public Error? Error { get; private init; }
    public IReadOnlyList<PrescriptionValidationIssue> ValidationIssues { get; private init; } = [];
    public bool IsSuccess => Error is null && ValidationIssues.Count == 0 && Value is not null;
    public bool IsValidationFailure => ValidationIssues.Count > 0;
    public bool IsFailure => !IsSuccess;

    public static PrescriptionOutcome<T> Ok(T value) => new() { Value = value };
    public static PrescriptionOutcome<T> Fail(Error error) => new() { Error = error };
    public static PrescriptionOutcome<T> Invalid(IReadOnlyList<PrescriptionValidationIssue> issues) =>
        new() { ValidationIssues = issues };
}
