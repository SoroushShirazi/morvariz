// MP24: persistence seam for document intelligence. Implementations are thin
// EF wrappers; authorization and business rules stay in the application services.

using DentalLab.Domain.Documents;
using DentalLab.Domain.Files;

namespace DentalLab.Application.Documents.Ports;

public interface IDocumentIntelligenceStore
{
    Task<DocumentProfile?> GetProfileAsync(Guid orgId, Guid documentId, CancellationToken ct = default);
    Task<DocumentProfile?> GetProfileByAssetAsync(Guid orgId, Guid assetId, CancellationToken ct = default);
    Task AddProfileAsync(DocumentProfile profile, CancellationToken ct = default);
    Task UpdateProfileAsync(DocumentProfile profile, CancellationToken ct = default);
    Task<DocumentProfilePage> ListProfilesAsync(DocumentQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<DocumentProfile>> ListProfilesByIdsAsync(
        Guid orgId, IReadOnlyList<Guid> documentIds, CancellationToken ct = default);
    Task<DocumentStatsSnapshot> GetStatsAsync(Guid orgId, CancellationToken ct = default);
    Task<IReadOnlyList<DocumentProfile>> ListVerificationQueueAsync(Guid orgId, int take, CancellationToken ct = default);
    Task<IReadOnlyList<DocumentProfile>> ListProcessingQueueAsync(Guid orgId, int take, CancellationToken ct = default);
    Task<IReadOnlyList<DocumentProfile>> ListProfilesWithDocumentNumberAsync(
        Guid orgId, int take, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> ListDuplicateHashDocumentIdsAsync(
        Guid orgId, Guid documentId, string sha256, CancellationToken ct = default);

    Task<DocumentSearchPageResult> SearchAsync(DocumentSearchQuery query, CancellationToken ct = default);

    /// <summary>MP27: bounded tenant-scoped content retrieval for the knowledge
    /// assistant. One term per call; callers merge ranked blocks. Only blocks
    /// belonging to the profile's current successful run are returned.</summary>
    Task<IReadOnlyList<DocumentBlockSearchHitRow>> SearchBlocksAsync(
        DocumentBlockSearchQuery query, CancellationToken ct = default);

    Task<DocumentProcessingRun?> GetRunAsync(Guid orgId, Guid runId, CancellationToken ct = default);
    Task<DocumentProcessingRun?> GetLatestSuccessfulRunAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default);
    Task<IReadOnlyList<DocumentProcessingRun>> ListRunsAsync(
        Guid orgId, Guid documentId, int take, CancellationToken ct = default);
    Task<int> NextAttemptNumberAsync(Guid orgId, Guid documentId, CancellationToken ct = default);
    Task AddRunAsync(DocumentProcessingRun run, CancellationToken ct = default);
    Task UpdateRunAsync(DocumentProcessingRun run, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentTextBlock>> ListBlocksAsync(
        Guid orgId, Guid documentId, Guid? runId, int? pageNumber, int take,
        CancellationToken ct = default);
    Task<DocumentTextBlock?> GetBlockAsync(
        Guid orgId, Guid blockId, CancellationToken ct = default);
    Task AddBlocksAsync(IReadOnlyList<DocumentTextBlock> blocks, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentMetadataCandidate>> ListCandidatesAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default);
    Task AddCandidatesAsync(
        IReadOnlyList<DocumentMetadataCandidate> candidates, CancellationToken ct = default);
    Task<DocumentMetadataCandidate?> GetCandidateAsync(
        Guid orgId, Guid documentId, Guid candidateId, CancellationToken ct = default);
    Task UpdateCandidateAsync(DocumentMetadataCandidate candidate, CancellationToken ct = default);
    Task RemoveOpenCandidatesAsync(
        Guid orgId, Guid documentId, Guid keepRunId, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentRelationship>> ListRelationshipsAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default);
    Task<DocumentRelationship?> GetRelationshipAsync(
        Guid orgId, Guid documentId, Guid relationshipId, CancellationToken ct = default);
    Task AddRelationshipAsync(DocumentRelationship relationship, CancellationToken ct = default);
    Task UpdateRelationshipAsync(DocumentRelationship relationship, CancellationToken ct = default);
    Task RemoveOpenRelationshipsAsync(
        Guid orgId, Guid documentId, Guid keepRunId, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentVerification>> ListVerificationsAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default);
    Task AddVerificationAsync(DocumentVerification verification, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentClassificationReview>> ListClassificationReviewsAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default);
    Task AddClassificationReviewAsync(
        DocumentClassificationReview review, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentQualityCheck>> ListQualityChecksAsync(
        Guid orgId, Guid documentId, Guid? runId, CancellationToken ct = default);
    Task AddQualityChecksAsync(
        IReadOnlyList<DocumentQualityCheck> checks, CancellationToken ct = default);

    Task<DocumentExplicitTargets> ListExplicitTargetsAsync(
        Guid orgId, Guid assetId, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}

public sealed record DocumentSearchPageResult(
    IReadOnlyList<DocumentSearchHitRow> Items, int Total);

public sealed record DocumentProfilePage(
    IReadOnlyList<DocumentProfile> Items, int Total);

public sealed record DocumentBlockSearchQuery(
    Guid OrgId, string Term, Guid? ManufacturerId, Guid? ProductId,
    bool VerifiedOnly, int Take);

public sealed record DocumentBlockSearchHitRow(
    DocumentProfile Profile, DocumentTextBlock Block, bool TitleMatch);
