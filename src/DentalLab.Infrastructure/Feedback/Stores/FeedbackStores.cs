// G40: feedback store implementation (thin EF wrapper; guards live in FeedbackService).

using DentalLab.Application.Feedback.Ports;
using DentalLab.Domain.Feedback;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Feedback.Stores;

public sealed class CaseFeedbackStore(OperationsDbContext db) : ICaseFeedbackStore
{
    public async Task AddAsync(CaseFeedback feedback, CancellationToken ct = default) =>
        await db.CaseFeedbacks.AddAsync(feedback, ct);

    public async Task<List<CaseFeedback>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        await db.CaseFeedbacks.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.OrgId == orgId && f.CaseId == caseId)
            .OrderByDescending(f => f.CreatedAtUtc).ToListAsync(ct);

    public async Task<List<CaseFeedback>> ListRecentLowAsync(Guid orgId, int maxScore, int cap, CancellationToken ct = default) =>
        await db.CaseFeedbacks.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.OrgId == orgId && f.Score <= maxScore)
            .OrderByDescending(f => f.CreatedAtUtc).Take(cap).ToListAsync(ct);
}
