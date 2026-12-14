// Feature 39: EF implementation of the 2D image annotation store.

using DentalLab.Application.Reviews.Ports;
using DentalLab.Domain.Reviews;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Reviews;

public sealed class CollaborationAnnotationStore(OperationsDbContext db) : ICollaborationAnnotationStore
{
    public Task<CollaborationAnnotation?> GetAsync(Guid orgId, Guid annotationId, CancellationToken ct = default) =>
        db.CollaborationAnnotations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.AnnotationId == annotationId, ct);

    public Task<List<CollaborationAnnotation>> ListBySessionAsync(Guid orgId, Guid sessionId, CancellationToken ct = default) =>
        db.CollaborationAnnotations.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.SessionId == sessionId)
            .OrderBy(a => a.CreatedAtUtc)
            .Take(500).ToListAsync(ct);

    public Task AddAsync(CollaborationAnnotation annotation, CancellationToken ct = default)
    {
        db.CollaborationAnnotations.Add(annotation);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CollaborationAnnotation annotation, CancellationToken ct = default)
    {
        if (db.Entry(annotation).State == EntityState.Detached) db.CollaborationAnnotations.Update(annotation);
        return Task.CompletedTask;
    }
}
