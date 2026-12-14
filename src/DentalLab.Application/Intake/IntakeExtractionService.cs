// MP22: deterministic document inspection. Only plain-text prescriptions are
// parsed; PDF/images are stored and explicitly marked as not text-extracted
// (no OCR, no LLM). Every candidate keeps its source line and original value.

using System.Globalization;
using System.Text;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Intake.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Intake;

namespace DentalLab.Application.Intake;

public sealed class IntakeExtractionService(
    CaseService cases,
    DigitalAssetService files,
    ICaseIntakeStore store,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private const int MaxTextChars = 40_000;
    private const int MaxLines = 200;

    public async Task<Result> AnalyzeAsync(
        MembershipContext ctx, Guid caseId, bool reprocess, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update") || !ctx.Has("assets.read"))
            return Result.Fail(Errors.Forbidden());
        var caseResult = await cases.GetAsync(ctx, caseId, ct);
        if (caseResult.IsFailure) return Result.Fail(caseResult.Error!);
        var kase = caseResult.Value;
        if (kase.Status != "Submitted")
            return Result.Fail(Errors.Conflict("Intake analysis applies only to Submitted cases."));

        var now = clock.UtcNow;
        var review = await store.GetOrCreateReviewAsync(ctx.OrgId, caseId, now, ct);
        var assets = await files.ListForCaseAsync(ctx, caseId, ct);
        if (assets.IsFailure) return Result.Fail(assets.Error!);
        var docs = (await store.ListDocumentsAsync(ctx.OrgId, caseId, ct)).ToList();
        var candidates = (await store.ListCandidatesAsync(ctx.OrgId, caseId, ct)).ToList();
        var existingByAsset = docs.ToDictionary(d => d.AssetId);
        var extracted = 0;
        var warned = 0;

        foreach (var asset in assets.Value)
        {
            var isText = asset.ContentType == "text/plain"
                || asset.FileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
            var doc = existingByAsset.GetValueOrDefault(asset.AssetId);
            if (doc is null)
            {
                doc = new CaseIntakeDocument
                {
                    DocumentId = Guid.NewGuid(),
                    OrgId = ctx.OrgId,
                    CaseId = caseId,
                    AssetId = asset.AssetId,
                    FileName = asset.FileName,
                    ContentType = asset.ContentType,
                    SizeBytes = asset.SizeBytes,
                    CreatedAtUtc = now,
                };
                await store.AddDocumentAsync(doc, ct);
                docs.Add(doc);
                existingByAsset[asset.AssetId] = doc;
            }
            else
            {
                doc.FileName = asset.FileName;
                doc.ContentType = asset.ContentType;
                doc.SizeBytes = asset.SizeBytes;
                await store.UpdateDocumentAsync(doc, ct);
            }

            if ((doc.ProcessingStatus is IntakeDocumentStatuses.TextExtracted
                or IntakeDocumentStatuses.PartiallyExtracted) && !reprocess)
                continue;

            if (!isText)
            {
                doc.ProcessingStatus = asset.ContentType == "application/pdf"
                    ? IntakeDocumentStatuses.Stored
                    : IntakeDocumentStatuses.Unsupported;
                doc.ExtractionMethod = "none";
                doc.ExtractedText = null;
                doc.ProcessedAtUtc = now;
                await store.UpdateDocumentAsync(doc, ct);
                warned++;
                continue;
            }

            if (!ctx.Has("assets.download"))
            {
                doc.ProcessingStatus = IntakeDocumentStatuses.Stored;
                doc.ExtractionMethod = "none";
                doc.ProcessedAtUtc = now;
                await store.UpdateDocumentAsync(doc, ct);
                warned++;
                continue;
            }

            var download = await files.DownloadAsync(ctx, asset.AssetId, ct);
            if (download.IsFailure)
            {
                doc.ProcessingStatus = IntakeDocumentStatuses.Failed;
                doc.ExtractionMethod = "text/plain-lines-v1";
                doc.ProcessedAtUtc = now;
                await store.UpdateDocumentAsync(doc, ct);
                warned++;
                continue;
            }

            string text;
            try
            {
                await using var stream = download.Value.Content;
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true,
                    bufferSize: 4096, leaveOpen: true);
                var buffer = new char[MaxTextChars];
                var read = await reader.ReadBlockAsync(buffer.AsMemory(), ct);
                text = new string(buffer, 0, read);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                doc.ProcessingStatus = IntakeDocumentStatuses.Failed;
                doc.ExtractionMethod = "text/plain-lines-v1";
                doc.ExtractedText = null;
                doc.ProcessedAtUtc = now;
                await store.UpdateDocumentAsync(doc, ct);
                warned++;
                continue;
            }

            var sourceLines = text.Split('\n');
            var truncated = text.Length >= MaxTextChars || sourceLines.Length > MaxLines;
            doc.ProcessingStatus = truncated
                ? IntakeDocumentStatuses.PartiallyExtracted
                : IntakeDocumentStatuses.TextExtracted;
            doc.ExtractionMethod = "text/plain-lines-v1";
            doc.ExtractedText = text;
            doc.ProcessedAtUtc = now;
            await store.UpdateDocumentAsync(doc, ct);
            extracted++;

            if (reprocess)
            {
                var stale = candidates.Where(c => c.SourceAssetId == asset.AssetId
                    && c.Status is IntakeCandidateStatuses.Proposed or IntakeCandidateStatuses.Match
                        or IntakeCandidateStatuses.Conflict or IntakeCandidateStatuses.Unmapped)
                    .Select(c => c.CandidateId).ToList();
                if (stale.Count > 0)
                {
                    await store.RemoveCandidatesAsync(ctx.OrgId, caseId, stale, ct);
                    candidates.RemoveAll(c => stale.Contains(c.CandidateId));
                }
            }

            foreach (var raw in sourceLines.Take(MaxLines))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                var split = line.IndexOfAny([':', '=']);
                if (split <= 0)
                {
                    AddUnmapped(candidates, line, asset, ctx, caseId, now);
                    continue;
                }
                var key = NormalizeKey(line[..split]);
                var value = line[(split + 1)..].Trim();
                if (value.Length == 0 || value.Length > 300)
                {
                    AddUnmapped(candidates, line, asset, ctx, caseId, now);
                    continue;
                }

                var field = key switch
                {
                    "patient_ref" or "patientref" or "patient" => "patientRef",
                    "priority" => "priority",
                    "due_date" or "duedate" or "due" => "dueDate",
                    "notes" or "note" or "instructions" => "notes",
                    _ => null,
                };
                if (field is null)
                {
                    AddUnmapped(candidates, line, asset, ctx, caseId, now);
                    continue;
                }

                var normalized = Normalize(field, value);
                if (normalized is null)
                {
                    AddUnmapped(candidates, line, asset, ctx, caseId, now);
                    continue;
                }
                var original = FieldValue(kase, field);
                var duplicate = candidates.Any(c => c.SourceAssetId == asset.AssetId
                    && c.FieldKey == field
                    && string.Equals(c.NormalizedValue, normalized, StringComparison.Ordinal));
                if (duplicate) continue;
                candidates.Add(new CaseIntakeCandidate
                {
                    CandidateId = Guid.NewGuid(),
                    OrgId = ctx.OrgId,
                    CaseId = caseId,
                    FieldKey = field,
                    SourceType = "document",
                    SourceAssetId = asset.AssetId,
                    SourceText = line,
                    OriginalValue = original,
                    NormalizedValue = normalized,
                    ProposedValue = normalized,
                    Status = string.Equals(original, normalized, StringComparison.Ordinal)
                        ? IntakeCandidateStatuses.Match
                        : IntakeCandidateStatuses.Proposed,
                    CreatedAtUtc = now,
                });
            }
        }

        // Any unreviewed candidates for the same field with different values are a conflict.
        foreach (var group in candidates
            .Where(c => c.FieldKey != "unmapped"
                && c.Status is IntakeCandidateStatuses.Proposed or IntakeCandidateStatuses.Match
                    or IntakeCandidateStatuses.Conflict)
            .GroupBy(c => c.FieldKey))
        {
            var values = group.Select(c => c.NormalizedValue ?? "").Distinct(StringComparer.Ordinal).ToList();
            foreach (var c in group)
                c.Status = values.Count > 1
                    ? IntakeCandidateStatuses.Conflict
                    : string.Equals(c.OriginalValue, c.NormalizedValue, StringComparison.Ordinal)
                        ? IntakeCandidateStatuses.Match
                        : IntakeCandidateStatuses.Proposed;
        }

        foreach (var c in candidates.Where(c => c.CandidateId != Guid.Empty
                     && docs.Any(d => d.AssetId == c.SourceAssetId)))
        {
            if (await store.GetCandidateAsync(ctx.OrgId, caseId, c.CandidateId, ct) is null)
                await store.AddCandidateAsync(c, ct);
            else
                await store.UpdateCandidateAsync(c, ct);
        }

        var views = candidates.Select(ToView).ToList();
        var docViews = docs.Select(ToView).ToList();
        var openClarifications = (await store.ListClarificationsAsync(ctx.OrgId, caseId, ct))
            .Count(c => c.Status is IntakeClarificationStatuses.Open or IntakeClarificationStatuses.Answered);
        review.Status = openClarifications > 0
            ? IntakeReviewStatuses.Clarification
            : new IntakeValidationService().ReviewStatus(docViews, views, []);
        review.LastProcessedAtUtc = now;
        review.UpdatedAtUtc = now;
        await store.UpdateReviewAsync(review, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Intake changed concurrently; refresh and retry.")); }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-analyzed", "case", caseId.ToString(), "success",
            detail: $"documents={docs.Count};extracted={extracted};unprocessed={warned};candidates={candidates.Count}",
            ct: ct);
        return Result.Ok();
    }

    private static void AddUnmapped(
        List<CaseIntakeCandidate> candidates, string line, CaseAssetDetails asset,
        MembershipContext ctx, Guid caseId, DateTimeOffset now) =>
        candidates.Add(new CaseIntakeCandidate
        {
            CandidateId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            FieldKey = "unmapped",
            SourceType = "document",
            SourceAssetId = asset.AssetId,
            SourceText = line,
            Status = IntakeCandidateStatuses.Unmapped,
            CreatedAtUtc = now,
        });

    private static string NormalizeKey(string raw) =>
        raw.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');

    private static string? Normalize(string field, string value)
    {
        switch (field)
        {
            case "patientRef":
                return value.Length is > 0 and <= 100 ? value : null;
            case "priority":
                if (value.Equals("Rush", StringComparison.OrdinalIgnoreCase)) return "Rush";
                if (value.Equals("Normal", StringComparison.OrdinalIgnoreCase)) return "Normal";
                return null;
            case "dueDate":
                return DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date)
                    ? date.ToString("yyyy-MM-dd") : null;
            case "notes":
                return value.Length <= 2000 ? value : value[..2000];
            default:
                return null;
        }
    }

    private static string? FieldValue(CaseDetails kase, string field) => field switch
    {
        "patientRef" => kase.PatientRef,
        "priority" => kase.Priority,
        "dueDate" => kase.DueDate?.ToString("yyyy-MM-dd"),
        "notes" => kase.Notes,
        _ => null,
    };

    private static IntakeCandidateView ToView(CaseIntakeCandidate c) =>
        new(c.CandidateId, c.FieldKey, c.SourceType, c.SourceAssetId, null, c.SourceText,
            c.OriginalValue, c.NormalizedValue, c.ProposedValue, c.Status, c.ReviewNote, c.ReviewedAtUtc);

    private static IntakeDocumentView ToView(CaseIntakeDocument d) =>
        new(d.DocumentId, d.AssetId, d.FileName, d.ContentType, d.SizeBytes,
            d.ProcessingStatus, d.ExtractionMethod, d.ProcessedAtUtc);
}
