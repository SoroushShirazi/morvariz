using DentalLab.Application.Intake.Ports;
using DentalLab.Domain.Intake;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Intake.Stores;

public sealed class EfCaseIntakeStore(OperationsDbContext db) : ICaseIntakeStore
{
    public Task<CaseIntakeReview?> GetReviewAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseIntakeReviews.AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.CaseId == caseId, ct);

    public async Task<IReadOnlyList<CaseIntakeReview>> ListReviewsAsync(
        Guid orgId, IReadOnlyList<Guid> caseIds, CancellationToken ct = default)
    {
        if (caseIds.Count == 0) return [];
        return await db.CaseIntakeReviews.AsNoTracking()
            .Where(r => r.OrgId == orgId && caseIds.Contains(r.CaseId))
            .ToListAsync(ct);
    }

    public async Task<CaseIntakeReview> GetOrCreateReviewAsync(
        Guid orgId, Guid caseId, DateTimeOffset now, CancellationToken ct = default)
    {
        var existing = await db.CaseIntakeReviews
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.CaseId == caseId, ct);
        if (existing is not null) return existing;
        var created = new CaseIntakeReview
        {
            CaseId = caseId,
            OrgId = orgId,
            Status = IntakeReviewStatuses.New,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        db.CaseIntakeReviews.Add(created);
        return created;
    }

    public Task UpdateReviewAsync(CaseIntakeReview review, CancellationToken ct = default)
    {
        if (db.Entry(review).State != EntityState.Added) db.CaseIntakeReviews.Update(review);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<CaseIntakeDocument>> ListDocumentsAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.CaseIntakeDocuments
            .Where(d => d.OrgId == orgId && d.CaseId == caseId)
            .OrderBy(d => d.CreatedAtUtc)
            .ToListAsync(ct);

    public Task<CaseIntakeDocument?> GetDocumentAsync(Guid orgId, Guid documentId, CancellationToken ct = default) =>
        db.CaseIntakeDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.DocumentId == documentId, ct);

    public Task AddDocumentAsync(CaseIntakeDocument document, CancellationToken ct = default)
    {
        db.CaseIntakeDocuments.Add(document);
        return Task.CompletedTask;
    }

    public Task UpdateDocumentAsync(CaseIntakeDocument document, CancellationToken ct = default)
    {
        if (db.Entry(document).State != EntityState.Added) db.CaseIntakeDocuments.Update(document);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<CaseIntakeCandidate>> ListCandidatesAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.CaseIntakeCandidates
            .Where(c => c.OrgId == orgId && c.CaseId == caseId)
            .OrderBy(c => c.CreatedAtUtc)
            .ToListAsync(ct);

    public Task<CaseIntakeCandidate?> GetCandidateAsync(
        Guid orgId, Guid caseId, Guid candidateId, CancellationToken ct = default) =>
        db.CaseIntakeCandidates
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.CaseId == caseId && c.CandidateId == candidateId, ct);

    public Task AddCandidateAsync(CaseIntakeCandidate candidate, CancellationToken ct = default)
    {
        db.CaseIntakeCandidates.Add(candidate);
        return Task.CompletedTask;
    }

    public Task UpdateCandidateAsync(CaseIntakeCandidate candidate, CancellationToken ct = default)
    {
        if (db.Entry(candidate).State != EntityState.Added) db.CaseIntakeCandidates.Update(candidate);
        return Task.CompletedTask;
    }

    public async Task RemoveCandidatesAsync(
        Guid orgId, Guid caseId, IReadOnlyList<Guid> candidateIds, CancellationToken ct = default)
    {
        if (candidateIds.Count == 0) return;
        var rows = await db.CaseIntakeCandidates
            .Where(c => c.OrgId == orgId && c.CaseId == caseId && candidateIds.Contains(c.CandidateId))
            .ToListAsync(ct);
        db.CaseIntakeCandidates.RemoveRange(rows);
    }

    public async Task<IReadOnlyList<CaseIntakeClarification>> ListClarificationsAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.CaseIntakeClarifications
            .Where(c => c.OrgId == orgId && c.CaseId == caseId)
            .OrderByDescending(c => c.AskedAtUtc)
            .ToListAsync(ct);

    public Task<CaseIntakeClarification?> GetClarificationAsync(
        Guid orgId, Guid caseId, Guid clarificationId, CancellationToken ct = default) =>
        db.CaseIntakeClarifications
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.CaseId == caseId
                && c.ClarificationId == clarificationId, ct);

    public Task AddClarificationAsync(CaseIntakeClarification clarification, CancellationToken ct = default)
    {
        db.CaseIntakeClarifications.Add(clarification);
        return Task.CompletedTask;
    }

    public Task UpdateClarificationAsync(CaseIntakeClarification clarification, CancellationToken ct = default)
    {
        if (db.Entry(clarification).State != EntityState.Added)
            db.CaseIntakeClarifications.Update(clarification);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyDictionary<Guid, IntakeSummaryCounts>> SummariesAsync(
        Guid orgId, IReadOnlyList<Guid> caseIds, CancellationToken ct = default)
    {
        if (caseIds.Count == 0) return new Dictionary<Guid, IntakeSummaryCounts>();
        var docs = await db.CaseIntakeDocuments.AsNoTracking()
            .Where(d => d.OrgId == orgId && caseIds.Contains(d.CaseId))
            .GroupBy(d => d.CaseId)
            .Select(g => new { CaseId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var candidates = await db.CaseIntakeCandidates.AsNoTracking()
            .Where(c => c.OrgId == orgId && caseIds.Contains(c.CaseId))
            .GroupBy(c => c.CaseId)
            .Select(g => new
            {
                CaseId = g.Key,
                Count = g.Count(),
                Conflicts = g.Count(c => c.Status == IntakeCandidateStatuses.Conflict),
            })
            .ToListAsync(ct);
        var clarifications = await db.CaseIntakeClarifications.AsNoTracking()
            .Where(c => c.OrgId == orgId && caseIds.Contains(c.CaseId)
                && (c.Status == IntakeClarificationStatuses.Open
                    || c.Status == IntakeClarificationStatuses.Answered))
            .GroupBy(c => c.CaseId)
            .Select(g => new { CaseId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var docMap = docs.ToDictionary(x => x.CaseId, x => x.Count);
        var candMap = candidates.ToDictionary(x => x.CaseId, x => x.Count);
        var conflictMap = candidates.ToDictionary(x => x.CaseId, x => x.Conflicts);
        var clarMap = clarifications.ToDictionary(x => x.CaseId, x => x.Count);
        return caseIds.Distinct().ToDictionary(
            id => id,
            id => new IntakeSummaryCounts(
                docMap.GetValueOrDefault(id),
                candMap.GetValueOrDefault(id),
                conflictMap.GetValueOrDefault(id),
                clarMap.GetValueOrDefault(id)));
    }
}
