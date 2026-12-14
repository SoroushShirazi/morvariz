// MP23: append-only insight review persistence. Only the latest review per key
// is projected by the service; all historical decisions remain in the table.

using DentalLab.Application.Workflows.Ports;
using DentalLab.Domain.Workflows;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Workflows.Stores;

public sealed class EfWorkflowInsightReviewStore(OperationsDbContext db)
    : IWorkflowInsightReviewStore
{
    public async Task<IReadOnlyList<WorkflowInsightReview>> ListLatestForKeysAsync(
        Guid orgId, IReadOnlyList<string> insightKeys, CancellationToken ct = default)
    {
        if (insightKeys.Count == 0) return [];
        return await db.WorkflowInsightReviews.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && insightKeys.Contains(r.InsightKey))
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public Task AddAsync(WorkflowInsightReview review, CancellationToken ct = default)
    {
        db.WorkflowInsightReviews.Add(review);
        return Task.CompletedTask;
    }
}
