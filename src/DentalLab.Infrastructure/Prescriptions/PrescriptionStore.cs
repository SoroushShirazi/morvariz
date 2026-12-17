// Module 03: EF Core implementation of IPrescriptionStore. Explicit OrgId
// predicates + IgnoreQueryFilters keep tenant scoping strict for both HTTP and
// direct test/service callers.

using DentalLab.Application.Prescriptions.Ports;
using DentalLab.Domain.Prescriptions;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Prescriptions;

public sealed class PrescriptionStore(OperationsDbContext db) : IPrescriptionStore
{
    public Task<PrescriptionTemplate?> GetTemplateAsync(
        Guid orgId, Guid templateId, CancellationToken ct = default) =>
        db.PrescriptionTemplates.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.OrgId == orgId && t.TemplateId == templateId, ct);

    public Task<PrescriptionTemplate?> GetTemplateByCodeAsync(
        Guid orgId, string code, CancellationToken ct = default) =>
        db.PrescriptionTemplates.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.OrgId == orgId && t.Code == code, ct);

    public async Task<PrescriptionPage<PrescriptionTemplate>> ListTemplatesAsync(
        Guid orgId, string? status, string? category, string? search, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.PrescriptionTemplates.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(t => t.Status == status);
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(t => t.ProductCategory == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            q = q.Where(t => t.Name.Contains(term) || t.Code.Contains(term) || t.Description.Contains(term));
        }
        var total = await q.CountAsync(ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var items = await q.OrderByDescending(t => t.UpdatedAtUtc).ThenBy(t => t.Name)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PrescriptionPage<PrescriptionTemplate>(items, total);
    }

    public async Task AddTemplateAsync(PrescriptionTemplate template, CancellationToken ct = default) =>
        await db.PrescriptionTemplates.AddAsync(template, ct);

    public Task UpdateTemplateAsync(PrescriptionTemplate template, CancellationToken ct = default)
    {
        if (db.Entry(template).State == EntityState.Detached) db.PrescriptionTemplates.Update(template);
        return Task.CompletedTask;
    }

    public Task<PrescriptionTemplateVersion?> GetVersionAsync(
        Guid orgId, Guid versionId, CancellationToken ct = default) =>
        db.PrescriptionTemplateVersions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.OrgId == orgId && v.VersionId == versionId, ct);

    public Task<PrescriptionTemplateVersion?> GetDraftVersionAsync(
        Guid orgId, Guid templateId, CancellationToken ct = default) =>
        db.PrescriptionTemplateVersions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.OrgId == orgId && v.TemplateId == templateId
                                      && v.Status == PrescriptionVersionStatuses.Draft, ct);

    public Task<PrescriptionTemplateVersion?> GetPublishedVersionAsync(
        Guid orgId, Guid templateId, CancellationToken ct = default) =>
        db.PrescriptionTemplateVersions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.OrgId == orgId && v.TemplateId == templateId
                                      && v.Status == PrescriptionVersionStatuses.Published, ct);

    public async Task<List<PrescriptionTemplateVersion>> ListVersionsAsync(
        Guid orgId, Guid templateId, CancellationToken ct = default) =>
        await db.PrescriptionTemplateVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.OrgId == orgId && v.TemplateId == templateId)
            .OrderByDescending(v => v.VersionNumber).ToListAsync(ct);

    public async Task<List<PrescriptionTemplateVersion>> ListVersionsByTemplateIdsAsync(
        Guid orgId, IReadOnlyList<Guid> templateIds, CancellationToken ct = default)
    {
        if (templateIds.Count == 0) return [];
        return await db.PrescriptionTemplateVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.OrgId == orgId && templateIds.Contains(v.TemplateId))
            .OrderByDescending(v => v.VersionNumber).ToListAsync(ct);
    }

    public async Task<int> GetMaxVersionNumberAsync(
        Guid orgId, Guid templateId, CancellationToken ct = default) =>
        await db.PrescriptionTemplateVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.OrgId == orgId && v.TemplateId == templateId)
            .MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0;

    public async Task AddVersionAsync(PrescriptionTemplateVersion version, CancellationToken ct = default) =>
        await db.PrescriptionTemplateVersions.AddAsync(version, ct);

    public Task UpdateVersionAsync(PrescriptionTemplateVersion version, CancellationToken ct = default)
    {
        if (db.Entry(version).State == EntityState.Detached) db.PrescriptionTemplateVersions.Update(version);
        return Task.CompletedTask;
    }

    public Task<PrescriptionLookupOption?> GetLookupOptionAsync(
        Guid orgId, Guid optionId, CancellationToken ct = default) =>
        db.PrescriptionLookupOptions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.OrgId == orgId && o.OptionId == optionId, ct);

    public Task<PrescriptionLookupOption?> FindLookupOptionAsync(
        Guid orgId, string kind, string code, CancellationToken ct = default) =>
        db.PrescriptionLookupOptions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.OrgId == orgId && o.Kind == kind && o.Code == code, ct);

    public async Task<List<PrescriptionLookupOption>> ListLookupOptionsAsync(
        Guid orgId, string? kind, bool? activeOnly, CancellationToken ct = default)
    {
        var q = db.PrescriptionLookupOptions.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(kind)) q = q.Where(o => o.Kind == kind);
        if (activeOnly == true) q = q.Where(o => o.IsActive);
        return await q.OrderBy(o => o.Kind).ThenBy(o => o.SortOrder).ThenBy(o => o.Name).ToListAsync(ct);
    }

    public async Task AddLookupOptionAsync(PrescriptionLookupOption option, CancellationToken ct = default) =>
        await db.PrescriptionLookupOptions.AddAsync(option, ct);

    public Task UpdateLookupOptionAsync(PrescriptionLookupOption option, CancellationToken ct = default)
    {
        if (db.Entry(option).State == EntityState.Detached) db.PrescriptionLookupOptions.Update(option);
        return Task.CompletedTask;
    }

    public Task<PrescriptionDraft?> GetDraftAsync(
        Guid orgId, Guid draftId, CancellationToken ct = default) =>
        db.PrescriptionDrafts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.DraftId == draftId, ct);

    public Task<PrescriptionDraft?> FindDraftByIdempotencyKeyAsync(
        Guid orgId, string idempotencyKey, CancellationToken ct = default) =>
        db.PrescriptionDrafts.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.IdempotencyKey == idempotencyKey, ct);

    public async Task<PrescriptionPage<PrescriptionDraft>> ListDraftsAsync(
        Guid orgId, Guid clinicId, Guid createdByMembershipId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.PrescriptionDrafts.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.ClinicId == clinicId
                        && d.CreatedByMembershipId == createdByMembershipId
                        && d.Status == (status ?? PrescriptionDraftStatuses.Draft));
        var total = await q.CountAsync(ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var items = await q.OrderByDescending(d => d.UpdatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PrescriptionPage<PrescriptionDraft>(items, total);
    }

    public async Task AddDraftAsync(PrescriptionDraft draft, CancellationToken ct = default) =>
        await db.PrescriptionDrafts.AddAsync(draft, ct);

    public Task UpdateDraftAsync(PrescriptionDraft draft, CancellationToken ct = default)
    {
        if (db.Entry(draft).State == EntityState.Detached) db.PrescriptionDrafts.Update(draft);
        return Task.CompletedTask;
    }

    public Task<PrescriptionSubmission?> GetSubmissionAsync(
        Guid orgId, Guid submissionId, CancellationToken ct = default) =>
        db.PrescriptionSubmissions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.OrgId == orgId && s.SubmissionId == submissionId, ct);

    public Task<PrescriptionSubmission?> FindSubmissionByIdempotencyKeyAsync(
        Guid orgId, string idempotencyKey, CancellationToken ct = default) =>
        db.PrescriptionSubmissions.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.OrgId == orgId && s.IdempotencyKey == idempotencyKey, ct);

    public async Task<List<PrescriptionSubmission>> ListSubmissionsByCaseAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.PrescriptionSubmissions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.CaseId == caseId)
            .OrderByDescending(s => s.RevisionNumber).ToListAsync(ct);

    public async Task<PrescriptionPage<PrescriptionSubmission>> ListSubmissionsByClinicAsync(
        Guid orgId, Guid clinicId, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.PrescriptionSubmissions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.ClinicId == clinicId);
        var total = await q.CountAsync(ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var items = await q.OrderByDescending(s => s.SubmittedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PrescriptionPage<PrescriptionSubmission>(items, total);
    }

    public async Task<int> GetMaxSubmissionRevisionAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.PrescriptionSubmissions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.CaseId == caseId)
            .MaxAsync(s => (int?)s.RevisionNumber, ct) ?? 0;

    public async Task AddSubmissionAsync(PrescriptionSubmission submission, CancellationToken ct = default) =>
        await db.PrescriptionSubmissions.AddAsync(submission, ct);

    public async Task AddSubmissionValuesAsync(
        IReadOnlyList<PrescriptionSubmissionValue> values, CancellationToken ct = default)
    {
        if (values.Count > 0) await db.PrescriptionSubmissionValues.AddRangeAsync(values, ct);
    }

    public async Task<List<PrescriptionSubmissionValue>> ListSubmissionValuesAsync(
        Guid orgId, IReadOnlyList<Guid> submissionIds, CancellationToken ct = default)
    {
        if (submissionIds.Count == 0) return [];
        return await db.PrescriptionSubmissionValues.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.OrgId == orgId && submissionIds.Contains(v.SubmissionId))
            .ToListAsync(ct);
    }

    public async Task AddSubmissionAttachmentsAsync(
        IReadOnlyList<PrescriptionSubmissionAttachment> attachments, CancellationToken ct = default)
    {
        if (attachments.Count > 0) await db.PrescriptionSubmissionAttachments.AddRangeAsync(attachments, ct);
    }

    public async Task<List<PrescriptionSubmissionAttachment>> ListSubmissionAttachmentsAsync(
        Guid orgId, IReadOnlyList<Guid> submissionIds, CancellationToken ct = default)
    {
        if (submissionIds.Count == 0) return [];
        return await db.PrescriptionSubmissionAttachments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && submissionIds.Contains(a.SubmissionId))
            .ToListAsync(ct);
    }

    public Task<bool> IsAssetInClinicSubmissionAsync(
        Guid orgId, Guid clinicId, Guid assetId, CancellationToken ct = default) =>
        (from a in db.PrescriptionSubmissionAttachments.IgnoreQueryFilters().AsNoTracking()
         join s in db.PrescriptionSubmissions.IgnoreQueryFilters().AsNoTracking()
             on a.SubmissionId equals s.SubmissionId
         where a.OrgId == orgId && a.AssetId == assetId && s.OrgId == orgId && s.ClinicId == clinicId
         select a.SubmissionId).AnyAsync(ct);

    public Task<PrescriptionAmendmentRequest?> GetAmendmentAsync(
        Guid orgId, Guid amendmentId, CancellationToken ct = default) =>
        db.PrescriptionAmendmentRequests.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.AmendmentRequestId == amendmentId, ct);

    public Task<PrescriptionAmendmentRequest?> GetOpenAmendmentForSubmissionAsync(
        Guid orgId, Guid submissionId, CancellationToken ct = default) =>
        db.PrescriptionAmendmentRequests.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.SubmissionId == submissionId
                                      && a.Status == PrescriptionAmendmentStatuses.Open, ct);

    public Task<PrescriptionAmendmentRequest?> FindAmendmentByIdempotencyKeyAsync(
        Guid orgId, string idempotencyKey, CancellationToken ct = default) =>
        db.PrescriptionAmendmentRequests.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.IdempotencyKey == idempotencyKey, ct);

    public async Task<List<PrescriptionAmendmentRequest>> ListAmendmentsByCaseAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.PrescriptionAmendmentRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.CaseId == caseId)
            .OrderByDescending(a => a.RequestedAtUtc).ToListAsync(ct);

    public async Task<List<PrescriptionAmendmentRequest>> ListAmendmentsBySubmissionAsync(
        Guid orgId, Guid submissionId, CancellationToken ct = default) =>
        await db.PrescriptionAmendmentRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.SubmissionId == submissionId)
            .OrderByDescending(a => a.RequestedAtUtc).ToListAsync(ct);

    public async Task AddAmendmentAsync(PrescriptionAmendmentRequest request, CancellationToken ct = default) =>
        await db.PrescriptionAmendmentRequests.AddAsync(request, ct);

    public Task UpdateAmendmentAsync(PrescriptionAmendmentRequest request, CancellationToken ct = default)
    {
        if (db.Entry(request).State == EntityState.Detached) db.PrescriptionAmendmentRequests.Update(request);
        return Task.CompletedTask;
    }
}
