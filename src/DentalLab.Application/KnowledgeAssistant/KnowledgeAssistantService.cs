// MP27: deterministic, permission-aware knowledge retrieval and evidence
// assembly over the existing MP24 document-intelligence corpus and the
// controlled technical-document registry. There is no embedding provider and
// no generative model in this deployment: answers are verbatim evidence
// excerpts with stable citations, and the status states explicitly when
// support is partial, unverified or absent.

using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using DentalLab.Application.Audit;
using DentalLab.Application.Documents;
using DentalLab.Application.Documents.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Documents;
using DentalLab.Domain.Files;
using DentalLab.Domain.Knowledge;

namespace DentalLab.Application.KnowledgeAssistant;

public sealed partial class KnowledgeAssistantService(
    IDocumentIntelligenceStore documentStore,
    IAssetStore assets,
    DocumentIntelligenceService documents,
    ITechDocStore techDocs,
    ITechDocRevisionStore techRevisions,
    ITechDocStepStore techSteps,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public const string Method = "keyword-blocks-v1";
    private const int MaxQueryChars = 500;
    private const int MaxTerms = 8;
    private const int EvidenceCap = 6;
    private const int SearchCap = 20;
    private const int RelatedCap = 6;
    private const int ExcerptChars = 620;

    [GeneratedRegex(@"[^\p{L}\p{N}\-_.°%]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonWord();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        // English command/connective words only. Identifiers are never removed
        // by substring; a token such as "zr-100" remains intact.
        "what", "which", "where", "when", "why", "how", "does", "do", "did",
        "the", "a", "an", "of", "for", "about", "say", "says", "said",
        "according", "document", "documents", "source", "sources", "manual",
        "please", "show", "find", "tell", "me", "in", "on", "is", "are",
        "was", "were", "to", "and", "or", "with", "from", "that", "this",
        // Persian command words.
        "چه", "چی", "کدام", "کجا", "چگونه", "آیا", "در", "از", "به", "با",
        "که", "این", "آن", "سند", "مدرک", "مستند", "بگو", "نشان", "پیدا",
        // Arabic command words.
        "ما", "ماذا", "أين", "كيف", "هل", "في", "من", "إلى", "مع", "هذا",
        "هذه", "وثيقة", "مستند", "أظهر", "ابحث",
        // German command words.
        "was", "welche", "wo", "wie", "sagt", "dokument", "unterlagen",
        "bitte", "zeige", "suche", "der", "die", "das", "und", "oder", "mit",
        "von", "für", "ist", "sind",
    };

    /// <summary>Bounded, locale-neutral query tokenization used by retrieval
    /// and covered by unit tests. Order is preserved for deterministic output.</summary>
    public static IReadOnlyList<string> ExtractTerms(string? query)
    {
        var normalized = Spaces().Replace((query ?? string.Empty).Trim(), " ");
        if (normalized.Length == 0) return [];
        var terms = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in NonWord().Split(normalized.ToLowerInvariant()))
        {
            var term = raw.Trim('-', '_', '.');
            if (term.Length is < 2 or > 40) continue;
            if (StopWords.Contains(term)) continue;
            if (!seen.Add(term)) continue;
            terms.Add(term);
            if (terms.Count == MaxTerms) break;
        }
        return terms;
    }

    public static string CitationForDocument(Guid documentId, Guid? blockId = null) =>
        blockId.HasValue ? $"doc:{documentId:N}:{blockId.Value:N}" : $"doc:{documentId:N}";

    public static string CitationForTechDoc(Guid docId, Guid revisionId, Guid? stepId = null) =>
        stepId.HasValue
            ? $"tdoc:{docId:N}:{revisionId:N}:{stepId.Value:N}"
            : $"tdoc:{docId:N}:{revisionId:N}";

    // ---------- public use cases ----------

    public Result<KnowledgeAssistantCapability> GetCapability(MembershipContext ctx)
    {
        if (!ctx.Has("knowledge.read")) return Result<KnowledgeAssistantCapability>.Fail(Errors.Forbidden());
        return Result<KnowledgeAssistantCapability>.Ok(new KnowledgeAssistantCapability(
            "local-deterministic", Method, GenerativeModel: false, NetworkAccess: false,
            SemanticSearch: false,
            [
                KnowledgeLimitation.KeywordOnly, KnowledgeLimitation.NoSemantic,
                KnowledgeLimitation.NoGenerative, KnowledgeLimitation.NoClaimEntailment,
                KnowledgeLimitation.SnippetsNeedDownload
            ]));
    }

    public async Task<Result<KnowledgeSearchResponse>> SearchAsync(
        MembershipContext ctx, KnowledgeSearchRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<KnowledgeSearchResponse>.Fail(Errors.Forbidden());
        var invalid = ValidateRequest(request.Query, request.SourceKind);
        if (invalid is not null) return Result<KnowledgeSearchResponse>.Fail(invalid);
        var started = Stopwatch.GetTimestamp();
        var terms = ExtractTerms(request.Query);
        if (terms.Count == 0)
            return Result<KnowledgeSearchResponse>.Fail(Errors.Validation(
                "The question needs at least one searchable term."));

        var collection = await CollectAsync(ctx, request.Query, terms,
            request.SourceKind, request.VerifiedOnly, request.ManufacturerId, request.ProductId, ct);
        var grouped = collection.Candidates
            .GroupBy(c => c.SourceKind + ":" + c.SourceId, StringComparer.Ordinal)
            .Select(g => g.OrderByDescending(c => c.MatchedTerms)
                .ThenByDescending(c => c.ExactPhrase)
                .ThenByDescending(c => c.Verified)
                .ThenByDescending(c => c.TitleMatch)
                .First())
            .OrderByDescending(c => c.MatchedTerms)
            .ThenByDescending(c => c.ExactPhrase)
            .ThenByDescending(c => c.Verified)
            .ThenByDescending(c => c.TitleMatch)
            .ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var total = grouped.Count;
        var hits = grouped
            .Take(SearchCap)
            .Select(c => ToHit(c, collection.CanReadContent))
            .ToList();

        var limitations = collection.Limitations.ToList();
        limitations.Add(KnowledgeLimitation.KeywordOnly);
        limitations.Add(KnowledgeLimitation.NoSemantic);
        if (collection.CanReadContent is false)
            limitations.Add(KnowledgeLimitation.SnippetsNeedDownload);
        if (total > SearchCap)
            limitations.Add(KnowledgeLimitation.ResultCap);

        await RecordAsync(ctx, "knowledge.assistant.search", "success",
            $"terms={terms.Count};hits={hits.Count};verifiedOnly={request.VerifiedOnly}", started, ct);
        return Result<KnowledgeSearchResponse>.Ok(new KnowledgeSearchResponse(
            hits, total, Method, limitations.Distinct().ToList()));
    }

    public async Task<Result<KnowledgeAnswer>> AskAsync(
        MembershipContext ctx, KnowledgeAskRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<KnowledgeAnswer>.Fail(Errors.Forbidden());
        var invalid = ValidateRequest(request.Query, request.SourceKind);
        if (invalid is not null) return Result<KnowledgeAnswer>.Fail(invalid);
        var started = Stopwatch.GetTimestamp();
        var terms = ExtractTerms(request.Query);
        if (terms.Count == 0)
            return Result<KnowledgeAnswer>.Fail(Errors.Validation(
                "The question needs at least one searchable term."));

        var collection = await CollectAsync(ctx, request.Query, terms,
            request.SourceKind, request.VerifiedOnly, request.ManufacturerId, request.ProductId, ct);
        var ranked = collection.EvidenceCandidates
            .OrderByDescending(c => c.MatchedTerms)
            .ThenByDescending(c => c.ExactPhrase)
            .ThenByDescending(c => c.Verified)
            .ThenByDescending(c => c.TitleMatch)
            .ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase)
            .Take(EvidenceCap)
            .ToList();
        var canReadContent = ctx.Has("assets.download");
        var evidence = ranked
            .Where(c => canReadContent || c.SourceKind == KnowledgeSourceKind.ControlledDocument)
            .Select(c => ToEvidence(c, canReadContent || c.SourceKind == KnowledgeSourceKind.ControlledDocument))
            .ToList();

        var status = ResolveStatus(evidence, collection, canReadContent);
        var limitations = BuildAnswerLimitations(collection, evidence);
        var conflicts = DetectConflicts(evidence, ranked);
        // If the caller did not filter, derive related-source scope from the
        // strongest document's explicit catalog links only (never from text).
        var relatedManufacturerId = request.ManufacturerId;
        var relatedProductId = request.ProductId;
        if (relatedManufacturerId is null && relatedProductId is null)
        {
            var seed = ranked.FirstOrDefault(c => c.DocumentId.HasValue);
            if (seed?.DocumentId is Guid seedId)
            {
                var seedProfile = await documentStore.GetProfileAsync(ctx.OrgId, seedId, ct);
                relatedManufacturerId = seedProfile?.ManufacturerId;
                relatedProductId = seedProfile?.ProductId;
            }
        }
        var related = await RelatedAsync(ctx, evidence,
            relatedManufacturerId, relatedProductId, ct);

        await RecordAsync(ctx, "knowledge.assistant.asked", "success",
            $"terms={terms.Count};status={status};evidence={evidence.Count};conflicts={conflicts.Count}", started, ct);
        return Result<KnowledgeAnswer>.Ok(new KnowledgeAnswer(
            status, request.Query, evidence, conflicts, related, limitations,
            Method, Generative: false, EvidenceCap, clock.UtcNow));
    }

    public async Task<Result<KnowledgeCitation>> ResolveCitationAsync(
        MembershipContext ctx, string citationId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<KnowledgeCitation>.Fail(Errors.Forbidden());
        if (string.IsNullOrWhiteSpace(citationId) || citationId.Length > 160)
            return Result<KnowledgeCitation>.Fail(Errors.Validation("A valid citation id is required."));
        var parts = citationId.Split(':');
        if (parts.Length is < 2 or > 4)
            return Result<KnowledgeCitation>.Fail(Errors.Validation("A valid citation id is required."));

        if (parts[0] == "doc")
        {
            if (!ctx.Has("assets.read"))
                return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "source-access-denied"));
            if (!Guid.TryParseExact(parts[1], "N", out var documentId))
                return Result<KnowledgeCitation>.Fail(Errors.Validation("A valid citation id is required."));
            Guid? blockId = null;
            if (parts.Length == 3)
            {
                if (!Guid.TryParseExact(parts[2], "N", out var parsedBlock))
                    return Result<KnowledgeCitation>.Fail(Errors.Validation("A valid citation id is required."));
                blockId = parsedBlock;
            }
            var profile = await documentStore.GetProfileAsync(ctx.OrgId, documentId, ct);
            if (profile is null) return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "source-not-found"));
            var asset = await assets.GetAsync(profile.AssetId, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "source-not-found"));
            DocumentTextBlock? block = null;
            if (blockId.HasValue)
            {
                block = await documentStore.GetBlockAsync(ctx.OrgId, blockId.Value, ct);
                if (block is null || block.DocumentId != documentId || block.RunId != profile.CurrentRunId)
                    return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "fragment-not-found"));
            }
            var canRead = ctx.Has("assets.download");
            var evidence = FromDocument(profile, block,
                block?.Text ?? profile.Title, CitationForDocument(documentId, blockId), canRead);
            if (!canRead) evidence = evidence with { Excerpt = string.Empty };
            return Result<KnowledgeCitation>.Ok(new KnowledgeCitation(citationId, true, null, evidence));
        }

        if (parts[0] == "tdoc")
        {
            if (!Guid.TryParseExact(parts[1], "N", out var docId)
                || !Guid.TryParseExact(parts[2], "N", out var revisionId))
                return Result<KnowledgeCitation>.Fail(Errors.Validation("A valid citation id is required."));
            Guid? stepId = null;
            if (parts.Length == 4)
            {
                if (!Guid.TryParseExact(parts[3], "N", out var parsedStep))
                    return Result<KnowledgeCitation>.Fail(Errors.Validation("A valid citation id is required."));
                stepId = parsedStep;
            }
            var doc = await techDocs.GetAsync(docId, ct);
            if (doc is null || doc.OrgId != ctx.OrgId) return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "source-not-found"));
            if (!CanSeeRestricted(ctx, doc)) return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "source-access-denied"));
            if (!IsPrivileged(ctx) && doc.Status != TechDocStatus.Released) return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "source-not-found"));
            var revision = await techRevisions.GetAsync(revisionId, ct);
            if (revision is null || revision.OrgId != ctx.OrgId || revision.DocId != docId)
                return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "revision-not-found"));
            TechDocStep? step = null;
            if (stepId.HasValue)
            {
                var steps = await techSteps.ListForRevisionAsync(ctx.OrgId, revisionId, ct);
                step = steps.FirstOrDefault(s => s.StepId == stepId.Value);
                if (step is null) return Result<KnowledgeCitation>.Ok(Unavailable(citationId, "fragment-not-found"));
            }
            var evidence = FromTechDoc(doc, revision, step,
                step is null ? doc.Title : step.Text,
                CitationForTechDoc(docId, revisionId, stepId), true);
            return Result<KnowledgeCitation>.Ok(new KnowledgeCitation(citationId, true, null, evidence));
        }

        return Result<KnowledgeCitation>.Fail(Errors.Validation("A valid citation id is required."));
    }

    public async Task<Result<DocumentComparisonResult>> CompareAsync(
        MembershipContext ctx, KnowledgeCompareRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read"))
            return Result<DocumentComparisonResult>.Fail(Errors.Forbidden());
        if (!ctx.Has("assets.read") || !ctx.Has("assets.download"))
            return Result<DocumentComparisonResult>.Fail(Errors.Forbidden());
        if (request.LeftDocumentId == Guid.Empty || request.RightDocumentId == Guid.Empty)
            return Result<DocumentComparisonResult>.Fail(Errors.Validation("Choose two different documents."));
        return await documents.CompareAsync(ctx, request.LeftDocumentId, request.RightDocumentId, ct);
    }

    // ---------- retrieval ----------

    private async Task<RetrievalCollection> CollectAsync(
        MembershipContext ctx, string query, IReadOnlyList<string> terms,
        string? sourceKind, bool verifiedOnly, Guid? manufacturerId, Guid? productId,
        CancellationToken ct)
    {
        var limitations = new List<string>();
        var canReadDocs = ctx.Has("assets.read");
        var canReadContent = canReadDocs && ctx.Has("assets.download");
        var wantDocs = sourceKind != KnowledgeSourceKind.ControlledDocument && canReadDocs;
        var wantTech = sourceKind != KnowledgeSourceKind.Document;
        var exact = Spaces().Replace(query.Trim().ToLowerInvariant(), " ");
        var candidates = new Dictionary<string, Candidate>(StringComparer.Ordinal);
        var evidence = new Dictionary<string, Candidate>(StringComparer.Ordinal);
        var documentCandidateCount = 0;

        if (wantDocs && canReadContent)
        {
            foreach (var term in terms)
            {
                var rows = await documentStore.SearchBlocksAsync(new DocumentBlockSearchQuery(
                    ctx.OrgId, term, manufacturerId, productId, verifiedOnly, 120), ct);
                foreach (var row in rows)
                {
                    var text = row.Block.Text;
                    var title = row.Profile.Title;
                    var matched = terms.Count(t =>
                        text.Contains(t, StringComparison.OrdinalIgnoreCase)
                        || title.Contains(t, StringComparison.OrdinalIgnoreCase));
                    var phrase = text.Contains(exact, StringComparison.OrdinalIgnoreCase)
                        || title.Contains(exact, StringComparison.OrdinalIgnoreCase);
                    var citation = CitationForDocument(row.Profile.DocumentId, row.Block.BlockId);
                    var candidate = BuildDocumentCandidate(ctx, row.Profile, row.Block, citation,
                        matched, phrase, row.TitleMatch);
                    candidates[citation] = candidate;
                    evidence[citation] = candidate;
                }
            }
            documentCandidateCount = candidates.Values
                .Where(c => c.SourceKind == KnowledgeSourceKind.Document)
                .Select(c => c.SourceId).Distinct().Count();
        }
        else if (wantDocs)
        {
            foreach (var term in terms)
            {
                var page = await documents.SearchAsync(ctx, term, null, null,
                    verifiedOnly ? "HumanVerified" : null, null, manufacturerId, productId, 1, 20, ct);
                if (page.IsFailure) continue;
                foreach (var row in page.Value.Items)
                {
                    var d = row.Document;
                    var citation = CitationForDocument(d.DocumentId);
                    var matched = terms.Count(t =>
                        d.Title.Contains(t, StringComparison.OrdinalIgnoreCase)
                        || (d.ManufacturerName?.Contains(t, StringComparison.OrdinalIgnoreCase) ?? false)
                        || (d.ProductName?.Contains(t, StringComparison.OrdinalIgnoreCase) ?? false));
                    var candidate = BuildDocumentMetaCandidate(ctx, d, citation, matched, exact, row.Snippet);
                    candidates[citation] = candidate;
                    evidence[citation] = candidate;
                }
            }
            documentCandidateCount = candidates.Values
                .Where(c => c.SourceKind == KnowledgeSourceKind.Document)
                .Select(c => c.SourceId).Distinct().Count();
            limitations.Add(KnowledgeLimitation.SnippetsNeedDownload);
        }

        if (wantTech)
        {
            if (manufacturerId.HasValue || productId.HasValue)
                limitations.Add(KnowledgeLimitation.TechDocManufacturerFilter);
            var revisions = new Dictionary<Guid, TechDocRevision>();
            var docs = new Dictionary<Guid, TechDocument>();
            foreach (var term in terms)
            {
                var steps = await techSteps.SearchAsync(ctx.OrgId, term, 100, ct);
                foreach (var step in steps)
                {
                    if (!revisions.TryGetValue(step.RevisionId, out var revision))
                    {
                        revision = await techRevisions.GetAsync(step.RevisionId, ct);
                        if (revision is not null) revisions[step.RevisionId] = revision;
                    }
                    if (revision is null || revision.OrgId != ctx.OrgId) continue;
                    if (!docs.TryGetValue(revision.DocId, out var doc))
                    {
                        doc = await techDocs.GetAsync(revision.DocId, ct);
                        if (doc is not null) docs[revision.DocId] = doc;
                    }
                    if (doc is null || doc.OrgId != ctx.OrgId) continue;
                    if (!CanSeeRestricted(ctx, doc)) continue;
                    if (!IsPrivileged(ctx) && doc.Status != TechDocStatus.Released) continue;
                    if (doc.CurrentRevisionId != revision.RevisionId) continue;
                    var verified = IsTechVerified(doc, revision);
                    if (verifiedOnly && !verified) continue;
                    var matched = terms.Count(t =>
                        step.Text.Contains(t, StringComparison.OrdinalIgnoreCase)
                        || doc.Title.Contains(t, StringComparison.OrdinalIgnoreCase));
                    var phrase = step.Text.Contains(exact, StringComparison.OrdinalIgnoreCase)
                        || doc.Title.Contains(exact, StringComparison.OrdinalIgnoreCase);
                    var titleMatch = doc.Title.Contains(term, StringComparison.OrdinalIgnoreCase);
                    var citation = CitationForTechDoc(doc.DocId, revision.RevisionId, step.StepId);
                    var candidate = BuildTechCandidate(ctx, doc, revision, step, citation,
                        matched, phrase, titleMatch);
                    candidates[citation] = candidate;
                    evidence[citation] = candidate;
                }

                var titleRows = await techDocs.SearchAsync(
                    ctx.OrgId, term, null, null, null, 30, ct);
                foreach (var doc in titleRows.Where(d => CanSeeRestricted(ctx, d) && (IsPrivileged(ctx) || d.Status == TechDocStatus.Released)))
                {
                    if (doc.CurrentRevisionId is null) continue;
                    if (!revisions.TryGetValue(doc.CurrentRevisionId.Value, out var revision))
                    {
                        revision = await techRevisions.GetAsync(doc.CurrentRevisionId.Value, ct);
                        if (revision is not null) revisions[revision.RevisionId] = revision;
                    }
                    if (revision is null || revision.OrgId != ctx.OrgId) continue;
                    var verified = IsTechVerified(doc, revision);
                    if (verifiedOnly && !verified) continue;
                    var citation = CitationForTechDoc(doc.DocId, revision.RevisionId);
                    if (candidates.ContainsKey(citation)) continue;
                    var matched = terms.Count(t => doc.Title.Contains(t, StringComparison.OrdinalIgnoreCase));
                    var candidate = BuildTechCandidate(ctx, doc, revision, null, citation,
                        matched, doc.Title.Contains(exact, StringComparison.OrdinalIgnoreCase), true);
                    candidates[citation] = candidate;
                    evidence[citation] = candidate;
                }
            }
        }

        if (!canReadDocs)
            limitations.Add("document-sources-require-assets-read");
        if (wantDocs && documentCandidateCount == 0)
            limitations.Add("no-document-content-matched");
        return new RetrievalCollection(candidates.Values.ToList(), evidence.Values.ToList(),
            limitations, canReadContent, documentCandidateCount);
    }

    private static Candidate BuildDocumentCandidate(
        MembershipContext ctx, DocumentProfile p, DocumentTextBlock? b, string citation,
        int matched, bool phrase, bool titleMatch)
    {
        var verification = p.VerificationState.ToString();
        var verified = p.VerificationState == DocumentVerificationState.HumanVerified && !p.IsSuperseded;
        var warnings = new List<string>();
        if (p.IsSuperseded) warnings.Add(KnowledgeLimitation.SupersededSource);
        if (p.VerificationState != DocumentVerificationState.HumanVerified)
            warnings.Add(KnowledgeLimitation.UnverifiedSource);
        if (p.ProcessingState == DocumentProcessingState.Partial)
            warnings.Add(KnowledgeLimitation.PartialExtraction);
        return new Candidate(
            KnowledgeSourceKind.Document, p.DocumentId.ToString(), p.DocumentId, b, null,
            p.Title, p.ManufacturerName, p.ProductName, p.DocumentNumber, p.DeclaredRevision,
            p.ProcessingState.ToString(), verification, verified, p.IsSuperseded,
            b?.SectionTitle, b?.PageNumber == 0 ? null : b?.PageNumber, b?.Kind,
            b?.Text ?? p.Title, $"/org/{ctx.OrgId}/documents/{p.DocumentId}", citation,
            p.ContentHash, matched, phrase, titleMatch, warnings);
    }

    private static Candidate BuildDocumentMetaCandidate(
        MembershipContext ctx, DocumentRow d, string citation, int matched, string exact, string? excerpt)
    {
        var verified = d.VerificationState == "HumanVerified" && !d.IsSuperseded;
        var warnings = new List<string>();
        if (d.IsSuperseded) warnings.Add(KnowledgeLimitation.SupersededSource);
        if (d.VerificationState != "HumanVerified") warnings.Add(KnowledgeLimitation.UnverifiedSource);
        if (d.ProcessingState == "Partial") warnings.Add(KnowledgeLimitation.PartialExtraction);
        return new Candidate(
            KnowledgeSourceKind.Document, d.DocumentId.ToString(), d.DocumentId, null, null,
            d.Title, d.ManufacturerName, d.ProductName, d.DocumentNumber, d.DeclaredRevision,
            d.ProcessingState, d.VerificationState, verified, d.IsSuperseded,
            null, null, null, excerpt ?? string.Empty,
            $"/org/{ctx.OrgId}/documents/{d.DocumentId}", citation,
            string.Empty, matched, d.Title.Contains(exact, StringComparison.OrdinalIgnoreCase),
            false, warnings);
    }

    private static Candidate BuildTechCandidate(
        MembershipContext ctx, TechDocument doc, TechDocRevision revision, TechDocStep? step,
        string citation, int matched, bool phrase, bool titleMatch)
    {
        var verified = IsTechVerified(doc, revision);
        var superseded = doc.Status == TechDocStatus.Superseded;
        var warnings = new List<string>();
        if (superseded) warnings.Add(KnowledgeLimitation.SupersededSource);
        if (!verified) warnings.Add(KnowledgeLimitation.UnverifiedSource);
        return new Candidate(
            KnowledgeSourceKind.ControlledDocument, doc.DocId.ToString(), null, null, null,
            doc.Title, null, null, null, revision.RevisionNumber.ToString(),
            null, revision.Verification.ToString(), verified, superseded,
            step is null ? null : $"Step {step.Position}", null, step is null ? null : "step",
            step?.Text ?? doc.Title,
            $"/org/{ctx.OrgId}/knowledge?doc={doc.DocId}", citation,
            revision.RevisionId.ToString("N"), matched, phrase, titleMatch, warnings,
            doc.DocId, revision.RevisionId, step?.StepId);
    }

    private static bool IsTechVerified(TechDocument doc, TechDocRevision revision) =>
        revision.Verification == DocVerification.Verified
        && doc.Status == TechDocStatus.Released;

    private static bool IsPrivileged(MembershipContext ctx) =>
        ctx.Has("knowledge.manage") || ctx.Has("knowledge.verify") || ctx.Has("knowledge.approve");

    private static bool CanSeeRestricted(MembershipContext ctx, TechDocument doc) =>
        doc.Access != TechDocAccess.Restricted
        || ctx.Has("knowledge.manage") || ctx.Has("knowledge.verify") || ctx.Has("knowledge.approve");

    // ---------- mapping ----------

    private static KnowledgeSearchHit ToHit(Candidate c, bool canReadContent)
    {
        var excerpt = canReadContent || c.SourceKind == KnowledgeSourceKind.ControlledDocument
            ? Trim(c.Excerpt) : null;
        return new KnowledgeSearchHit(
            c.SourceKind, c.SourceId, c.Title, c.ManufacturerName, c.ProductName,
            c.DocumentNumber, c.DeclaredRevision, c.ProcessingState, c.VerificationState,
            c.Verified, c.Superseded, c.SectionTitle, c.PageNumber,
            c.MatchedTerms > 1 ? "multi-term" : c.TitleMatch ? "title" : "content",
            excerpt, c.CitationId, c.Route, null, c.Warnings);
    }

    private static KnowledgeEvidence ToEvidence(Candidate c, bool excerptAvailable)
    {
        var excerpt = excerptAvailable ? Trim(c.Excerpt) : string.Empty;
        return new KnowledgeEvidence(
            c.CitationId, c.SourceKind, c.SourceId, c.Title, c.ManufacturerName, c.ProductName,
            c.DocumentNumber, c.DeclaredRevision, c.ProcessingState, c.VerificationState,
            c.Verified, c.Superseded, c.SectionTitle, c.PageNumber, c.ChunkKind,
            excerpt, c.Route, null, c.Warnings);
    }

    private static KnowledgeEvidence FromDocument(
        DocumentProfile p, DocumentTextBlock? b, string excerpt, string citation, bool canRead) =>
        new(citation, KnowledgeSourceKind.Document, p.DocumentId.ToString(), p.Title,
            p.ManufacturerName, p.ProductName, p.DocumentNumber, p.DeclaredRevision,
            p.ProcessingState.ToString(), p.VerificationState.ToString(),
            p.VerificationState == DocumentVerificationState.HumanVerified && !p.IsSuperseded,
            p.IsSuperseded, b?.SectionTitle, b?.PageNumber == 0 ? null : b?.PageNumber,
            b?.Kind, canRead ? Trim(excerpt) : string.Empty,
            $"/org/{p.OrgId}/documents/{p.DocumentId}", null,
            p.VerificationState == DocumentVerificationState.HumanVerified
                ? [] : [KnowledgeLimitation.UnverifiedSource]);

    private static KnowledgeEvidence FromTechDoc(
        TechDocument doc, TechDocRevision revision, TechDocStep? step, string excerpt,
        string citation, bool canRead) =>
        new(citation, KnowledgeSourceKind.ControlledDocument, doc.DocId.ToString(),
            doc.Title, null, null, null, revision.RevisionNumber.ToString(),
            null, revision.Verification.ToString(),
            IsTechVerified(doc, revision), doc.Status == TechDocStatus.Superseded,
            step is null ? null : $"Step {step.Position}", null, step is null ? null : "step",
            canRead ? Trim(excerpt) : string.Empty,
            $"/org/{doc.OrgId}/knowledge?doc={doc.DocId}", null,
            IsTechVerified(doc, revision) ? [] : [KnowledgeLimitation.UnverifiedSource]);

    private static KnowledgeCitation Unavailable(string citationId, string reason) =>
        new(citationId, false, reason, null);

    // ---------- answer semantics ----------

    private static string ResolveStatus(
        IReadOnlyList<KnowledgeEvidence> evidence, RetrievalCollection collection, bool canReadContent)
    {
        if (evidence.Count == 0)
        {
            if (!canReadContent && collection.DocumentCandidateCount > 0)
                return KnowledgeAnswerStatus.ContentPermissionRequired;
            return collection.EvidenceCandidates.Count > 0
                && collection.EvidenceCandidates.All(c => !c.Verified || c.Superseded)
                ? KnowledgeAnswerStatus.UnverifiedOnly
                : KnowledgeAnswerStatus.Insufficient;
        }
        var approved = evidence.Count(e => e.Verified && !e.Superseded);
        if (approved == 0) return KnowledgeAnswerStatus.UnverifiedOnly;
        var imperfect = evidence.Any(e => !e.Verified || e.Superseded
            || e.Warnings.Contains(KnowledgeLimitation.PartialExtraction));
        return imperfect ? KnowledgeAnswerStatus.Partial : KnowledgeAnswerStatus.Grounded;
    }

    private static List<string> BuildAnswerLimitations(
        RetrievalCollection collection, IReadOnlyList<KnowledgeEvidence> evidence)
    {
        var limitations = collection.Limitations.ToList();
        limitations.Add(KnowledgeLimitation.KeywordOnly);
        limitations.Add(KnowledgeLimitation.NoSemantic);
        limitations.Add(KnowledgeLimitation.NoGenerative);
        limitations.Add(KnowledgeLimitation.NoClaimEntailment);
        if (evidence.Any(e => e.Superseded)) limitations.Add(KnowledgeLimitation.HistoricalSource);
        if (evidence.Any(e => e.Warnings.Contains(KnowledgeLimitation.PartialExtraction)))
            limitations.Add(KnowledgeLimitation.PartialExtraction);
        if (evidence.Any(e => e.PageNumber is null && e.SourceKind == KnowledgeSourceKind.Document))
            limitations.Add(KnowledgeLimitation.NoPageMetadata);
        return limitations.Distinct().ToList();
    }

    private static List<KnowledgeConflict> DetectConflicts(
        IReadOnlyList<KnowledgeEvidence> evidence, IReadOnlyList<Candidate> ranked)
    {
        var conflicts = new List<KnowledgeConflict>();
        var hashByCitation = ranked.ToDictionary(c => c.CitationId, c => c.ContentFingerprint,
            StringComparer.Ordinal);
        var numbered = evidence
            .Where(e => !string.IsNullOrWhiteSpace(e.DocumentNumber))
            .GroupBy(e => e.DocumentNumber!.Trim().ToUpperInvariant(), StringComparer.Ordinal);
        foreach (var group in numbered)
        {
            var rows = group.ToList();
            if (rows.Count < 2) continue;
            var revisions = rows.Select(e => e.DeclaredRevision?.Trim().ToUpperInvariant())
                .Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
            if (revisions.Count > 1)
            {
                conflicts.Add(new KnowledgeConflict(
                    "declared-revision-difference",
                    $"The same document number appears with revisions {string.Join(", ", revisions)}. "
                    + "This is a source/revision difference, not proof of a technical change.",
                    rows.Select(e => e.CitationId).ToList()));
            }
            var sameRevision = rows.Where(e => !string.IsNullOrWhiteSpace(e.DeclaredRevision))
                .GroupBy(e => e.DeclaredRevision!.Trim().ToUpperInvariant(), StringComparer.Ordinal)
                .Where(g => g.Select(e => hashByCitation.GetValueOrDefault(e.CitationId, string.Empty))
                    .Where(h => h.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                .SelectMany(g => g.Select(e => e.CitationId)).Distinct().ToList();
            if (sameRevision.Count > 1)
            {
                conflicts.Add(new KnowledgeConflict(
                    "same-revision-different-content",
                    "The same declared revision is associated with different source content. "
                    + "Verify which document governs before acting.",
                    sameRevision));
            }
        }
        var verified = evidence.Where(e => e.Verified).Select(e => e.CitationId).ToList();
        var unverified = evidence.Where(e => !e.Verified).Select(e => e.CitationId).ToList();
        if (verified.Count > 0 && unverified.Count > 0)
        {
            conflicts.Add(new KnowledgeConflict(
                "mixed-verification",
                "Verified and unverified evidence both match this question. Unverified excerpts "
                + "are not approved technical guidance.",
                unverified));
        }
        return conflicts;
    }

    private async Task<List<KnowledgeRelatedSource>> RelatedAsync(
        MembershipContext ctx, IReadOnlyList<KnowledgeEvidence> evidence,
        Guid? manufacturerId, Guid? productId, CancellationToken ct)
    {
        if (evidence.Count == 0 || (!manufacturerId.HasValue && !productId.HasValue))
            return [];
        var known = evidence.Select(e => e.SourceId).ToHashSet(StringComparer.Ordinal);
        var page = await documentStore.ListProfilesAsync(new DocumentQuery(
            ctx.OrgId, null, null, null, null, null, null, manufacturerId, productId, null,
            null, null, "createdAtUtc", true, 1, RelatedCap + known.Count), ct);
        return page.Items
            .Where(p => !known.Contains(p.DocumentId.ToString()))
            .Where(p => p.VerificationState == DocumentVerificationState.HumanVerified && !p.IsSuperseded)
            .Take(RelatedCap)
            .Select(p => new KnowledgeRelatedSource(
                KnowledgeSourceKind.Document, p.DocumentId.ToString(), p.Title,
                productId.HasValue ? "same-product" : "same-manufacturer",
                p.DeclaredRevision,
                p.VerificationState == DocumentVerificationState.HumanVerified && !p.IsSuperseded,
                p.IsSuperseded, $"/org/{ctx.OrgId}/documents/{p.DocumentId}"))
            .ToList();
    }

    // ---------- helpers ----------

    private static Error? ValidateRequest(string? query, string? sourceKind)
    {
        var q = (query ?? string.Empty).Trim();
        if (q.Length is < 2 or > MaxQueryChars)
            return Errors.Validation($"A question of 2-{MaxQueryChars} characters is required.");
        if (!string.IsNullOrWhiteSpace(sourceKind)
            && sourceKind is not (KnowledgeSourceKind.All
                or KnowledgeSourceKind.Document or KnowledgeSourceKind.ControlledDocument))
            return Errors.Validation("Source kind must be all, document or controlled-document.");
        return null;
    }

    private static string Trim(string value)
    {
        var clean = Spaces().Replace(value ?? string.Empty, " ").Trim();
        return clean.Length <= ExcerptChars ? clean : clean[..ExcerptChars] + "…";
    }

    private async Task RecordAsync(
        MembershipContext ctx, string action, string outcome, string detail,
        long started, CancellationToken ct)
    {
        var elapsed = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            action, "knowledge-assistant", ctx.OrgId.ToString(), outcome,
            detail: $"{detail};durationMs={elapsed}", ct: ct);
        await uow.SaveChangesAsync(ct);
    }

    private sealed record Candidate(
        string SourceKind, string SourceId, Guid? DocumentId, DocumentTextBlock? Block,
        string? TechDocRevision, string Title, string? ManufacturerName, string? ProductName,
        string? DocumentNumber, string? DeclaredRevision, string? ProcessingState,
        string VerificationState, bool Verified, bool Superseded, string? SectionTitle,
        int? PageNumber, string? ChunkKind, string Excerpt, string Route, string CitationId,
        string ContentFingerprint, int MatchedTerms, bool ExactPhrase, bool TitleMatch,
        IReadOnlyList<string> Warnings,
        Guid? TechDocId = null, Guid? TechRevisionId = null, Guid? TechStepId = null);

    private sealed record RetrievalCollection(
        IReadOnlyList<Candidate> Candidates,
        IReadOnlyList<Candidate> EvidenceCandidates,
        IReadOnlyList<string> Limitations,
        bool CanReadContent,
        int DocumentCandidateCount);
}
