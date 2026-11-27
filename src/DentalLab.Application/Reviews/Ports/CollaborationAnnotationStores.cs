// Feature 39: persistence seam for 2D image annotations (session-scoped,
// asset-version-bound). Application owns the seam; Infrastructure implements it.

using DentalLab.Domain.Reviews;

namespace DentalLab.Application.Reviews.Ports;

public interface ICollaborationAnnotationStore
{
    Task<CollaborationAnnotation?> GetAsync(Guid orgId, Guid annotationId, CancellationToken ct = default);
    Task<List<CollaborationAnnotation>> ListBySessionAsync(Guid orgId, Guid sessionId, CancellationToken ct = default);
    Task AddAsync(CollaborationAnnotation annotation, CancellationToken ct = default);
    Task UpdateAsync(CollaborationAnnotation annotation, CancellationToken ct = default);
}
