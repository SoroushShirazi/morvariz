// MP24: Document Intelligence application service. It composes the existing
// asset, case-link, knowledge and job infrastructure; it never stores bytes,
// never invents relationships and never turns a suggestion into a fact.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Documents.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Application.Queue;
using DentalLab.Domain.Common;
using DentalLab.Domain.Documents;
using DentalLab.Domain.Files;
using DentalLab.Domain.Knowledge;
using DentalLab.Domain.Organization;
using System.Text.Json;

namespace DentalLab.Application.Documents;

public sealed class DocumentIntelligenceService(
    IDocumentIntelligenceStore store,
    IAssetStore assets,
    ICaseAssetLinkStore links,
    DigitalAssetService assetService,
    ICaseStore cases,
    IOrganizationStore orgs,
    IManufacturerStore manufacturers,
    IKnowledgeProductStore products,
    ITechDocStore techDocs,
    IInventoryItemStore inventory,
    IEquipmentStore equipment,
    ICatalogStore catalog,
    IJobQueue jobs,
    IAuditWriter audit,
    IClock clock)
{
    private const string JobType = "document.process";
    private const int MaxPageSize = 100;
    private const int MaxTextBlocks = 2_000;
    private const int MaxSearchPageSize = 50;

    // ---------- ingestion ----------

    public async Task<Result<DocumentUploadResult>> UploadAsync(
        MembershipContext ctx, string fileName, string contentType, long declaredSize,
        Stream content, Guid? caseId, string? family, string? subtype,
        Guid? supersedesAssetId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.upload"))
            return Result<DocumentUploadResult>.Fail(Errors.Forbidden());
        if (family is not null && !DocumentVocab.TryFamily(family, out _))
            return Result<DocumentUploadResult>.Fail(Errors.Validation("Unknown document family."));
        if (subtype is not null && !DocumentVocab.TrySubtype(subtype, out _))
            return Result<DocumentUploadResult>.Fail(Errors.Validation("Unknown document subtype."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DocumentUploadResult>.Fail(writable.Error!);

        var uploaded = await assetService.UploadAsync(
            ctx, fileName, contentType, declaredSize, content, caseId, ct, supersedesAssetId);
        if (uploaded.IsFailure) return Result<DocumentUploadResult>.Fail(uploaded.Error!);

        var profile = await EnsureProfileAsync(ctx, uploaded.Value.AssetId, ct);
        if (profile.IsFailure) return Result<DocumentUploadResult>.Fail(profile.Error!);
        if (family is not null || subtype is not null)
        {
            var applied = await ApplyUserClassificationAsync(
                ctx, profile.Value, family, subtype, "Selected during upload.",
                DocumentClassificationSource.UserSelected, ct);
            if (applied.IsFailure) return Result<DocumentUploadResult>.Fail(applied.Error!);
        }

        var queued = await EnqueueAsync(ctx, profile.Value, ct);
        if (queued.IsFailure) return Result<DocumentUploadResult>.Fail(queued.Error!);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "document.uploaded", "document", profile.Value.DocumentId.ToString(), "success",
            detail: $"{uploaded.Value.FileName};queued=1", ct: ct);
        var row = await MapRowAsync(ctx, profile.Value, ct);
        return Result<DocumentUploadResult>.Ok(new DocumentUploadResult(
            row, uploaded.Value.AssetId, queued.Value));
    }

    public async Task<Result<DocumentRow>> RegisterAssetAsync(
        MembershipContext ctx, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.upload") || !ctx.Has("assets.read"))
            return Result<DocumentRow>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DocumentRow>.Fail(writable.Error!);
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DocumentRow>.Fail(Errors.NotFound("asset", assetId.ToString()));

        var profile = await EnsureProfileAsync(ctx, assetId, ct);
        if (profile.IsFailure) return Result<DocumentRow>.Fail(profile.Error!);
        var queued = await EnqueueAsync(ctx, profile.Value, ct);
        if (queued.IsFailure) return Result<DocumentRow>.Fail(queued.Error!);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "document.registered", "document", profile.Value.DocumentId.ToString(), "success",
            detail: $"{asset.FileName};queued=1", ct: ct);
        return Result<DocumentRow>.Ok(await MapRowAsync(ctx, profile.Value, ct));
    }

    private async Task<Result<DocumentProfile>> EnsureProfileAsync(
        MembershipContext ctx, Guid assetId, CancellationToken ct)
    {
        var existing = await store.GetProfileByAssetAsync(ctx.OrgId, assetId, ct);
        if (existing is not null) return Result<DocumentProfile>.Ok(existing);
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DocumentProfile>.Fail(Errors.NotFound("asset", assetId.ToString()));
        var profile = new DocumentProfile
        {
            DocumentId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            AssetId = asset.AssetId,
            ContentHash = asset.Sha256,
            Title = asset.FileName,
            Family = DocumentFamily.Unclassified,
            Subtype = DocumentSubtype.Unknown,
            ClassificationSource = DocumentClassificationSource.Unknown,
            SourceType = DocumentSourceType.DirectUpload,
            ProcessingState = DocumentProcessingState.Received,
            VerificationState = DocumentVerificationState.Unverified,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        await store.AddProfileAsync(profile, ct);
        // A superseding asset marks its predecessor immediately, independent of
        // processing order. The chain itself remains the authoritative asset link.
        if (asset.SupersedesAssetId is Guid predecessorId)
        {
            var predecessor = await store.GetProfileByAssetAsync(ctx.OrgId, predecessorId, ct);
            if (predecessor is not null)
            {
                predecessor.IsSuperseded = true;
                predecessor.SupersededByDocumentId = profile.DocumentId;
                predecessor.UpdatedAtUtc = clock.UtcNow;
                await store.UpdateProfileAsync(predecessor, ct);
            }
        }
        await store.SaveChangesAsync(ct);
        return Result<DocumentProfile>.Ok(profile);
    }

    private async Task<Result<bool>> EnqueueAsync(
        MembershipContext ctx, DocumentProfile profile, CancellationToken ct)
    {
        if (!ctx.Has("assets.upload")) return Result<bool>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<bool>.Fail(writable.Error!);
        if (profile.ProcessingState == DocumentProcessingState.Processing)
            return Result<bool>.Fail(Errors.Conflict("This document is already being processed."));
        var attempt = await store.NextAttemptNumberAsync(ctx.OrgId, profile.DocumentId, ct);
        var payload = JsonSerializer.Serialize(new
        {
            documentId = profile.DocumentId,
            assetId = profile.AssetId,
            contentHash = profile.ContentHash,
            triggeredByMembershipId = ctx.MembershipId
        });
        var outcome = await jobs.EnqueueAsync(new JobRequest(
            JobType, payload, ctx.OrgId,
            $"document.process:{profile.DocumentId:N}:{profile.ContentHash}:{attempt}"), ct);
        if (outcome.IsFailure) return Result<bool>.Fail(outcome.Error!);
        profile.ProcessingState = DocumentProcessingState.Queued;
        profile.FailureCategory = null;
        profile.FailureDetail = null;
        profile.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateProfileAsync(profile, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "document.processing-queued", "document", profile.DocumentId.ToString(), "success",
            detail: $"job={outcome.Value};attempt={attempt}", ct: ct);
        return Result<bool>.Ok(true);
    }

    public async Task<Result<bool>> RetryAsync(
        MembershipContext ctx, Guid documentId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.upload")) return Result<bool>.Fail(Errors.Forbidden());
        var profile = await store.GetProfileAsync(ctx.OrgId, documentId, ct);
        if (profile is null) return Result<bool>.Fail(Errors.NotFound("document", documentId.ToString()));
        var queued = await EnqueueAsync(ctx, profile, ct);
        return queued.IsFailure
            ? Result<bool>.Fail(queued.Error!)
            : Result<bool>.Ok(true);
    }

    // ---------- inventory, detail, search ----------

    public async Task<Result<DocumentPage>> ListAsync(
        MembershipContext ctx, string? q, string? family, string? processingState,
        string? verificationState, string? sourceType, Guid? caseId,
        Guid? manufacturerId, Guid? productId, string? contentType,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? sort, bool desc,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<DocumentPage>.Fail(Errors.Forbidden());
        if (page <= 0) page = 1;
        if (pageSize is < 1 or > MaxPageSize) pageSize = 25;
        var query = (q ?? string.Empty).Trim();
        if (query.Length > 100)
            return Result<DocumentPage>.Fail(Errors.Validation("Search text must be 100 characters or fewer."));
        if (family is not null && !DocumentVocab.TryFamily(family, out _))
            return Result<DocumentPage>.Fail(Errors.Validation("Unknown document family."));
        if (processingState is not null && !Enum.TryParse<DocumentProcessingState>(processingState, true, out _))
            return Result<DocumentPage>.Fail(Errors.Validation("Unknown processing state."));
        if (verificationState is not null && !Enum.TryParse<DocumentVerificationState>(verificationState, true, out _))
            return Result<DocumentPage>.Fail(Errors.Validation("Unknown verification state."));
        if (sourceType is not null && !DocumentVocab.TrySource(sourceType, out _))
            return Result<DocumentPage>.Fail(Errors.Validation("Unknown source type."));
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc > toUtc)
            return Result<DocumentPage>.Fail(Errors.Validation("The start date must be before the end date."));
        var sortKey = (sort ?? "createdAtUtc").Trim();
        if (sortKey is not ("createdAtUtc" or "title" or "processingState" or "verificationState" or "fileName"))
            return Result<DocumentPage>.Fail(Errors.Validation(
                "Unknown sort field (createdAtUtc, title, fileName, processingState, verificationState)."));

        var result = await store.ListProfilesAsync(new DocumentQuery(
            ctx.OrgId, query.Length == 0 ? null : query, family, processingState,
            verificationState, sourceType, caseId, manufacturerId, productId, contentType,
            fromUtc, toUtc, sortKey, desc, page, pageSize), ct);
        var rows = await MapRowsAsync(ctx, result.Items, ct);
        return Result<DocumentPage>.Ok(new DocumentPage(rows, result.Total));
    }

    public async Task<Result<DocumentStats>> GetStatsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<DocumentStats>.Fail(Errors.Forbidden());
        var snapshot = await store.GetStatsAsync(ctx.OrgId, ct);
        var numbered = await store.ListProfilesWithDocumentNumberAsync(ctx.OrgId, 500, ct);
        var conflicts = ComputeRevisionConflicts(numbered);
        return Result<DocumentStats>.Ok(new DocumentStats(
            snapshot.Total, snapshot.Unclassified, snapshot.Queued, snapshot.Processing,
            snapshot.Partial, snapshot.Failed, snapshot.Unsupported, snapshot.Completed,
            snapshot.AwaitingVerification, snapshot.HumanVerified, snapshot.Indexed,
            conflicts.Count));
    }

    public async Task<Result<DocumentDetail>> GetAsync(
        MembershipContext ctx, Guid documentId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<DocumentDetail>.Fail(Errors.Forbidden());
        var profile = await store.GetProfileAsync(ctx.OrgId, documentId, ct);
        if (profile is null) return Result<DocumentDetail>.Fail(Errors.NotFound("document", documentId.ToString()));
        var asset = await assets.GetAsync(profile.AssetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DocumentDetail>.Fail(Errors.NotFound("document", documentId.ToString()));

        var canReadContent = ctx.Has("assets.download");
        var canReview = ctx.Has("knowledge.manage");
        var canVerify = ctx.Has("knowledge.verify");
        var permissions = new DocumentPermissions(
            true, canReadContent, canReadContent, ctx.Has("assets.upload"), canReview, canVerify);

        IReadOnlyList<DocumentMetadataCandidate> candidateRows = canReadContent
            ? await store.ListCandidatesAsync(ctx.OrgId, documentId, ct) : [];
        var relationships = await store.ListRelationshipsAsync(ctx.OrgId, documentId, ct);
        var visibleRelationships = new List<DocumentRelationshipView>();
        foreach (var relationship in relationships)
        {
            if (!CanSeeTarget(ctx, relationship.TargetKind)) continue;
            var exists = await TargetExistsAsync(ctx, relationship.TargetKind, relationship.TargetId, ct);
            if (relationship.TargetKind == DocumentTargetKind.KnowledgeDocument && !exists) continue;
            visibleRelationships.Add(new DocumentRelationshipView(
                relationship.RelationshipId, relationship.RelationshipType,
                relationship.TargetKind, relationship.TargetId, relationship.TargetLabel,
                relationship.Confidence, relationship.Status,
                canReadContent ? relationship.EvidenceText : null,
                canReadContent ? relationship.EvidencePage : null,
                relationship.Method, exists,
                relationship.ConfirmedByMembershipId, relationship.ConfirmedAtUtc));
        }

        var chain = await assets.ListVersionChainAsync(ctx.OrgId, profile.AssetId, ct);
        var versions = new List<DocumentVersionView>();
        foreach (var version in chain)
        {
            var versionProfile = await store.GetProfileByAssetAsync(ctx.OrgId, version.AssetId, ct);
            versions.Add(new DocumentVersionView(
                versionProfile?.DocumentId ?? Guid.Empty, version.AssetId, version.Version,
                version.FileName, version.SizeBytes, version.Sha256,
                versionProfile?.DeclaredRevision, versionProfile?.DocumentNumber,
                versionProfile?.ProcessingState.ToString() ?? "NotRegistered",
                versionProfile?.VerificationState.ToString() ?? "Unverified",
                version.AssetId == chain[^1].AssetId,
                version.AssetId != chain[^1].AssetId,
                version.CreatedAtUtc));
        }

        var runs = await store.ListRunsAsync(ctx.OrgId, documentId, 25, ct);
        var latestRun = runs.FirstOrDefault(r => r.RunId == profile.CurrentRunId)
            ?? runs.FirstOrDefault(r => r.State is DocumentRunState.Completed or DocumentRunState.Partial);
        var quality = await store.ListQualityChecksAsync(ctx.OrgId, documentId, latestRun?.RunId, ct);
        var verifications = await store.ListVerificationsAsync(ctx.OrgId, documentId, ct);
        var classificationReviews = await store.ListClassificationReviewsAsync(ctx.OrgId, documentId, ct);

        var numbered = await store.ListProfilesWithDocumentNumberAsync(ctx.OrgId, 500, ct);
        var conflictMap = ComputeRevisionConflicts(numbered);
        var conflicts = conflictMap.TryGetValue(documentId, out var foundConflicts)
            ? foundConflicts : [];

        var caseRefs = new List<DocumentCaseRef>();
        if (ctx.Has("cases.read"))
        {
            var relationRows = relationships.Where(r => r.TargetKind == DocumentTargetKind.Case).ToList();
            foreach (var relation in relationRows)
            {
                var kase = await cases.GetAsync(relation.TargetId, ct);
                if (kase is null || kase.OrgId != ctx.OrgId) continue;
                caseRefs.Add(new DocumentCaseRef(kase.CaseId, kase.CaseNumber,
                    $"/org/{ctx.OrgId}/cases/{kase.CaseId}"));
            }
        }

        var row = MapRow(profile, asset, caseRefs.Select(c => c.CaseId).ToList());
        var laterVersion = versions
            .Where(v => v.AssetVersion > asset.Version && v.DocumentId != Guid.Empty)
            .OrderBy(v => v.AssetVersion)
            .FirstOrDefault();
        if (laterVersion is not null)
            row = row with
            {
                IsSuperseded = true,
                SupersededByDocumentId = laterVersion.DocumentId
            };
        return Result<DocumentDetail>.Ok(new DocumentDetail(
            row, asset.Sha256,
            canReadContent ? profile.SummaryText : null,
            canReadContent ? profile.SummaryMethod : null,
            profile.FailureDetail,
            candidateRows.Select(ToFieldView).ToList(),
            visibleRelationships,
            versions, runs.Select(ToRunView).ToList(),
            quality.Select(q => new DocumentQualityView(q.CheckKey, q.Status, q.Detail)).ToList(),
            verifications.Select(v => new DocumentVerificationView(
                v.VerificationId, v.Decision, v.Scope, v.Note, v.ContentHash,
                v.DeclaredRevision, v.ReviewerMembershipId, v.CreatedAtUtc)).ToList(),
            classificationReviews.Select(r => new DocumentClassificationReviewView(
                r.ReviewId, r.ProposedFamily, r.ProposedSubtype, r.Source, r.Decision,
                r.FinalFamily.ToString(), r.FinalSubtype.ToString(), r.Note,
                r.ReviewerMembershipId, r.CreatedAtUtc)).ToList(),
            conflicts, caseRefs, permissions,
            "official-latest-revision-cannot-be-verified",
            BuildLimitations(profile, canReadContent)));
    }

    public async Task<Result<DocumentSearchPage>> SearchAsync(
        MembershipContext ctx, string query, string? family, string? processingState,
        string? verificationState, Guid? caseId, Guid? manufacturerId, Guid? productId,
        int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<DocumentSearchPage>.Fail(Errors.Forbidden());
        query = (query ?? string.Empty).Trim();
        if (query.Length is < 2 or > 120)
            return Result<DocumentSearchPage>.Fail(Errors.Validation(
                "Search text must be 2-120 characters."));
        if (page <= 0) page = 1;
        if (pageSize is < 1 or > MaxSearchPageSize) pageSize = 20;
        if (family is not null && !DocumentVocab.TryFamily(family, out _))
            return Result<DocumentSearchPage>.Fail(Errors.Validation("Unknown document family."));
        if (processingState is not null && !Enum.TryParse<DocumentProcessingState>(processingState, true, out _))
            return Result<DocumentSearchPage>.Fail(Errors.Validation("Unknown processing state."));
        if (verificationState is not null && !Enum.TryParse<DocumentVerificationState>(verificationState, true, out _))
            return Result<DocumentSearchPage>.Fail(Errors.Validation("Unknown verification state."));

        var includeContent = ctx.Has("assets.download");
        var result = await store.SearchAsync(new DocumentSearchQuery(
            ctx.OrgId, query, family, processingState, verificationState, caseId,
            manufacturerId, productId, page, pageSize, includeContent), ct);
        var rows = await MapRowsAsync(ctx, await store.ListProfilesByIdsAsync(
            ctx.OrgId, result.Items.Select(i => i.DocumentId).Distinct().ToList(), ct), ct);
        var byId = rows.ToDictionary(r => r.DocumentId);
        var hits = new List<DocumentSearchRow>();
        foreach (var item in result.Items)
        {
            if (!byId.TryGetValue(item.DocumentId, out var row)) continue;
            hits.Add(new DocumentSearchRow(
                row, includeContent ? item.BlockId : null,
                includeContent ? item.PageNumber : null,
                includeContent ? item.SectionTitle : null,
                includeContent ? item.Snippet : null, item.MatchKind));
        }
        var limitations = new List<string> { "keyword-search-only", "no-semantic-index" };
        if (!includeContent) limitations.Add("snippets-require-download-permission");
        return Result<DocumentSearchPage>.Ok(new DocumentSearchPage(
            hits, result.Total, page, pageSize, "sql-keyword-v1", limitations));
    }

    public async Task<Result<DocumentTextResult>> GetTextAsync(
        MembershipContext ctx, Guid documentId, int? pageNumber, int take, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read") || !ctx.Has("assets.download"))
            return Result<DocumentTextResult>.Fail(Errors.Forbidden());
        var profile = await store.GetProfileAsync(ctx.OrgId, documentId, ct);
        if (profile is null) return Result<DocumentTextResult>.Fail(Errors.NotFound("document", documentId.ToString()));
        if (take is < 1 or > MaxTextBlocks) take = 500;
        var run = await store.GetLatestSuccessfulRunAsync(ctx.OrgId, documentId, ct);
        var runId = profile.CurrentRunId ?? run?.RunId;
        if (runId is null)
            return Result<DocumentTextResult>.Ok(new DocumentTextResult(
                documentId, Guid.Empty, profile.ExtractionMethod, profile.PageCount, [],
                false, BuildLimitations(profile, true)));
        var blocks = await store.ListBlocksAsync(ctx.OrgId, documentId, runId, pageNumber, take + 1, ct);
        var truncated = blocks.Count > take;
        return Result<DocumentTextResult>.Ok(new DocumentTextResult(
            documentId, runId.Value, run?.Method ?? profile.ExtractionMethod, profile.PageCount,
            blocks.Take(take).Select(b => new DocumentTextBlockView(
                b.BlockId, b.PageNumber, b.Ordinal, b.Kind, b.SectionTitle, b.Text, b.CharCount)).ToList(),
            truncated, BuildLimitations(profile, true)));
    }

    // ---------- queues ----------

    public async Task<Result<IReadOnlyList<DocumentRow>>> ProcessingQueueAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<IReadOnlyList<DocumentRow>>.Fail(Errors.Forbidden());
        var rows = await store.ListProcessingQueueAsync(ctx.OrgId, 100, ct);
        return Result<IReadOnlyList<DocumentRow>>.Ok(await MapRowsAsync(ctx, rows, ct));
    }

    public async Task<Result<IReadOnlyList<DocumentRow>>> VerificationQueueAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.verify")) return Result<IReadOnlyList<DocumentRow>>.Fail(Errors.Forbidden());
        var rows = await store.ListVerificationQueueAsync(ctx.OrgId, 100, ct);
        return Result<IReadOnlyList<DocumentRow>>.Ok(await MapRowsAsync(ctx, rows, ct));
    }

    // ---------- review / verification ----------

    public async Task<Result<DocumentDetail>> ClassifyAsync(
        MembershipContext ctx, Guid documentId, string family, string subtype,
        string? note, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<DocumentDetail>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DocumentDetail>.Fail(writable.Error!);
        var profile = await store.GetProfileAsync(ctx.OrgId, documentId, ct);
        if (profile is null) return Result<DocumentDetail>.Fail(Errors.NotFound("document", documentId.ToString()));
        var applied = await ApplyUserClassificationAsync(ctx, profile, family, subtype, note,
            DocumentClassificationSource.HumanConfirmed, ct);
        if (applied.IsFailure) return Result<DocumentDetail>.Fail(applied.Error!);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "document.classified", "document", documentId.ToString(), "success",
            detail: $"{family}/{subtype}", ct: ct);
        return await GetAsync(ctx, documentId, ct);
    }

    private async Task<Result> ApplyUserClassificationAsync(
        MembershipContext ctx, DocumentProfile profile, string? family, string? subtype,
        string? note, DocumentClassificationSource source, CancellationToken ct)
    {
        var finalFamily = profile.Family;
        var finalSubtype = profile.Subtype;
        if (family is not null)
        {
            if (!DocumentVocab.TryFamily(family, out finalFamily))
                return Result.Fail(Errors.Validation("Unknown document family."));
        }
        if (subtype is not null)
        {
            if (!DocumentVocab.TrySubtype(subtype, out finalSubtype))
                return Result.Fail(Errors.Validation("Unknown document subtype."));
        }
        if (family is null && subtype is null)
            return Result.Fail(Errors.Validation("A family or subtype is required."));

        await store.AddClassificationReviewAsync(new DocumentClassificationReview
        {
            ReviewId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            DocumentId = profile.DocumentId,
            ProposedFamily = profile.Family.ToString(),
            ProposedSubtype = profile.Subtype.ToString(),
            Source = profile.ClassificationSource.ToString(),
            Decision = "Corrected",
            FinalFamily = finalFamily,
            FinalSubtype = finalSubtype,
            Note = Limit(note, 500),
            ReviewerMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        profile.Family = finalFamily;
        profile.Subtype = finalSubtype;
        profile.ClassificationSource = source;
        profile.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateProfileAsync(profile, ct);
        // A human classification decision also closes the matching open proposal,
        // so the field panel never keeps showing a proposal that was just decided.
        var candidates = await store.ListCandidatesAsync(ctx.OrgId, profile.DocumentId, ct);
        foreach (var candidate in candidates.Where(c =>
                     c.Status == DocumentCandidateStatus.Proposed
                     && c.FieldKey is DocumentMetadataField.Family or DocumentMetadataField.Subtype))
        {
            var value = candidate.NormalizedValue ?? candidate.OriginalValue;
            var expected = candidate.FieldKey == DocumentMetadataField.Family
                ? finalFamily.ToString() : finalSubtype.ToString();
            candidate.Status = string.Equals(value, expected, StringComparison.OrdinalIgnoreCase)
                ? DocumentCandidateStatus.Accepted : DocumentCandidateStatus.Rejected;
            candidate.ReviewedByMembershipId = ctx.MembershipId;
            candidate.ReviewedAtUtc = clock.UtcNow;
            candidate.ReviewNote = Limit(note, 500);
            await store.UpdateCandidateAsync(candidate, ct);
        }
        await store.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result<DocumentDetail>> ReviewFieldAsync(
        MembershipContext ctx, Guid documentId, Guid candidateId,
        string decision, string? correctedValue, string? note, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<DocumentDetail>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DocumentDetail>.Fail(writable.Error!);
        var profile = await store.GetProfileAsync(ctx.OrgId, documentId, ct);
        if (profile is null) return Result<DocumentDetail>.Fail(Errors.NotFound("document", documentId.ToString()));
        var candidate = await store.GetCandidateAsync(ctx.OrgId, documentId, candidateId, ct);
        if (candidate is null)
            return Result<DocumentDetail>.Fail(Errors.NotFound("candidate", candidateId.ToString()));
        if (DocumentCandidateStatus.IsDecided(candidate.Status))
            return Result<DocumentDetail>.Fail(Errors.Conflict(
                $"This candidate was already {candidate.Status}."));

        var normalizedDecision = (decision ?? string.Empty).Trim();
        if (normalizedDecision is not ("Accept" or "Correct" or "Reject"))
            return Result<DocumentDetail>.Fail(Errors.Validation("Decision must be Accept, Correct or Reject."));
        var value = Limit(correctedValue, 300);
        if (normalizedDecision == "Correct" && string.IsNullOrWhiteSpace(value))
            return Result<DocumentDetail>.Fail(Errors.Validation("A corrected value is required."));

        candidate.Status = normalizedDecision switch
        {
            "Accept" => DocumentCandidateStatus.Accepted,
            "Correct" => DocumentCandidateStatus.Corrected,
            _ => DocumentCandidateStatus.Rejected
        };
        if (normalizedDecision == "Correct") candidate.NormalizedValue = value;
        candidate.ReviewedByMembershipId = ctx.MembershipId;
        candidate.ReviewedAtUtc = clock.UtcNow;
        candidate.ReviewNote = Limit(note, 500);
        await store.UpdateCandidateAsync(candidate, ct);

        if (candidate.Status != DocumentCandidateStatus.Rejected)
        {
            var accepted = candidate.NormalizedValue ?? candidate.OriginalValue;
            ApplyAcceptedField(profile, candidate.FieldKey, accepted);
            profile.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateProfileAsync(profile, ct);
        }
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "document.field-reviewed", "document", documentId.ToString(), "success",
            detail: $"{candidate.FieldKey}={candidate.Status}", ct: ct);
        return await GetAsync(ctx, documentId, ct);
    }

    private static void ApplyAcceptedField(DocumentProfile profile, string fieldKey, string? value)
    {
        if (value is null) return;
        switch (fieldKey)
        {
            case DocumentMetadataField.Title:
                profile.Title = value;
                break;
            case DocumentMetadataField.DocumentNumber:
                profile.DocumentNumber = value;
                break;
            case DocumentMetadataField.DeclaredRevision:
                profile.DeclaredRevision = value;
                break;
            case DocumentMetadataField.ManufacturerName:
                profile.ManufacturerName = value;
                break;
            case DocumentMetadataField.ProductName:
                profile.ProductName = value;
                break;
            case DocumentMetadataField.Language:
                profile.LanguageCode = value.Length > 16 ? value[..16] : value;
                profile.LanguageBasis = "human-reviewed";
                break;
            case DocumentMetadataField.Family:
                if (DocumentVocab.TryFamily(value, out var family))
                {
                    profile.Family = family;
                    profile.ClassificationSource = DocumentClassificationSource.HumanConfirmed;
                }
                break;
            case DocumentMetadataField.Subtype:
                if (DocumentVocab.TrySubtype(value, out var subtype))
                {
                    profile.Subtype = subtype;
                    profile.ClassificationSource = DocumentClassificationSource.HumanConfirmed;
                }
                break;
        }
    }

    public async Task<Result<DocumentDetail>> ReviewRelationshipAsync(
        MembershipContext ctx, Guid documentId, Guid relationshipId,
        string decision, string? note, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.manage")) return Result<DocumentDetail>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DocumentDetail>.Fail(writable.Error!);
        var profile = await store.GetProfileAsync(ctx.OrgId, documentId, ct);
        if (profile is null) return Result<DocumentDetail>.Fail(Errors.NotFound("document", documentId.ToString()));
        var relationship = await store.GetRelationshipAsync(ctx.OrgId, documentId, relationshipId, ct);
        if (relationship is null)
            return Result<DocumentDetail>.Fail(Errors.NotFound("relationship", relationshipId.ToString()));
        if (relationship.Status != DocumentRelationshipStatus.Proposed)
            return Result<DocumentDetail>.Fail(Errors.Conflict(
                $"This relationship is already {relationship.Status}."));
        var confirm = string.Equals(decision, "Confirm", StringComparison.OrdinalIgnoreCase);
        var reject = string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase);
        if (!confirm && !reject)
            return Result<DocumentDetail>.Fail(Errors.Validation("Decision must be Confirm or Reject."));

        relationship.Status = confirm
            ? DocumentRelationshipStatus.Confirmed : DocumentRelationshipStatus.Rejected;
        relationship.Confidence = confirm
            ? DocumentRelationshipConfidence.HumanConfirmed : relationship.Confidence;
        if (confirm)
        {
            relationship.ConfirmedByMembershipId = ctx.MembershipId;
            relationship.ConfirmedAtUtc = clock.UtcNow;
            if (relationship.TargetKind == DocumentTargetKind.Manufacturer)
                profile.ManufacturerId = relationship.TargetId;
            if (relationship.TargetKind == DocumentTargetKind.Product)
                profile.ProductId = relationship.TargetId;
        }
        profile.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRelationshipAsync(relationship, ct);
        await store.UpdateProfileAsync(profile, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "document.relationship-reviewed", "document", documentId.ToString(), "success",
            detail: $"{relationship.RelationshipType}:{relationship.Status}"
                + (string.IsNullOrWhiteSpace(note) ? "" : $";note={Limit(note, 200)}"),
            ct: ct);
        return await GetAsync(ctx, documentId, ct);
    }

    public async Task<Result<DocumentDetail>> VerifyAsync(
        MembershipContext ctx, Guid documentId, string decision, string? note, string? scope,
        CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.verify")) return Result<DocumentDetail>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<DocumentDetail>.Fail(writable.Error!);
        var profile = await store.GetProfileAsync(ctx.OrgId, documentId, ct);
        if (profile is null) return Result<DocumentDetail>.Fail(Errors.NotFound("document", documentId.ToString()));
        var asset = await assets.GetAsync(profile.AssetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DocumentDetail>.Fail(Errors.NotFound("document", documentId.ToString()));
        var normalized = (decision ?? string.Empty).Trim();
        if (normalized is not (DocumentVerificationDecision.Verified or DocumentVerificationDecision.Rejected))
            return Result<DocumentDetail>.Fail(Errors.Validation("Decision must be Verified or Rejected."));
        if (profile.VerificationState == DocumentVerificationState.HumanVerified
            && normalized == DocumentVerificationDecision.Verified
            && profile.ContentHash == asset.Sha256)
            return Result<DocumentDetail>.Fail(Errors.Conflict("This exact content is already verified."));

        var reviewScope = string.IsNullOrWhiteSpace(scope) ? "document-identity" : scope.Trim();
        if (reviewScope.Length > 80)
            return Result<DocumentDetail>.Fail(Errors.Validation("Scope is limited to 80 characters."));
        await store.AddVerificationAsync(new DocumentVerification
        {
            VerificationId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            DocumentId = documentId,
            AssetId = asset.AssetId,
            ContentHash = asset.Sha256,
            DeclaredRevision = profile.DeclaredRevision,
            Decision = normalized,
            Scope = reviewScope,
            Note = Limit(note, 1000),
            ReviewerMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        profile.VerificationState = normalized == DocumentVerificationDecision.Verified
            ? DocumentVerificationState.HumanVerified : DocumentVerificationState.Rejected;
        profile.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateProfileAsync(profile, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "document.verified", "document", documentId.ToString(), "success",
            detail: $"decision={normalized};scope={reviewScope};hash={asset.Sha256[..12]}", ct: ct);
        return await GetAsync(ctx, documentId, ct);
    }

    // ---------- comparison ----------

    public async Task<Result<DocumentComparisonResult>> CompareAsync(
        MembershipContext ctx, Guid documentId, Guid otherDocumentId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read") || !ctx.Has("assets.download"))
            return Result<DocumentComparisonResult>.Fail(Errors.Forbidden());
        if (documentId == otherDocumentId)
            return Result<DocumentComparisonResult>.Fail(Errors.Validation("Choose two different documents."));
        var left = await store.GetProfileAsync(ctx.OrgId, documentId, ct);
        var right = await store.GetProfileAsync(ctx.OrgId, otherDocumentId, ct);
        if (left is null) return Result<DocumentComparisonResult>.Fail(Errors.NotFound("document", documentId.ToString()));
        if (right is null) return Result<DocumentComparisonResult>.Fail(Errors.NotFound("document", otherDocumentId.ToString()));
        var leftRun = await store.GetLatestSuccessfulRunAsync(ctx.OrgId, documentId, ct);
        var rightRun = await store.GetLatestSuccessfulRunAsync(ctx.OrgId, otherDocumentId, ct);
        var leftBlocks = leftRun is null
            ? await store.ListBlocksAsync(ctx.OrgId, documentId, left.CurrentRunId, null, 2_000, ct)
            : await store.ListBlocksAsync(ctx.OrgId, documentId, leftRun.RunId, null, 2_000, ct);
        var rightBlocks = rightRun is null
            ? await store.ListBlocksAsync(ctx.OrgId, otherDocumentId, right.CurrentRunId, null, 2_000, ct)
            : await store.ListBlocksAsync(ctx.OrgId, otherDocumentId, rightRun.RunId, null, 2_000, ct);
        var leftLines = leftBlocks.Select(b => new CompareLine(b.Text, b.PageNumber, b.SectionTitle)).ToList();
        var rightLines = rightBlocks.Select(b => new CompareLine(b.Text, b.PageNumber, b.SectionTitle)).ToList();
        var diff = DocumentTextComparer.Compare(leftLines, rightLines);
        var fieldDiffs = new List<DocumentFieldDiff>();
        AddDiff(fieldDiffs, "declaredRevision", left.DeclaredRevision, right.DeclaredRevision);
        AddDiff(fieldDiffs, "documentNumber", left.DocumentNumber, right.DocumentNumber);
        AddDiff(fieldDiffs, "family", left.Family.ToString(), right.Family.ToString());
        AddDiff(fieldDiffs, "subtype", left.Subtype.ToString(), right.Subtype.ToString());
        AddDiff(fieldDiffs, "contentHash", left.ContentHash, right.ContentHash);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "document.compared", "document", documentId.ToString(), "success",
            detail: $"other={otherDocumentId};method={diff.Method}", ct: ct);
        return Result<DocumentComparisonResult>.Ok(new DocumentComparisonResult(
            diff.Supported, diff.Method, diff.Limitation, documentId, otherDocumentId,
            diff.Added.Select(l => ToLine(l, "right")).ToList(),
            diff.Removed.Select(l => ToLine(l, "left")).ToList(),
            diff.Unchanged.Take(200).Select(l => ToLine(l, "both")).ToList(),
            left.PageCount, right.PageCount, fieldDiffs, Persisted: false));
    }

    private static void AddDiff(List<DocumentFieldDiff> diffs, string field, string? left, string? right)
    {
        if (!string.Equals(left, right, StringComparison.Ordinal))
            diffs.Add(new DocumentFieldDiff(field, left, right));
    }

    private static DocumentComparisonLine ToLine(CompareLine line, string side) =>
        new(side, line.Text, line.PageNumber, line.SectionTitle);

    // ---------- mapping ----------

    private async Task<DocumentRow> MapRowAsync(
        MembershipContext ctx, DocumentProfile profile, CancellationToken ct)
    {
        var asset = await assets.GetAsync(profile.AssetId, ct);
        if (asset is null) throw new InvalidOperationException("The document asset could not be loaded.");
        var refs = await links.ListCaseRefsAsync(ctx.OrgId, [profile.AssetId], ct);
        return MapRow(profile, asset, refs.Select(r => r.CaseId).ToList());
    }

    private async Task<IReadOnlyList<DocumentRow>> MapRowsAsync(
        MembershipContext ctx, IReadOnlyList<DocumentProfile> profiles, CancellationToken ct)
    {
        if (profiles.Count == 0) return [];
        var assetRows = new List<DigitalAsset>();
        foreach (var id in profiles.Select(p => p.AssetId).Distinct())
        {
            var asset = await assets.GetAsync(id, ct);
            if (asset is not null && asset.OrgId == ctx.OrgId && !asset.IsDeleted) assetRows.Add(asset);
        }
        var byAsset = assetRows.ToDictionary(a => a.AssetId);
        var refs = await links.ListCaseRefsAsync(ctx.OrgId,
            profiles.Select(p => p.AssetId).Distinct().ToList(), ct);
        var rows = new List<DocumentRow>();
        foreach (var profile in profiles)
        {
            if (!byAsset.TryGetValue(profile.AssetId, out var asset)) continue;
            rows.Add(MapRow(profile, asset, refs
                .Where(r => r.AssetId == profile.AssetId).Select(r => r.CaseId).ToList()));
        }
        return rows;
    }

    private static DocumentRow MapRow(
        DocumentProfile profile, DigitalAsset asset, IReadOnlyList<Guid> caseIds) => new(
        profile.DocumentId, profile.AssetId, profile.OrgId, profile.Title,
        asset.FileName, asset.ContentType, asset.SizeBytes,
        profile.Family.ToString(), profile.Subtype.ToString(),
        profile.ClassificationSource.ToString(), profile.SourceType.ToString(),
        profile.ProcessingState.ToString(), profile.VerificationState.ToString(),
        profile.DeclaredRevision, profile.DocumentNumber,
        profile.ManufacturerId, profile.ManufacturerName,
        profile.ProductId, profile.ProductName,
        profile.LanguageCode, profile.LanguageBasis,
        profile.PageCount, profile.BlockCount, profile.ExtractedCharCount,
        profile.ExtractionMethod, profile.ProcessingVersion,
        profile.FailureCategory, profile.QualityStatus,
        asset.Version, asset.SupersedesAssetId,
        profile.IsSuperseded, profile.SupersededByDocumentId,
        profile.CreatedAtUtc, profile.ProcessedAtUtc, caseIds);

    private static DocumentFieldView ToFieldView(DocumentMetadataCandidate c) => new(
        c.CandidateId, c.FieldKey, c.OriginalValue, c.NormalizedValue, c.SourceText,
        c.PageNumber, c.Method, c.SourceKind, c.Status, c.ReviewNote, c.ReviewedAtUtc);

    private static DocumentRunView ToRunView(DocumentProcessingRun r) => new(
        r.RunId, r.AttemptNumber, r.State.ToString(), r.Stage, r.Method, r.Engine,
        r.EngineVersion, r.PolicyVersion, r.StartedAtUtc, r.CompletedAtUtc,
        r.PageCount, r.BlockCount, r.CharCount, r.ResultCode,
        r.ErrorCategory, r.ErrorMessage, r.TriggeredByMembershipId);

    // ---------- helpers ----------

    private static IReadOnlyList<string> BuildLimitations(DocumentProfile profile, bool canReadContent)
    {
        var limits = new List<string> { "official-latest-revision-cannot-be-verified" };
        if (!canReadContent) limits.Add("extracted-content-requires-download-permission");
        if (profile.ProcessingState == DocumentProcessingState.Unsupported)
            limits.Add("format-not-supported");
        if (profile.FailureCategory == "no-text-layer") limits.Add("no-ocr-available");
        if (profile.ProcessingState == DocumentProcessingState.Failed)
            limits.Add("processing-failed");
        if (profile.ProcessingState == DocumentProcessingState.Partial)
            limits.Add("partial-extraction");
        if (profile.ExtractionMethod is "pdf-text-v1" or "docx-text-v1")
            limits.Add("table-structure-not-extracted");
        limits.Add("no-semantic-search");
        return limits.Distinct().ToList();
    }

    private static bool CanSeeTarget(MembershipContext ctx, string targetKind) => targetKind switch
    {
        DocumentTargetKind.Case => ctx.Has("cases.read"),
        DocumentTargetKind.Manufacturer or DocumentTargetKind.Product
            or DocumentTargetKind.KnowledgeDocument => ctx.Has("knowledge.read"),
        DocumentTargetKind.InventoryItem => ctx.Has("inventory.read"),
        DocumentTargetKind.Equipment => ctx.Has("equipment.read"),
        DocumentTargetKind.CatalogItem => ctx.Has("catalog.read"),
        _ => false
    };

    private async Task<bool> TargetExistsAsync(
        MembershipContext ctx, string kind, Guid id, CancellationToken ct) => kind switch
    {
        DocumentTargetKind.Case => await cases.GetAsync(id, ct) is { } c && c.OrgId == ctx.OrgId,
        DocumentTargetKind.Manufacturer => await manufacturers.GetAsync(id, ct) is { } m && m.OrgId == ctx.OrgId,
        DocumentTargetKind.Product => await products.GetAsync(id, ct) is { } p && p.OrgId == ctx.OrgId,
        DocumentTargetKind.KnowledgeDocument => await techDocs.GetAsync(id, ct) is { } d
            && d.OrgId == ctx.OrgId
            && (d.Access != TechDocAccess.Restricted
                || ctx.Has("knowledge.manage") || ctx.Has("knowledge.verify") || ctx.Has("knowledge.approve")),
        DocumentTargetKind.InventoryItem => await inventory.GetAsync(id, ct) is { } i && i.OrgId == ctx.OrgId,
        DocumentTargetKind.Equipment => await equipment.GetAsync(id, ct) is { } e && e.OrgId == ctx.OrgId,
        DocumentTargetKind.CatalogItem => await catalog.GetAsync(id, ct) is { } ci && ci.OrgId == ctx.OrgId,
        _ => false
    };

    private static Dictionary<Guid, List<DocumentRevisionConflict>> ComputeRevisionConflicts(
        IReadOnlyList<DocumentProfile> profiles)
    {
        var result = new Dictionary<Guid, List<DocumentRevisionConflict>>();
        var groups = profiles
            .Where(p => !string.IsNullOrWhiteSpace(p.DocumentNumber))
            .GroupBy(p => p.DocumentNumber!.Trim().ToUpperInvariant(), StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var rows = group.ToList();
            if (rows.Count < 2) continue;
            var revisions = rows.Select(r => r.DeclaredRevision?.Trim().ToUpperInvariant())
                .Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var conflicts = result.GetValueOrDefault(row.DocumentId) ?? [];
                if (revisions.Count > 1)
                {
                    var other = rows.FirstOrDefault(r => r.DocumentId != row.DocumentId
                        && !string.Equals(r.DeclaredRevision?.Trim(), row.DeclaredRevision?.Trim(),
                            StringComparison.OrdinalIgnoreCase));
                    conflicts.Add(new DocumentRevisionConflict(
                        "declared-revision-conflict",
                        $"The same document number is declared with revisions: {string.Join(", ", revisions)}.",
                        other?.DocumentId, other?.Title));
                }
                var sameRevision = rows.Where(r => r.DocumentId != row.DocumentId
                    && string.Equals(r.DeclaredRevision?.Trim(), row.DeclaredRevision?.Trim(),
                        StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(r.DeclaredRevision)
                    && !string.Equals(r.ContentHash, row.ContentHash, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (var other in sameRevision)
                {
                    conflicts.Add(new DocumentRevisionConflict(
                        "same-revision-different-content",
                        $"Revision '{row.DeclaredRevision}' is declared for different content hashes.",
                        other.DocumentId, other.Title));
                }
                if (conflicts.Count > 0) result[row.DocumentId] = conflicts
                    .GroupBy(c => (c.Kind, c.OtherDocumentId)).Select(g => g.First()).ToList();
            }
        }
        return result;
    }

    private static string? Limit(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length > max ? trimmed[..max] : trimmed;
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }
}
