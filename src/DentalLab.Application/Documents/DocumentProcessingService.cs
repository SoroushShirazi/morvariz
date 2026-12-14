// MP24: deterministic processing orchestration. The original asset is only
// read through the existing tenant-keyed file store; every derived row points
// back to the exact run, asset and content hash. Retries never delete human
// decisions and never touch the original bytes.

using DentalLab.Application.Audit;
using DentalLab.Application.Documents.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Documents;
using DentalLab.Domain.Files;

namespace DentalLab.Application.Documents;

public sealed class DocumentProcessingService(
    IDocumentIntelligenceStore store,
    IAssetStore assets,
    IFileStore files,
    IDocumentParser parser,
    IManufacturerStore manufacturers,
    IKnowledgeProductStore products,
    IAuditWriter audit,
    IClock clock)
{
    public const string PolicyVersion = "mp24-policy-1";
    public const int MaxBlocks = 6_000;
    public const int MaxChars = 500_000;

    public async Task<Result> ProcessAsync(
        Guid orgId, Guid documentId, Guid? triggeredByMembershipId, CancellationToken ct = default)
    {
        if (orgId == Guid.Empty || documentId == Guid.Empty)
            return Result.Fail(Errors.Validation("Organization and document are required."));
        var profile = await store.GetProfileAsync(orgId, documentId, ct);
        if (profile is null) return Result.Fail(Errors.NotFound("document", documentId.ToString()));
        var asset = await assets.GetAsync(profile.AssetId, ct);
        if (asset is null || asset.OrgId != orgId || asset.IsDeleted)
            return Result.Fail(Errors.NotFound("asset", profile.AssetId.ToString()));

        var attempt = await store.NextAttemptNumberAsync(orgId, documentId, ct);
        var run = new DocumentProcessingRun
        {
            RunId = Guid.NewGuid(),
            OrgId = orgId,
            DocumentId = documentId,
            AssetId = asset.AssetId,
            ContentHash = asset.Sha256,
            AttemptNumber = attempt,
            State = DocumentRunState.Running,
            Stage = "opening-original",
            PolicyVersion = PolicyVersion,
            StartedAtUtc = clock.UtcNow,
            CreatedAtUtc = clock.UtcNow,
            TriggeredByMembershipId = triggeredByMembershipId
        };
        await store.AddRunAsync(run, ct);
        profile.ProcessingState = DocumentProcessingState.Processing;
        profile.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateProfileAsync(profile, ct);
        await store.SaveChangesAsync(ct);

        var opened = await files.OpenReadAsync(asset.StorageKey, orgId, ct);
        if (opened.IsFailure) return await FailAsync(profile, run, "storage",
            opened.Error!.Message, retryable: true, ct);

        ParsedDocument parsed;
        try
        {
            await using var content = opened.Value.Content;
            parsed = await parser.ParseAsync(content, asset.ContentType, asset.FileName, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return await FailAsync(profile, run, "parser-exception",
                ex.GetType().Name + ": " + ex.Message, retryable: true, ct);
        }

        if (parsed.State == ParsedDocumentState.Unsupported)
            return await UnsupportedAsync(profile, run, parsed, ct);

        // Bound the persisted evidence. Truncation is a partial result, never silent.
        var blocks = new List<DocumentTextBlock>();
        var chars = 0;
        var truncated = false;
        var ordinal = 0;
        foreach (var block in parsed.Blocks)
        {
            if (blocks.Count >= MaxBlocks || chars >= MaxChars) { truncated = true; break; }
            var text = DocumentExtractionRules.CleanLine(block.Text);
            if (text.Length == 0) continue;
            var remaining = MaxChars - chars;
            if (text.Length > remaining)
            {
                text = text[..remaining];
                truncated = true;
            }
            chars += text.Length;
            ordinal++;
            blocks.Add(new DocumentTextBlock
            {
                BlockId = Guid.NewGuid(),
                OrgId = orgId,
                DocumentId = documentId,
                RunId = run.RunId,
                PageNumber = block.PageNumber < 0 ? 0 : block.PageNumber,
                Ordinal = ordinal,
                Kind = block.Kind,
                SectionTitle = block.SectionTitle is { Length: > 200 } ? block.SectionTitle[..200] : block.SectionTitle,
                Text = text,
                CharCount = text.Length
            });
        }

        var warnings = parsed.Warnings.ToList();
        if (truncated) warnings.Add("persisted-evidence-truncated");
        var state = parsed.State == ParsedDocumentState.Partial || truncated
            ? DocumentRunState.Partial : DocumentRunState.Completed;

        if (blocks.Count > 0) await store.AddBlocksAsync(blocks, ct);

        var sourceLines = blocks
            .Select(b => new SourceLine(b.PageNumber, b.Ordinal, b.Text, b.SectionTitle))
            .ToList();
        var extracted = DocumentExtractionRules.Extract(sourceLines, asset.FileName);

        // Classification only fills an unknown/deterministic slot. A human decision is never overwritten.
        if (extracted.Classification is not null &&
            profile.ClassificationSource is DocumentClassificationSource.Unknown
                or DocumentClassificationSource.DeterministicRule)
        {
            profile.Family = extracted.Classification.Family;
            profile.Subtype = extracted.Classification.Subtype;
            profile.ClassificationSource = DocumentClassificationSource.DeterministicRule;
        }

        await store.RemoveOpenCandidatesAsync(orgId, documentId, run.RunId, ct);
        var existing = await store.ListCandidatesAsync(orgId, documentId, ct);
        var decidedFields = existing
            .Where(c => DocumentCandidateStatus.IsDecided(c.Status))
            .Select(c => c.FieldKey)
            .ToHashSet(StringComparer.Ordinal);
        var candidates = new List<DocumentMetadataCandidate>();
        foreach (var draft in extracted.Candidates)
        {
            // A human decision owns its field; a later run never proposes a competing value there.
            if (decidedFields.Contains(draft.FieldKey)) continue;
            var duplicate = existing.Any(c => c.FieldKey == draft.FieldKey
                && string.Equals(c.NormalizedValue ?? c.OriginalValue, draft.NormalizedValue ?? draft.OriginalValue,
                    StringComparison.Ordinal));
            if (duplicate) continue;
            candidates.Add(new DocumentMetadataCandidate
            {
                CandidateId = Guid.NewGuid(),
                OrgId = orgId,
                DocumentId = documentId,
                RunId = run.RunId,
                FieldKey = draft.FieldKey,
                OriginalValue = draft.OriginalValue,
                NormalizedValue = draft.NormalizedValue,
                SourceText = draft.SourceText,
                PageNumber = draft.PageNumber,
                Method = draft.Method,
                SourceKind = "extracted-text",
                Status = DocumentCandidateStatus.Proposed,
                CreatedAtUtc = clock.UtcNow
            });
        }
        if (candidates.Count > 0) await store.AddCandidatesAsync(candidates, ct);

        ApplyProfileMetadata(profile, candidates, sourceLines);

        profile.PageCount = parsed.PageCount;
        profile.BlockCount = blocks.Count;
        profile.ExtractedCharCount = chars;
        profile.ExtractionMethod = parsed.Method;
        profile.ProcessingVersion = $"{parsed.Engine}/{parsed.EngineVersion ?? "unknown"}+{PolicyVersion}";
        profile.CurrentRunId = blocks.Count > 0 ? run.RunId : null;
        profile.ProcessedAtUtc = clock.UtcNow;
        profile.UpdatedAtUtc = clock.UtcNow;
        profile.FailureCategory = state == DocumentRunState.Partial ? "partial-extraction" : null;
        profile.FailureDetail = warnings.Count == 0 ? null : string.Join("; ", warnings);
        profile.SummaryText = blocks.Count > 0
            ? DocumentExtractionRules.ExtractiveSummary(sourceLines)
            : null;
        profile.SummaryMethod = profile.SummaryText is null ? null : "extractive-first-blocks-v1";

        await store.RemoveOpenRelationshipsAsync(orgId, documentId, run.RunId, ct);
        var relationships = await BuildRelationshipsAsync(profile, asset, run, candidates, ct);
        foreach (var relationship in relationships)
        {
            var exists = (await store.ListRelationshipsAsync(orgId, documentId, ct)).Any(r =>
                r.TargetKind == relationship.TargetKind && r.TargetId == relationship.TargetId
                && r.RelationshipType == relationship.RelationshipType);
            if (!exists) await store.AddRelationshipAsync(relationship, ct);
        }
        await ApplySupersessionAsync(profile, orgId, ct);

        var quality = await BuildQualityAsync(profile, asset, run, parsed, blocks.Count, truncated,
            candidates.Count + existing.Count,
            candidates.Any(c => c.FieldKey == DocumentMetadataField.DeclaredRevision)
                || existing.Any(c => c.FieldKey == DocumentMetadataField.DeclaredRevision), ct);
        await store.AddQualityChecksAsync(quality, ct);
        profile.QualityStatus = OverallQuality(profile.ProcessingState, quality);

        run.State = state;
        run.Stage = "completed";
        run.Method = parsed.Method;
        run.Engine = parsed.Engine;
        run.EngineVersion = parsed.EngineVersion;
        run.PageCount = parsed.PageCount;
        run.BlockCount = blocks.Count;
        run.CharCount = chars;
        run.ResultCode = state == DocumentRunState.Partial ? "partial" : "ok";
        run.CompletedAtUtc = clock.UtcNow;
        await store.UpdateRunAsync(run, ct);
        profile.ProcessingState = state == DocumentRunState.Partial
            ? DocumentProcessingState.Partial : DocumentProcessingState.Completed;
        profile.QualityStatus = OverallQuality(profile.ProcessingState, quality);
        await store.UpdateProfileAsync(profile, ct);
        await store.SaveChangesAsync(ct);

        await audit.WriteAsync(orgId, triggeredByMembershipId is null ? "system" : "membership",
            triggeredByMembershipId?.ToString() ?? "document-worker",
            "document.processed", "document", documentId.ToString(), "success",
            detail: $"run={run.RunId};method={parsed.Method};blocks={blocks.Count};chars={chars}"
                + $";state={state};truncated={(truncated ? "1" : "0")}", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private static void ApplyProfileMetadata(
        DocumentProfile profile, IReadOnlyList<DocumentMetadataCandidate> candidates,
        IReadOnlyList<SourceLine> lines)
    {
        string? First(string field) => candidates.FirstOrDefault(c => c.FieldKey == field)
            is { } c ? c.NormalizedValue ?? c.OriginalValue : null;

        // These are extracted convenience values; the candidate rows remain the provenance.
        profile.DeclaredRevision = First(DocumentMetadataField.DeclaredRevision) ?? profile.DeclaredRevision;
        profile.DocumentNumber = First(DocumentMetadataField.DocumentNumber) ?? profile.DocumentNumber;
        profile.ManufacturerName = First(DocumentMetadataField.ManufacturerName) ?? profile.ManufacturerName;
        profile.ProductName = First(DocumentMetadataField.ProductName) ?? profile.ProductName;
        var declaredLanguage = First(DocumentMetadataField.Language);
        if (declaredLanguage is not null)
        {
            profile.LanguageCode = declaredLanguage.Length > 16 ? declaredLanguage[..16] : declaredLanguage;
            profile.LanguageBasis = "declared-metadata";
        }
        else if (profile.LanguageBasis is null)
        {
            // A script heuristic is NOT a language detection result.
            profile.LanguageCode = null;
            profile.LanguageBasis = "unicode-script-heuristic:" +
                DocumentExtractionRules.ScriptHint(string.Join(" ", lines.Take(80).Select(l => l.Text)));
        }
    }

    private async Task<List<DocumentRelationship>> BuildRelationshipsAsync(
        DocumentProfile profile, DigitalAsset asset, DocumentProcessingRun run,
        IReadOnlyList<DocumentMetadataCandidate> candidates, CancellationToken ct)
    {
        var rows = new List<DocumentRelationship>();
        var now = clock.UtcNow;
        var targets = await store.ListExplicitTargetsAsync(profile.OrgId, asset.AssetId, ct);
        foreach (var caseId in targets.CaseIds.Distinct())
            rows.Add(NewRelationship(profile, run,
                DocumentRelationshipType.BelongsToCase, DocumentTargetKind.Case, caseId,
                $"Case {caseId.ToString()[..8]}", DocumentRelationshipConfidence.ExplicitDatabase,
                DocumentRelationshipStatus.Confirmed, "case-asset-link", null, null, now));
        if (targets.KnowledgeDocId is Guid docId)
            rows.Add(NewRelationship(profile, run,
                DocumentRelationshipType.IsKnowledgeRevision, DocumentTargetKind.KnowledgeDocument, docId,
                $"Knowledge document {docId.ToString()[..8]}",
                DocumentRelationshipConfidence.ExplicitDatabase,
                DocumentRelationshipStatus.Confirmed, "techdoc-revision-asset", null, null, now));
        foreach (var link in targets.KnowledgeLinks)
            rows.Add(NewRelationship(profile, run,
                link.TargetKind switch
                {
                    DocumentTargetKind.InventoryItem => DocumentRelationshipType.LinksInventoryItem,
                    DocumentTargetKind.Equipment => DocumentRelationshipType.LinksEquipment,
                    DocumentTargetKind.CatalogItem => DocumentRelationshipType.LinksCatalogItem,
                    _ => DocumentRelationshipType.LinksCatalogItem
                },
                link.TargetKind, link.TargetId, link.Label,
                DocumentRelationshipConfidence.ExplicitDatabase,
                DocumentRelationshipStatus.Confirmed, "techdoc-link", null, null, now));

        var manufacturerName = candidates.FirstOrDefault(c =>
            c.FieldKey == DocumentMetadataField.ManufacturerName);
        if (manufacturerName?.OriginalValue is { Length: > 0 } mName)
        {
            var match = await manufacturers.GetByNameAsync(profile.OrgId, mName, ct);
            if (match is not null)
                rows.Add(NewRelationship(profile, run,
                    DocumentRelationshipType.IssuedByManufacturer, DocumentTargetKind.Manufacturer,
                    match.ManufacturerId, match.Name,
                    DocumentRelationshipConfidence.ExactIdentifier,
                    DocumentRelationshipStatus.Proposed, "exact-manufacturer-name",
                    manufacturerName.SourceText, manufacturerName.PageNumber, now));
        }

        var productCode = candidates.FirstOrDefault(c =>
            c.FieldKey == DocumentMetadataField.ProductCode);
        var productName = candidates.FirstOrDefault(c =>
            c.FieldKey == DocumentMetadataField.ProductName);
        var productQuery = productCode?.OriginalValue ?? productName?.OriginalValue;
        if (!string.IsNullOrWhiteSpace(productQuery))
        {
            var matches = await products.SearchAsync(profile.OrgId, productQuery, null, 20, ct);
            var exact = matches.FirstOrDefault(p =>
                (!string.IsNullOrWhiteSpace(productCode?.OriginalValue)
                    && (string.Equals(p.ProductCode, productCode!.OriginalValue, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(p.CatalogNumber, productCode.OriginalValue, StringComparison.OrdinalIgnoreCase)))
                || (productCode is null && !string.IsNullOrWhiteSpace(productName?.OriginalValue)
                    && string.Equals(p.Name, productName.OriginalValue, StringComparison.OrdinalIgnoreCase)));
            if (exact is not null)
                rows.Add(NewRelationship(profile, run,
                    DocumentRelationshipType.DescribesProduct, DocumentTargetKind.Product,
                    exact.ProductId, $"{exact.Name} ({exact.ProductCode ?? exact.CatalogNumber ?? "no code"})",
                    DocumentRelationshipConfidence.ExactIdentifier,
                    DocumentRelationshipStatus.Proposed, "exact-product-code-or-name",
                    productCode?.SourceText ?? productName?.SourceText,
                    productCode?.PageNumber ?? productName?.PageNumber, now));
        }
        return rows;
    }

    private static DocumentRelationship NewRelationship(
        DocumentProfile profile, DocumentProcessingRun run, string type, string targetKind,
        Guid targetId, string label, string confidence, string status, string method,
        string? evidence, int? page, DateTimeOffset now) => new()
        {
            RelationshipId = Guid.NewGuid(),
            OrgId = profile.OrgId,
            DocumentId = profile.DocumentId,
            RelationshipType = type,
            TargetKind = targetKind,
            TargetId = targetId,
            TargetLabel = label.Length > 200 ? label[..200] : label,
            Confidence = confidence,
            Status = status,
            EvidenceText = evidence is { Length: > 500 } ? evidence[..500] : evidence,
            EvidencePage = page,
            Method = method,
            CreatedByRunId = run.RunId,
            CreatedAtUtc = now
        };

    private async Task ApplySupersessionAsync(
        DocumentProfile profile, Guid orgId, CancellationToken ct)
    {
        var successor = await assets.HasSuccessorAsync(orgId, profile.AssetId, ct);
        profile.IsSuperseded = successor;
        if (!successor)
        {
            profile.SupersededByDocumentId = null;
            return;
        }
        var chain = await assets.ListVersionChainAsync(orgId, profile.AssetId, ct);
        var next = chain.FirstOrDefault(a => a.SupersedesAssetId == profile.AssetId);
        if (next is not null)
            profile.SupersededByDocumentId =
                (await store.GetProfileByAssetAsync(orgId, next.AssetId, ct))?.DocumentId;
    }

    private async Task<List<DocumentQualityCheck>> BuildQualityAsync(
        DocumentProfile profile, DigitalAsset asset, DocumentProcessingRun run,
        ParsedDocument parsed, int blockCount, bool truncated, int metadataCandidateCount,
        bool hasDeclaredRevision, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var rows = new List<DocumentQualityCheck>();
        void Add(string key, string status, string? detail) => rows.Add(new DocumentQualityCheck
        {
            CheckId = Guid.NewGuid(),
            OrgId = profile.OrgId,
            DocumentId = profile.DocumentId,
            RunId = run.RunId,
            CheckKey = key,
            Status = status,
            Detail = detail is { Length: > 500 } ? detail[..500] : detail,
            CreatedAtUtc = now
        });

        Add(DocumentQualityCheckKey.HashRecorded, DocumentQualityStatus.Pass, asset.Sha256);
        Add(DocumentQualityCheckKey.NotEmpty, asset.SizeBytes > 0
            ? DocumentQualityStatus.Pass : DocumentQualityStatus.Error, $"{asset.SizeBytes} bytes");
        Add(DocumentQualityCheckKey.FileReadable, DocumentQualityStatus.Pass, "original opened by the file store");
        Add(DocumentQualityCheckKey.FormatSupported,
            parsed.State == ParsedDocumentState.Unsupported
                ? DocumentQualityStatus.NotSupported : DocumentQualityStatus.Pass, parsed.Method);
        Add(DocumentQualityCheckKey.TextAvailable, blockCount > 0
            ? DocumentQualityStatus.Pass : DocumentQualityStatus.Warning,
            blockCount == 0 ? "no text blocks extracted" : $"{blockCount} blocks");
        Add(DocumentQualityCheckKey.PageCountKnown, parsed.PageCount > 0
            ? DocumentQualityStatus.Pass : DocumentQualityStatus.NotAssessed, $"{parsed.PageCount} pages");
        var metadataCount = metadataCandidateCount;
        Add(DocumentQualityCheckKey.MetadataFound, metadataCount > 0
            ? DocumentQualityStatus.Pass : DocumentQualityStatus.Warning, $"{metadataCount} candidates");
        Add(DocumentQualityCheckKey.RevisionFound, hasDeclaredRevision
            ? DocumentQualityStatus.Pass : DocumentQualityStatus.NeedsReview,
            "a missing revision label is not inferred from upload time");
        var duplicates = await store.ListDuplicateHashDocumentIdsAsync(
            profile.OrgId, profile.DocumentId, asset.Sha256, ct);
        Add(DocumentQualityCheckKey.DuplicateCandidate, duplicates.Count > 0
            ? DocumentQualityStatus.Warning : DocumentQualityStatus.Pass,
            duplicates.Count > 0 ? $"exact content duplicate: {string.Join(", ", duplicates)}" : null);
        Add(DocumentQualityCheckKey.PartialExtraction, truncated || parsed.State == ParsedDocumentState.Partial
            ? DocumentQualityStatus.Warning : DocumentQualityStatus.Pass,
            truncated ? "evidence truncated by parser limits" : null);
        return rows;
    }

    private static string OverallQuality(
        DocumentProcessingState state, IReadOnlyList<DocumentQualityCheck> checks) => state switch
        {
            DocumentProcessingState.Failed => DocumentQualityStatus.Error,
            DocumentProcessingState.Unsupported => DocumentQualityStatus.NotSupported,
            DocumentProcessingState.Partial => DocumentQualityStatus.Warning,
            _ when checks.Any(c => c.Status == DocumentQualityStatus.Warning) => DocumentQualityStatus.Warning,
            _ when checks.Any(c => c.Status == DocumentQualityStatus.NeedsReview) => DocumentQualityStatus.NeedsReview,
            _ => DocumentQualityStatus.Pass
        };

    private async Task<Result> FailAsync(
        DocumentProfile profile, DocumentProcessingRun run, string category, string message,
        bool retryable, CancellationToken ct)
    {
        var now = clock.UtcNow;
        run.State = DocumentRunState.Failed;
        run.Stage = "failed";
        run.ErrorCategory = category;
        run.ErrorMessage = message.Length > 500 ? message[..500] : message;
        run.ResultCode = retryable ? "retryable-failure" : "permanent-failure";
        run.CompletedAtUtc = now;
        await store.UpdateRunAsync(run, ct);
        profile.ProcessingState = DocumentProcessingState.Failed;
        profile.FailureCategory = category;
        profile.FailureDetail = run.ErrorMessage;
        profile.QualityStatus = DocumentQualityStatus.Error;
        profile.ProcessedAtUtc = now;
        profile.UpdatedAtUtc = now;
        await store.UpdateProfileAsync(profile, ct);
        await store.SaveChangesAsync(ct);
        return Result.Fail(Errors.Unexpected(run.ErrorMessage));
    }

    private async Task<Result> UnsupportedAsync(
        DocumentProfile profile, DocumentProcessingRun run, ParsedDocument parsed, CancellationToken ct)
    {
        var now = clock.UtcNow;
        run.State = DocumentRunState.Unsupported;
        run.Stage = "unsupported";
        run.Method = parsed.Method;
        run.Engine = parsed.Engine;
        run.EngineVersion = parsed.EngineVersion;
        run.ErrorCategory = parsed.FailureCategory ?? "unsupported-format";
        run.ErrorMessage = parsed.FailureDetail ?? "This format cannot be processed.";
        run.ResultCode = "unsupported";
        run.CompletedAtUtc = now;
        await store.UpdateRunAsync(run, ct);
        profile.ProcessingState = DocumentProcessingState.Unsupported;
        profile.FailureCategory = run.ErrorCategory;
        profile.FailureDetail = run.ErrorMessage;
        profile.ExtractionMethod = parsed.Method;
        profile.QualityStatus = DocumentQualityStatus.NotSupported;
        profile.ProcessedAtUtc = now;
        profile.UpdatedAtUtc = now;
        // The original asset stays fully available under its existing authorization.
        await store.UpdateProfileAsync(profile, ct);
        var checks = new List<DocumentQualityCheck>
        {
            new()
            {
                CheckId = Guid.NewGuid(), OrgId = profile.OrgId, DocumentId = profile.DocumentId,
                RunId = run.RunId, CheckKey = DocumentQualityCheckKey.FormatSupported,
                Status = DocumentQualityStatus.NotSupported, Detail = parsed.Method,
                CreatedAtUtc = now
            }
        };
        await store.AddQualityChecksAsync(checks, ct);
        await store.SaveChangesAsync(ct);
        return Result.Ok();
    }
}
