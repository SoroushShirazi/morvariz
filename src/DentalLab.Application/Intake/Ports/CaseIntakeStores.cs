// MP22: persistence seam for the intake review layer. Implementations must
// filter by OrgId explicitly; the review layer never becomes a second case
// domain.

using DentalLab.Domain.Intake;

namespace DentalLab.Application.Intake.Ports;

public sealed record IntakeSummaryCounts(int Documents, int Candidates, int Conflicts, int OpenClarifications);

public interface ICaseIntakeStore
{
    Task<CaseIntakeReview?> GetReviewAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<IReadOnlyList<CaseIntakeReview>> ListReviewsAsync(
        Guid orgId, IReadOnlyList<Guid> caseIds, CancellationToken ct = default);
    Task<CaseIntakeReview> GetOrCreateReviewAsync(Guid orgId, Guid caseId, DateTimeOffset now, CancellationToken ct = default);
    Task UpdateReviewAsync(CaseIntakeReview review, CancellationToken ct = default);

    Task<IReadOnlyList<CaseIntakeDocument>> ListDocumentsAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<CaseIntakeDocument?> GetDocumentAsync(Guid orgId, Guid documentId, CancellationToken ct = default);
    Task AddDocumentAsync(CaseIntakeDocument document, CancellationToken ct = default);
    Task UpdateDocumentAsync(CaseIntakeDocument document, CancellationToken ct = default);

    Task<IReadOnlyList<CaseIntakeCandidate>> ListCandidatesAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<CaseIntakeCandidate?> GetCandidateAsync(Guid orgId, Guid caseId, Guid candidateId, CancellationToken ct = default);
    Task AddCandidateAsync(CaseIntakeCandidate candidate, CancellationToken ct = default);
    Task UpdateCandidateAsync(CaseIntakeCandidate candidate, CancellationToken ct = default);
    Task RemoveCandidatesAsync(Guid orgId, Guid caseId, IReadOnlyList<Guid> candidateIds, CancellationToken ct = default);

    Task<IReadOnlyList<CaseIntakeClarification>> ListClarificationsAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<CaseIntakeClarification?> GetClarificationAsync(Guid orgId, Guid caseId, Guid clarificationId, CancellationToken ct = default);
    Task AddClarificationAsync(CaseIntakeClarification clarification, CancellationToken ct = default);
    Task UpdateClarificationAsync(CaseIntakeClarification clarification, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, IntakeSummaryCounts>> SummariesAsync(
        Guid orgId, IReadOnlyList<Guid> caseIds, CancellationToken ct = default);
}
