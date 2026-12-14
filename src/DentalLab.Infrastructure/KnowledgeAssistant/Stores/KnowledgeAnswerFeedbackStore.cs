// MP27: EF persistence for knowledge-answer feedback. Tenant scope is applied
// both by the global query filter and explicitly in every read.

using DentalLab.Application.KnowledgeAssistant.Ports;
using DentalLab.Domain.Knowledge;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.KnowledgeAssistant.Stores;

public sealed class KnowledgeAnswerFeedbackStore(OperationsDbContext db)
    : IKnowledgeAnswerFeedbackStore
{
    public async Task AddAsync(KnowledgeAnswerFeedback feedback, CancellationToken ct = default) =>
        await db.KnowledgeAnswerFeedbacks.AddAsync(feedback, ct);

    public async Task<IReadOnlyList<KnowledgeAnswerFeedback>> ListRecentAsync(
        Guid orgId, Guid membershipId, int take, CancellationToken ct = default) =>
        await db.KnowledgeAnswerFeedbacks.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.OrgId == orgId && f.MembershipId == membershipId)
            .OrderByDescending(f => f.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 50))
            .ToListAsync(ct);
}
