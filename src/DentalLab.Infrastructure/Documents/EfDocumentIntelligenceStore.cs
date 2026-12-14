// MP24: EF implementation of the document-intelligence store. Every query
// pins OrgId explicitly (defense in depth) and the content search is limited
// to the profile's CURRENT run so stale indexes never reappear.

using DentalLab.Application.Documents;
using DentalLab.Application.Documents.Ports;
using DentalLab.Domain.Documents;
using DentalLab.Domain.Files;
using DentalLab.Domain.Knowledge;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Documents;

public sealed class EfDocumentIntelligenceStore(OperationsDbContext db) : IDocumentIntelligenceStore
{
    private const int MaxSearchCandidates = 500;

    public Task<DocumentProfile?> GetProfileAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default) =>
        db.DocumentProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.OrgId == orgId && p.DocumentId == documentId, ct);

    public Task<DocumentProfile?> GetProfileByAssetAsync(
        Guid orgId, Guid assetId, CancellationToken ct = default) =>
        db.DocumentProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.OrgId == orgId && p.AssetId == assetId, ct);

    public Task AddProfileAsync(DocumentProfile profile, CancellationToken ct = default)
    {
        db.DocumentProfiles.Add(profile);
        return Task.CompletedTask;
    }

    public Task UpdateProfileAsync(DocumentProfile profile, CancellationToken ct = default)
    {
        if (db.Entry(profile).State == EntityState.Detached) db.DocumentProfiles.Update(profile);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DocumentProfile>> ListProfilesByIdsAsync(
        Guid orgId, IReadOnlyList<Guid> documentIds, CancellationToken ct = default)
    {
        if (documentIds.Count == 0) return Task.FromResult<IReadOnlyList<DocumentProfile>>([]);
        return QueryProfiles(orgId, null, null, null, null, null, null, null, null, null, null)
            .Where(p => documentIds.Contains(p.DocumentId))
            .ToListAsync(ct)
            .ContinueWith(t => (IReadOnlyList<DocumentProfile>)t.Result, ct);
    }

    public async Task<DocumentProfilePage> ListProfilesAsync(DocumentQuery query, CancellationToken ct = default)
    {
        var q = QueryProfiles(query.OrgId, query.Q, query.Family, query.ProcessingState,
            query.VerificationState, query.SourceType, query.CaseId, query.ManufacturerId,
            query.ProductId, query.ContentType, null, query.FromUtc, query.ToUtc);
        var total = await q.CountAsync(ct);
        q = (query.Sort, query.Desc) switch
        {
            ("title", false) => q.OrderBy(p => p.Title).ThenByDescending(p => p.CreatedAtUtc),
            ("title", true) => q.OrderByDescending(p => p.Title).ThenByDescending(p => p.CreatedAtUtc),
            ("fileName", false) => q.OrderBy(p => p.Title).ThenByDescending(p => p.CreatedAtUtc),
            ("fileName", true) => q.OrderByDescending(p => p.Title).ThenByDescending(p => p.CreatedAtUtc),
            ("processingState", false) => q.OrderBy(p => p.ProcessingState).ThenByDescending(p => p.CreatedAtUtc),
            ("processingState", true) => q.OrderByDescending(p => p.ProcessingState).ThenByDescending(p => p.CreatedAtUtc),
            ("verificationState", false) => q.OrderBy(p => p.VerificationState).ThenByDescending(p => p.CreatedAtUtc),
            ("verificationState", true) => q.OrderByDescending(p => p.VerificationState).ThenByDescending(p => p.CreatedAtUtc),
            (_, false) => q.OrderBy(p => p.CreatedAtUtc),
            _ => q.OrderByDescending(p => p.CreatedAtUtc)
        };
        var items = await q.Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize).ToListAsync(ct);
        return new DocumentProfilePage(items, total);
    }

    private IQueryable<DocumentProfile> QueryProfiles(
        Guid orgId, string? text, string? family, string? processingState,
        string? verificationState, string? sourceType, Guid? caseId,
        Guid? manufacturerId, Guid? productId, string? contentType,
        string? _unused, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null)
    {
        var q = from p in db.DocumentProfiles.IgnoreQueryFilters()
                join a in db.DigitalAssets.IgnoreQueryFilters() on p.AssetId equals a.AssetId
                where p.OrgId == orgId && a.OrgId == orgId && !a.IsDeleted
                select new { p, a };
        if (!string.IsNullOrWhiteSpace(text))
        {
            var needle = StripWildcards(text);
            q = q.Where(x => x.p.Title.Contains(needle)
                || (x.p.DocumentNumber != null && x.p.DocumentNumber.Contains(needle))
                || x.a.FileName.Contains(needle)
                || (x.p.ManufacturerName != null && x.p.ManufacturerName.Contains(needle))
                || (x.p.ProductName != null && x.p.ProductName.Contains(needle)));
        }
        if (!string.IsNullOrWhiteSpace(family) &&
            DocumentVocab.TryFamily(family, out var parsedFamily))
            q = q.Where(x => x.p.Family == parsedFamily);
        if (!string.IsNullOrWhiteSpace(processingState) &&
            Enum.TryParse<DocumentProcessingState>(processingState, true, out var parsedProcessing))
            q = q.Where(x => x.p.ProcessingState == parsedProcessing);
        if (!string.IsNullOrWhiteSpace(verificationState) &&
            Enum.TryParse<DocumentVerificationState>(verificationState, true, out var parsedVerification))
            q = q.Where(x => x.p.VerificationState == parsedVerification);
        if (!string.IsNullOrWhiteSpace(sourceType) &&
            DocumentVocab.TrySource(sourceType, out var parsedSource))
            q = q.Where(x => x.p.SourceType == parsedSource);
        if (caseId.HasValue)
        {
            var assetIds = db.CaseAssetLinks.IgnoreQueryFilters()
                .Where(l => l.OrgId == orgId && l.CaseId == caseId.Value)
                .Select(l => l.AssetId);
            q = q.Where(x => assetIds.Contains(x.p.AssetId));
        }
        if (manufacturerId.HasValue) q = q.Where(x => x.p.ManufacturerId == manufacturerId.Value);
        if (productId.HasValue) q = q.Where(x => x.p.ProductId == productId.Value);
        if (!string.IsNullOrWhiteSpace(contentType))
            q = q.Where(x => x.a.ContentType == contentType);
        if (fromUtc.HasValue) q = q.Where(x => x.p.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) q = q.Where(x => x.p.CreatedAtUtc <= toUtc.Value);
        return q.Select(x => x.p);
    }

    public async Task<DocumentStatsSnapshot> GetStatsAsync(Guid orgId, CancellationToken ct = default)
    {
        var q = db.DocumentProfiles.IgnoreQueryFilters().Where(p => p.OrgId == orgId);
        var total = await q.CountAsync(ct);
        var unclassified = await q.CountAsync(p => p.Family == DocumentFamily.Unclassified, ct);
        var queued = await q.CountAsync(p => p.ProcessingState == DocumentProcessingState.Queued, ct);
        var processing = await q.CountAsync(p => p.ProcessingState == DocumentProcessingState.Processing, ct);
        var partial = await q.CountAsync(p => p.ProcessingState == DocumentProcessingState.Partial, ct);
        var failed = await q.CountAsync(p => p.ProcessingState == DocumentProcessingState.Failed, ct);
        var unsupported = await q.CountAsync(p => p.ProcessingState == DocumentProcessingState.Unsupported, ct);
        var completed = await q.CountAsync(p => p.ProcessingState == DocumentProcessingState.Completed, ct);
        var awaiting = await q.CountAsync(p =>
            (p.VerificationState == DocumentVerificationState.Unverified
                || p.VerificationState == DocumentVerificationState.PendingReview)
            && (p.ProcessingState == DocumentProcessingState.Completed
                || p.ProcessingState == DocumentProcessingState.Partial
                || p.ProcessingState == DocumentProcessingState.Unsupported), ct);
        var verified = await q.CountAsync(p => p.VerificationState == DocumentVerificationState.HumanVerified, ct);
        var indexed = await q.CountAsync(p => p.CurrentRunId != null && p.BlockCount > 0, ct);
        return new DocumentStatsSnapshot(total, unclassified, queued, processing, partial,
            failed, unsupported, completed, awaiting, verified, indexed);
    }

    public async Task<IReadOnlyList<DocumentProfile>> ListVerificationQueueAsync(
        Guid orgId, int take, CancellationToken ct = default) =>
        await db.DocumentProfiles.IgnoreQueryFilters()
            .Where(p => p.OrgId == orgId
                && (p.VerificationState == DocumentVerificationState.Unverified
                    || p.VerificationState == DocumentVerificationState.PendingReview)
                && (p.ProcessingState == DocumentProcessingState.Completed
                    || p.ProcessingState == DocumentProcessingState.Partial
                    || p.ProcessingState == DocumentProcessingState.Unsupported))
            .OrderBy(p => p.ProcessedAtUtc ?? p.CreatedAtUtc)
            .Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<DocumentProfile>> ListProcessingQueueAsync(
        Guid orgId, int take, CancellationToken ct = default) =>
        await db.DocumentProfiles.IgnoreQueryFilters()
            .Where(p => p.OrgId == orgId
                && (p.ProcessingState == DocumentProcessingState.Queued
                    || p.ProcessingState == DocumentProcessingState.Processing
                    || p.ProcessingState == DocumentProcessingState.Partial
                    || p.ProcessingState == DocumentProcessingState.Failed
                    || p.ProcessingState == DocumentProcessingState.Unsupported))
            .OrderByDescending(p => p.UpdatedAtUtc)
            .Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<DocumentProfile>> ListProfilesWithDocumentNumberAsync(
        Guid orgId, int take, CancellationToken ct = default) =>
        await db.DocumentProfiles.IgnoreQueryFilters()
            .Where(p => p.OrgId == orgId && p.DocumentNumber != null && p.DocumentNumber != "")
            .OrderByDescending(p => p.UpdatedAtUtc)
            .Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListDuplicateHashDocumentIdsAsync(
        Guid orgId, Guid documentId, string sha256, CancellationToken ct = default) =>
        await db.DocumentProfiles.IgnoreQueryFilters()
            .Where(p => p.OrgId == orgId && p.DocumentId != documentId && p.ContentHash == sha256)
            .OrderBy(p => p.CreatedAtUtc)
            .Take(10)
            .Select(p => p.DocumentId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<DocumentBlockSearchHitRow>> SearchBlocksAsync(
        DocumentBlockSearchQuery query, CancellationToken ct = default)
    {
        var term = (query.Term ?? string.Empty).Trim();
        if (term.Length < 2) return [];
        var take = Math.Clamp(query.Take, 1, 100);
        var profiles = QueryProfiles(query.OrgId, null, null, null,
            query.VerifiedOnly ? "HumanVerified" : null, null, null,
            query.ManufacturerId, query.ProductId, null, null);
        var rows = await (from p in profiles
                          join b in db.DocumentTextBlocks.IgnoreQueryFilters()
                              on p.DocumentId equals b.DocumentId
                          join a in db.DigitalAssets.IgnoreQueryFilters()
                              on p.AssetId equals a.AssetId
                          where p.OrgId == query.OrgId && b.OrgId == query.OrgId
                              && a.OrgId == query.OrgId && !a.IsDeleted
                              && p.CurrentRunId == b.RunId
                              && (b.Text.Contains(term) || p.Title.Contains(term))
                          orderby b.PageNumber, b.Ordinal
                          select new { p, b,
                              TitleMatch = p.Title.Contains(term) })
            .Take(take).ToListAsync(ct);
        return rows.Select(r => new DocumentBlockSearchHitRow(r.p, r.b, r.TitleMatch)).ToList();
    }

    public async Task<DocumentSearchPageResult> SearchAsync(
        DocumentSearchQuery query, CancellationToken ct = default)
    {
        var needle = StripWildcards(query.Query);
        if (needle.Length == 0) return new DocumentSearchPageResult([], 0);
        var profiles = QueryProfiles(query.OrgId, null, query.Family, query.ProcessingState,
            query.VerificationState, null, query.CaseId, query.ManufacturerId,
            query.ProductId, null, null);
        var joined = from p in profiles
                     join a in db.DigitalAssets.IgnoreQueryFilters() on p.AssetId equals a.AssetId
                     where a.OrgId == query.OrgId && !a.IsDeleted
                     select new { p, a };

        var metadata = await joined
            .Where(x => x.p.Title.Contains(needle)
                || (x.p.DocumentNumber != null && x.p.DocumentNumber.Contains(needle))
                || (x.p.ManufacturerName != null && x.p.ManufacturerName.Contains(needle))
                || (x.p.ProductName != null && x.p.ProductName.Contains(needle))
                || x.a.FileName.Contains(needle))
            .OrderByDescending(x => x.p.UpdatedAtUtc)
            .Take(MaxSearchCandidates)
            .Select(x => new MetadataHit(x.p.DocumentId, x.p.Title, x.p.DocumentNumber,
                x.p.ManufacturerName, x.p.ProductName, x.a.FileName, x.p.UpdatedAtUtc))
            .ToListAsync(ct);

        var hits = new Dictionary<Guid, DocumentSearchHitRow>();
        foreach (var row in metadata)
        {
            var rank = 1;
            var kind = "metadata";
            if (string.Equals(row.DocumentNumber, query.Query, StringComparison.OrdinalIgnoreCase)
                || string.Equals(row.Title, query.Query, StringComparison.OrdinalIgnoreCase))
            {
                rank = 6;
                kind = "exact-identifier";
            }
            else if (row.Title.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                rank = 5;
                kind = "title";
            }
            else if (row.DocumentNumber?.Contains(needle, StringComparison.OrdinalIgnoreCase) == true)
            {
                rank = 4;
                kind = "document-number";
            }
            else if (row.ManufacturerName?.Contains(needle, StringComparison.OrdinalIgnoreCase) == true
                || row.ProductName?.Contains(needle, StringComparison.OrdinalIgnoreCase) == true)
            {
                rank = 3;
                kind = "entity";
            }
            else if (row.FileName.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                rank = 2;
                kind = "file-name";
            }
            hits[row.DocumentId] = new DocumentSearchHitRow(
                row.DocumentId, null, null, null, null, kind, rank);
        }

        if (query.IncludeContent)
        {
            var content = await (from b in db.DocumentTextBlocks.IgnoreQueryFilters()
                                 join p in db.DocumentProfiles.IgnoreQueryFilters() on b.DocumentId equals p.DocumentId
                                 where b.OrgId == query.OrgId && p.OrgId == query.OrgId
                                     && p.CurrentRunId == b.RunId && b.Text.Contains(needle)
                                 orderby b.PageNumber, b.Ordinal
                                 select new { b.DocumentId, b.BlockId, b.PageNumber, b.SectionTitle, b.Text })
                .Take(MaxSearchCandidates).ToListAsync(ct);
            foreach (var block in content)
            {
                if (hits.TryGetValue(block.DocumentId, out var existing) && existing.Rank > 1) continue;
                hits[block.DocumentId] = new DocumentSearchHitRow(
                    block.DocumentId, block.BlockId, block.PageNumber, block.SectionTitle,
                    Snippet(block.Text, needle), "content", 1);
            }
        }

        var ranked = hits.Values
            .OrderByDescending(h => h.Rank)
            .ThenBy(h => h.DocumentId)
            .ToList();
        var total = ranked.Count;
        var items = ranked.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
        return new DocumentSearchPageResult(items, total);
    }

    private sealed record MetadataHit(
        Guid DocumentId, string Title, string? DocumentNumber,
        string? ManufacturerName, string? ProductName, string FileName,
        DateTimeOffset UpdatedAtUtc);

    private static string? Snippet(string text, string needle)
    {
        var index = text.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
        if (index < 0) return text.Length <= 240 ? text : text[..240];
        var start = Math.Max(0, index - 90);
        var length = Math.Min(240, text.Length - start);
        var snippet = text.Substring(start, length).Trim();
        return (start > 0 ? "…" : "") + snippet + (start + length < text.Length ? "…" : "");
    }

    private static string StripWildcards(string value) =>
        new([.. value.Trim().Where(c => c != '%' && c != '_' && c != '[' && c != '^')]);

    public Task<DocumentProcessingRun?> GetRunAsync(
        Guid orgId, Guid runId, CancellationToken ct = default) =>
        db.DocumentProcessingRuns.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.RunId == runId, ct);

    public Task<DocumentProcessingRun?> GetLatestSuccessfulRunAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default) =>
        db.DocumentProcessingRuns.IgnoreQueryFilters()
            .Where(r => r.OrgId == orgId && r.DocumentId == documentId
                && (r.State == DocumentRunState.Completed || r.State == DocumentRunState.Partial))
            .OrderByDescending(r => r.AttemptNumber)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<DocumentProcessingRun>> ListRunsAsync(
        Guid orgId, Guid documentId, int take, CancellationToken ct = default) =>
        await db.DocumentProcessingRuns.IgnoreQueryFilters()
            .Where(r => r.OrgId == orgId && r.DocumentId == documentId)
            .OrderByDescending(r => r.AttemptNumber)
            .Take(take).ToListAsync(ct);

    public async Task<int> NextAttemptNumberAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default)
    {
        var max = await db.DocumentProcessingRuns.IgnoreQueryFilters()
            .Where(r => r.OrgId == orgId && r.DocumentId == documentId)
            .MaxAsync(r => (int?)r.AttemptNumber, ct);
        return (max ?? 0) + 1;
    }

    public Task AddRunAsync(DocumentProcessingRun run, CancellationToken ct = default)
    {
        db.DocumentProcessingRuns.Add(run);
        return Task.CompletedTask;
    }

    public Task UpdateRunAsync(DocumentProcessingRun run, CancellationToken ct = default)
    {
        if (db.Entry(run).State == EntityState.Detached) db.DocumentProcessingRuns.Update(run);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<DocumentTextBlock>> ListBlocksAsync(
        Guid orgId, Guid documentId, Guid? runId, int? pageNumber, int take,
        CancellationToken ct = default)
    {
        var q = db.DocumentTextBlocks.IgnoreQueryFilters()
            .Where(b => b.OrgId == orgId && b.DocumentId == documentId);
        if (runId.HasValue) q = q.Where(b => b.RunId == runId.Value);
        if (pageNumber.HasValue) q = q.Where(b => b.PageNumber == pageNumber.Value);
        return await q.OrderBy(b => b.PageNumber).ThenBy(b => b.Ordinal)
            .Take(take).AsNoTracking().ToListAsync(ct);
    }

    public async Task<DocumentTextBlock?> GetBlockAsync(
        Guid orgId, Guid blockId, CancellationToken ct = default) =>
        await db.DocumentTextBlocks.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(b => b.OrgId == orgId && b.BlockId == blockId, ct);

    public async Task AddBlocksAsync(
        IReadOnlyList<DocumentTextBlock> blocks, CancellationToken ct = default)
    {
        if (blocks.Count > 0) await db.DocumentTextBlocks.AddRangeAsync(blocks, ct);
    }

    public async Task<IReadOnlyList<DocumentMetadataCandidate>> ListCandidatesAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default) =>
        await db.DocumentMetadataCandidates.IgnoreQueryFilters()
            .Where(c => c.OrgId == orgId && c.DocumentId == documentId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .AsNoTracking().ToListAsync(ct);

    public async Task AddCandidatesAsync(
        IReadOnlyList<DocumentMetadataCandidate> candidates, CancellationToken ct = default)
    {
        if (candidates.Count > 0) await db.DocumentMetadataCandidates.AddRangeAsync(candidates, ct);
    }

    public Task<DocumentMetadataCandidate?> GetCandidateAsync(
        Guid orgId, Guid documentId, Guid candidateId, CancellationToken ct = default) =>
        db.DocumentMetadataCandidates.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.OrgId == orgId && c.DocumentId == documentId
                && c.CandidateId == candidateId, ct);

    public Task UpdateCandidateAsync(
        DocumentMetadataCandidate candidate, CancellationToken ct = default)
    {
        if (db.Entry(candidate).State == EntityState.Detached)
            db.DocumentMetadataCandidates.Update(candidate);
        return Task.CompletedTask;
    }

    public Task RemoveOpenCandidatesAsync(
        Guid orgId, Guid documentId, Guid keepRunId, CancellationToken ct = default) =>
        db.DocumentMetadataCandidates.IgnoreQueryFilters()
            .Where(c => c.OrgId == orgId && c.DocumentId == documentId
                && c.Status == DocumentCandidateStatus.Proposed && c.RunId != keepRunId)
            .ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<DocumentRelationship>> ListRelationshipsAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default) =>
        await db.DocumentRelationships.IgnoreQueryFilters()
            .Where(r => r.OrgId == orgId && r.DocumentId == documentId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .AsNoTracking().ToListAsync(ct);

    public Task<DocumentRelationship?> GetRelationshipAsync(
        Guid orgId, Guid documentId, Guid relationshipId, CancellationToken ct = default) =>
        db.DocumentRelationships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.DocumentId == documentId
                && r.RelationshipId == relationshipId, ct);

    public Task AddRelationshipAsync(DocumentRelationship relationship, CancellationToken ct = default)
    {
        db.DocumentRelationships.Add(relationship);
        return Task.CompletedTask;
    }

    public Task UpdateRelationshipAsync(
        DocumentRelationship relationship, CancellationToken ct = default)
    {
        if (db.Entry(relationship).State == EntityState.Detached)
            db.DocumentRelationships.Update(relationship);
        return Task.CompletedTask;
    }

    public Task RemoveOpenRelationshipsAsync(
        Guid orgId, Guid documentId, Guid keepRunId, CancellationToken ct = default) =>
        db.DocumentRelationships.IgnoreQueryFilters()
            .Where(r => r.OrgId == orgId && r.DocumentId == documentId
                && r.Status == DocumentRelationshipStatus.Proposed
                && (r.CreatedByRunId == null || r.CreatedByRunId != keepRunId))
            .ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<DocumentVerification>> ListVerificationsAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default) =>
        await db.DocumentVerifications.IgnoreQueryFilters()
            .Where(v => v.OrgId == orgId && v.DocumentId == documentId)
            .OrderByDescending(v => v.CreatedAtUtc)
            .AsNoTracking().ToListAsync(ct);

    public Task AddVerificationAsync(DocumentVerification verification, CancellationToken ct = default)
    {
        db.DocumentVerifications.Add(verification);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<DocumentClassificationReview>> ListClassificationReviewsAsync(
        Guid orgId, Guid documentId, CancellationToken ct = default) =>
        await db.DocumentClassificationReviews.IgnoreQueryFilters()
            .Where(r => r.OrgId == orgId && r.DocumentId == documentId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .AsNoTracking().ToListAsync(ct);

    public Task AddClassificationReviewAsync(
        DocumentClassificationReview review, CancellationToken ct = default)
    {
        db.DocumentClassificationReviews.Add(review);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<DocumentQualityCheck>> ListQualityChecksAsync(
        Guid orgId, Guid documentId, Guid? runId, CancellationToken ct = default)
    {
        var q = db.DocumentQualityChecks.IgnoreQueryFilters()
            .Where(q => q.OrgId == orgId && q.DocumentId == documentId);
        if (runId.HasValue) q = q.Where(q => q.RunId == runId.Value);
        return await q.OrderBy(q => q.CheckKey).AsNoTracking().ToListAsync(ct);
    }

    public async Task AddQualityChecksAsync(
        IReadOnlyList<DocumentQualityCheck> checks, CancellationToken ct = default)
    {
        if (checks.Count > 0) await db.DocumentQualityChecks.AddRangeAsync(checks, ct);
    }

    public async Task<DocumentExplicitTargets> ListExplicitTargetsAsync(
        Guid orgId, Guid assetId, CancellationToken ct = default)
    {
        var caseIds = await db.CaseAssetLinks.IgnoreQueryFilters()
            .Where(l => l.OrgId == orgId && l.AssetId == assetId)
            .Select(l => l.CaseId).Distinct().ToListAsync(ct);
        var knowledgeDocId = await db.TechDocRevisions.IgnoreQueryFilters()
            .Where(r => r.OrgId == orgId && r.AssetId == assetId)
            .Select(r => (Guid?)r.DocId).FirstOrDefaultAsync(ct);
        var targetRows = knowledgeDocId is null
            ? new List<TechDocLink>()
            : await db.TechDocLinks.IgnoreQueryFilters()
                .Where(l => l.OrgId == orgId && l.DocId == knowledgeDocId.Value)
                .ToListAsync(ct);
        var labels = new Dictionary<(string Kind, Guid Id), string>();
        foreach (var row in targetRows)
        {
            var kind = row.TargetKind.ToString();
            var label = kind switch
            {
                nameof(DocTargetKind.InventoryItem) =>
                    await db.InventoryItems.IgnoreQueryFilters()
                        .Where(i => i.OrgId == orgId && i.ItemId == row.TargetId)
                        .Select(i => i.Sku + " · " + i.Name).FirstOrDefaultAsync(ct),
                nameof(DocTargetKind.Equipment) =>
                    await db.Equipment.IgnoreQueryFilters()
                        .Where(e => e.OrgId == orgId && e.EquipmentId == row.TargetId)
                        .Select(e => e.Name + " · " + e.Serial).FirstOrDefaultAsync(ct),
                nameof(DocTargetKind.CatalogItem) =>
                    await db.CatalogItems.IgnoreQueryFilters()
                        .Where(c => c.OrgId == orgId && c.ItemId == row.TargetId)
                        .Select(c => c.Code + " · " + c.Name).FirstOrDefaultAsync(ct),
                nameof(DocTargetKind.ProcedureDoc) =>
                    await db.TechDocuments.IgnoreQueryFilters()
                        .Where(d => d.OrgId == orgId && d.DocId == row.TargetId)
                        .Select(d => d.Title).FirstOrDefaultAsync(ct),
                _ => null
            };
            labels[(kind, row.TargetId)] = label ?? kind;
        }
        var links = targetRows.Select(r =>
            (r.TargetKind.ToString(), r.TargetId,
                labels.GetValueOrDefault((r.TargetKind.ToString(), r.TargetId), r.TargetKind.ToString())))
            .ToList();
        return new DocumentExplicitTargets(caseIds, knowledgeDocId, links);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
