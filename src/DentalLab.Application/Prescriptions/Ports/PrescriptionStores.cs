// Module 03: persistence port for Smart Prescription Builder. Implementations
// in Infrastructure; every query is OrgId-scoped.

using DentalLab.Domain.Prescriptions;

namespace DentalLab.Application.Prescriptions.Ports;

public sealed record PrescriptionPage<T>(IReadOnlyList<T> Items, int Total);

public interface IPrescriptionStore
{
    Task<PrescriptionTemplate?> GetTemplateAsync(Guid orgId, Guid templateId, CancellationToken ct = default);
    Task<PrescriptionTemplate?> GetTemplateByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task<PrescriptionPage<PrescriptionTemplate>> ListTemplatesAsync(
        Guid orgId, string? status, string? category, string? search, int page, int pageSize,
        CancellationToken ct = default);
    Task AddTemplateAsync(PrescriptionTemplate template, CancellationToken ct = default);
    Task UpdateTemplateAsync(PrescriptionTemplate template, CancellationToken ct = default);

    Task<PrescriptionTemplateVersion?> GetVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    Task<PrescriptionTemplateVersion?> GetDraftVersionAsync(Guid orgId, Guid templateId, CancellationToken ct = default);
    Task<PrescriptionTemplateVersion?> GetPublishedVersionAsync(Guid orgId, Guid templateId, CancellationToken ct = default);
    Task<List<PrescriptionTemplateVersion>> ListVersionsAsync(
        Guid orgId, Guid templateId, CancellationToken ct = default);
    Task<List<PrescriptionTemplateVersion>> ListVersionsByTemplateIdsAsync(
        Guid orgId, IReadOnlyList<Guid> templateIds, CancellationToken ct = default);
    Task<int> GetMaxVersionNumberAsync(Guid orgId, Guid templateId, CancellationToken ct = default);
    Task AddVersionAsync(PrescriptionTemplateVersion version, CancellationToken ct = default);
    Task UpdateVersionAsync(PrescriptionTemplateVersion version, CancellationToken ct = default);

    Task<PrescriptionLookupOption?> GetLookupOptionAsync(Guid orgId, Guid optionId, CancellationToken ct = default);
    Task<PrescriptionLookupOption?> FindLookupOptionAsync(
        Guid orgId, string kind, string code, CancellationToken ct = default);
    Task<List<PrescriptionLookupOption>> ListLookupOptionsAsync(
        Guid orgId, string? kind, bool? activeOnly, CancellationToken ct = default);
    Task AddLookupOptionAsync(PrescriptionLookupOption option, CancellationToken ct = default);
    Task UpdateLookupOptionAsync(PrescriptionLookupOption option, CancellationToken ct = default);

    Task<PrescriptionDraft?> GetDraftAsync(Guid orgId, Guid draftId, CancellationToken ct = default);
    Task<PrescriptionDraft?> FindDraftByIdempotencyKeyAsync(
        Guid orgId, string idempotencyKey, CancellationToken ct = default);
    Task<PrescriptionPage<PrescriptionDraft>> ListDraftsAsync(
        Guid orgId, Guid clinicId, Guid createdByMembershipId, string? status, int page, int pageSize,
        CancellationToken ct = default);
    Task AddDraftAsync(PrescriptionDraft draft, CancellationToken ct = default);
    Task UpdateDraftAsync(PrescriptionDraft draft, CancellationToken ct = default);

    Task<PrescriptionSubmission?> GetSubmissionAsync(Guid orgId, Guid submissionId, CancellationToken ct = default);
    Task<PrescriptionSubmission?> FindSubmissionByIdempotencyKeyAsync(
        Guid orgId, string idempotencyKey, CancellationToken ct = default);
    Task<List<PrescriptionSubmission>> ListSubmissionsByCaseAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<PrescriptionPage<PrescriptionSubmission>> ListSubmissionsByClinicAsync(
        Guid orgId, Guid clinicId, int page, int pageSize, CancellationToken ct = default);
    Task<int> GetMaxSubmissionRevisionAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddSubmissionAsync(PrescriptionSubmission submission, CancellationToken ct = default);
    Task AddSubmissionValuesAsync(
        IReadOnlyList<PrescriptionSubmissionValue> values, CancellationToken ct = default);
    Task<List<PrescriptionSubmissionValue>> ListSubmissionValuesAsync(
        Guid orgId, IReadOnlyList<Guid> submissionIds, CancellationToken ct = default);
    Task AddSubmissionAttachmentsAsync(
        IReadOnlyList<PrescriptionSubmissionAttachment> attachments, CancellationToken ct = default);
    Task<List<PrescriptionSubmissionAttachment>> ListSubmissionAttachmentsAsync(
        Guid orgId, IReadOnlyList<Guid> submissionIds, CancellationToken ct = default);
    Task<bool> IsAssetInClinicSubmissionAsync(
        Guid orgId, Guid clinicId, Guid assetId, CancellationToken ct = default);

    Task<PrescriptionAmendmentRequest?> GetAmendmentAsync(
        Guid orgId, Guid amendmentId, CancellationToken ct = default);
    Task<PrescriptionAmendmentRequest?> GetOpenAmendmentForSubmissionAsync(
        Guid orgId, Guid submissionId, CancellationToken ct = default);
    Task<PrescriptionAmendmentRequest?> FindAmendmentByIdempotencyKeyAsync(
        Guid orgId, string idempotencyKey, CancellationToken ct = default);
    Task<List<PrescriptionAmendmentRequest>> ListAmendmentsByCaseAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<PrescriptionAmendmentRequest>> ListAmendmentsBySubmissionAsync(
        Guid orgId, Guid submissionId, CancellationToken ct = default);
    Task AddAmendmentAsync(PrescriptionAmendmentRequest request, CancellationToken ct = default);
    Task UpdateAmendmentAsync(PrescriptionAmendmentRequest request, CancellationToken ct = default);
}
