// MP14: mesh intelligence orchestration.
// Reads are authorized against the asset's organization; analysis writes require
// design.upload and an active organization. Source bytes are opened through
// IFileStore (never a public path), size-limited, hashed, and never modified.
// Synchronous analysis is intentional for the supported size limit; the UI shows
// a processing state while the request is in flight.

using System.Security.Cryptography;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Mesh.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Mesh;

public sealed record MeshAnalysisSummary(
    Guid AnalysisId, Guid AssetId, int AssetVersion, string FileName, string Format,
    string Status, string AnalyzerVersion, string SourceSha256, long FileSizeBytes,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? CompletedAtUtc, string? ErrorCode,
    string? ErrorMessage, int FindingCount, bool Stale);

public sealed record MeshFindingDetails(
    Guid FindingId, string Code, string Category, string Severity, string Title,
    string Detail, string? Evidence, string Disposition, string? ReviewNote,
    Guid? ReviewedByMembershipId, DateTimeOffset? ReviewedAtUtc);

public sealed record MeshDerivedDetails(
    Guid DerivedId, Guid SourceAssetId, int SourceVersion, Guid DerivedAssetId,
    int DerivedVersion, string Operation, string AlgorithmVersion,
    int RemovedTriangleCount, int RemainingTriangleCount, DateTimeOffset CreatedAtUtc);

public sealed record MeshAnalysisDetails(
    Guid AnalysisId, Guid AssetId, int AssetVersion, string FileName, string Format,
    string Status, string AnalyzerVersion, string SourceSha256, long FileSizeBytes,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset? CompletedAtUtc,
    string? ErrorCode, string? ErrorMessage, MeshMetrics? Metrics,
    IReadOnlyList<MeshCheck> Checks, IReadOnlyDictionary<string, string> Metadata,
    IReadOnlyList<MeshFindingDetails> Findings, bool Stale, bool CanReview,
    IReadOnlyList<MeshDerivedDetails>? Derived = null, bool CanDerive = false);

public sealed record MeshAssetVersion(
    Guid AssetId, int Version, string FileName, long SizeBytes, DateTimeOffset CreatedAtUtc,
    Guid? SupersedesAssetId, Guid? LatestAnalysisId, string? LatestAnalysisStatus,
    DateTimeOffset? LatestAnalyzedAtUtc);

public sealed record MeshAnalysisHistory(
    Guid AssetId, string FileName, string ContentType, long SizeBytes, int Version,
    Guid? SupersedesAssetId, string Sha256, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<MeshAnalysisSummary> Items,
    IReadOnlyList<MeshAssetVersion> Versions,
    bool CanRun, bool CanReview, bool CanDownload, bool CanDerive);

public sealed class MeshAnalysisService(
    IAssetStore assets,
    IFileStore files,
    DigitalAssetService digitalAssets,
    IMeshAnalysisStore analyses,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public const string AnalyzerVersion = "mp14.1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<MeshAnalysisHistory>> GetHistoryAsync(
        MembershipContext ctx, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<MeshAnalysisHistory>.Fail(Errors.Forbidden());
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<MeshAnalysisHistory>.Fail(Errors.NotFound("asset", assetId.ToString()));

        var rows = await analyses.ListByAssetAsync(ctx.OrgId, assetId, 50, ct);
        var hasSuccessor = await assets.HasSuccessorAsync(ctx.OrgId, assetId, ct);
        var items = rows.Select(r => ToSummary(r, asset) with { Stale = ToSummary(r, asset).Stale || hasSuccessor }).ToList();
        var chain = await assets.ListVersionChainAsync(ctx.OrgId, assetId, ct);
        var versions = new List<MeshAssetVersion>(chain.Count);
        foreach (var version in chain)
        {
            var latest = (await analyses.ListByAssetAsync(ctx.OrgId, version.AssetId, 1, ct)).FirstOrDefault();
            versions.Add(new MeshAssetVersion(
                version.AssetId, version.Version, version.FileName, version.SizeBytes,
                version.CreatedAtUtc, version.SupersedesAssetId,
                latest?.AnalysisId, latest?.Status, latest?.CompletedAtUtc));
        }

        return Result<MeshAnalysisHistory>.Ok(new MeshAnalysisHistory(
            asset.AssetId, asset.FileName, asset.ContentType, asset.SizeBytes, asset.Version,
            asset.SupersedesAssetId, asset.Sha256, asset.CreatedAtUtc,
            items, versions,
            ctx.Has("design.upload"), ctx.Has("design.upload"),
            ctx.Has("assets.download"), ctx.Has("assets.upload")));
    }

    public async Task<Result<MeshAnalysisDetails>> GetAsync(
        MembershipContext ctx, Guid assetId, Guid analysisId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<MeshAnalysisDetails>.Fail(Errors.Forbidden());
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<MeshAnalysisDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));
        var row = await analyses.GetAsync(ctx.OrgId, analysisId, ct);
        if (row is null || row.AssetId != assetId)
            return Result<MeshAnalysisDetails>.Fail(Errors.NotFound("analysis", analysisId.ToString()));
        var findings = await analyses.ListFindingsAsync(ctx.OrgId, analysisId, ct);
        var derived = await analyses.ListDerivedAsync(ctx.OrgId, analysisId, ct);
        var details = ToDetails(row, asset, findings, ctx.Has("design.upload"),
            derived.Select(ToDerived).ToList(), ctx.Has("assets.upload"));
        if (await assets.HasSuccessorAsync(ctx.OrgId, assetId, ct)) details = details with { Stale = true };
        return Result<MeshAnalysisDetails>.Ok(details);
    }

    public async Task<Result<MeshAnalysisDetails>> RunAsync(
        MembershipContext ctx, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<MeshAnalysisDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MeshAnalysisDetails>.Fail(writable.Error);

        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<MeshAnalysisDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));

        // Reuse is tied to exact asset version + analyzer version + source hash.
        var reusable = await analyses.FindReusableAsync(
            ctx.OrgId, asset.AssetId, asset.Version, AnalyzerVersion, asset.Sha256, ct);
        if (reusable is not null)
        {
            var findings = await analyses.ListFindingsAsync(ctx.OrgId, reusable.AnalysisId, ct);
            var derived = await analyses.ListDerivedAsync(ctx.OrgId, reusable.AnalysisId, ct);
            return Result<MeshAnalysisDetails>.Ok(ToDetails(reusable, asset, findings, true,
                derived.Select(ToDerived).ToList(), ctx.Has("assets.upload")));
        }

        if (asset.SizeBytes > MeshLimits.MaxFileBytes)
            return Result<MeshAnalysisDetails>.Fail(Errors.Validation(
                $"The file is {asset.SizeBytes} bytes; mesh analysis is limited to {MeshLimits.MaxFileBytes} bytes."));

        MeshParseException? parseError = null;
        MeshDetection detection;
        MeshAnalysisOutcome? outcome = null;
        byte[] bytes;
        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, ctx.OrgId, ct);
            if (opened.IsFailure) return Result<MeshAnalysisDetails>.Fail(opened.Error);
            await using var stream = opened.Value.Content;
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            long total = 0;
            int read;
            while ((read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                total += read;
                if (total > MeshLimits.MaxFileBytes)
                    return Result<MeshAnalysisDetails>.Fail(Errors.Validation(
                        $"The file exceeds the {MeshLimits.MaxFileBytes} byte analysis limit."));
                await buffer.WriteAsync(chunk.AsMemory(0, read), ct);
            }
            bytes = buffer.ToArray();
            detection = MeshFormatParser.Detect(bytes, asset.FileName);
        }
        catch (MeshParseException ex)
        {
            return await PersistFailureAsync(ctx, asset, ex.Code, ex.Message, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return await PersistFailureAsync(ctx, asset, "file-access", "The stored file could not be read.", ct);
        }

        var actualSha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(actualSha, asset.Sha256, StringComparison.OrdinalIgnoreCase))
            return await PersistFailureAsync(ctx, asset, "source-integrity",
                "The stored bytes do not match the asset's recorded SHA-256; analysis was not applied.", ct);

        if (!detection.Supported)
        {
            var row = new MeshAnalysis
            {
                AnalysisId = Guid.NewGuid(), OrgId = ctx.OrgId, AssetId = asset.AssetId,
                AssetVersion = asset.Version, FileName = asset.FileName,
                DetectedFormat = detection.Format, Status = MeshAnalysisStatuses.Unsupported,
                AnalyzerVersion = AnalyzerVersion, SourceSha256 = asset.Sha256,
                FileSizeBytes = bytes.LongLength, CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = clock.UtcNow, CompletedAtUtc = clock.UtcNow,
                ErrorCode = "unsupported-format",
                ErrorMessage = detection.Reason ?? "This format is not supported by server analysis.",
                MetricsJson = "{}",
                ChecksJson = JsonSerializer.Serialize(new[]
                {
                    new MeshCheck("format.supported", MeshCheckStatus.Unsupported,
                        detection.Reason ?? "Server analysis does not support this format."),
                }, Json),
                MetadataJson = "{}",
            };
            await analyses.AddAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                "mesh.analysis-unsupported", "asset", asset.AssetId.ToString(), "success",
                detail: detection.Format, ct: ct);
            return Result<MeshAnalysisDetails>.Ok(ToDetails(row, asset, Array.Empty<MeshAnalysisFinding>(), true));
        }

        try
        {
            var mesh = MeshFormatParser.Parse(bytes, detection.Format, asset.FileName);
            outcome = MeshInspector.Inspect(mesh, asset.FileName, asset.ContentType);
        }
        catch (MeshParseException ex)
        {
            parseError = ex;
        }
        catch (Exception)
        {
            parseError = new MeshParseException("parser-failure", "The mesh parser failed unexpectedly.");
        }

        if (parseError is not null)
            return await PersistFailureAsync(ctx, asset, parseError.Code, parseError.Message, ct);

        var analysis = new MeshAnalysis
        {
            AnalysisId = Guid.NewGuid(), OrgId = ctx.OrgId, AssetId = asset.AssetId,
            AssetVersion = asset.Version, FileName = asset.FileName,
            DetectedFormat = outcome!.Format, Status = MeshAnalysisStatuses.Completed,
            AnalyzerVersion = AnalyzerVersion, SourceSha256 = asset.Sha256,
            FileSizeBytes = bytes.LongLength, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow, CompletedAtUtc = clock.UtcNow,
            MetricsJson = JsonSerializer.Serialize(outcome.Metrics, Json),
            ChecksJson = JsonSerializer.Serialize(outcome.Checks, Json),
            MetadataJson = JsonSerializer.Serialize(outcome.Metadata, Json),
            FindingCount = outcome.Findings.Count,
        };
        var findingRows = outcome.Findings.Select(f => new MeshAnalysisFinding
        {
            FindingId = Guid.NewGuid(), AnalysisId = analysis.AnalysisId, OrgId = ctx.OrgId,
            Code = f.Code, Category = f.Category, Severity = f.Severity,
            Title = f.Title, Detail = f.Detail, Evidence = f.Evidence,
            Disposition = MeshFindingDispositions.Open,
        }).ToList();
        await analyses.AddAsync(analysis, ct);
        await analyses.AddFindingsAsync(findingRows, ct);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            var existing = await analyses.FindReusableAsync(ctx.OrgId, asset.AssetId, asset.Version,
                AnalyzerVersion, asset.Sha256, ct);
            if (existing is null)
                return Result<MeshAnalysisDetails>.Fail(Errors.Conflict("The analysis could not be saved; retry."));
            var existingFindings = await analyses.ListFindingsAsync(ctx.OrgId, existing.AnalysisId, ct);
            return Result<MeshAnalysisDetails>.Ok(ToDetails(existing, asset, existingFindings, true));
        }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "mesh.analysis-completed", "asset", asset.AssetId.ToString(), "success",
            detail: $"{outcome.Format}; {outcome.Metrics.TriangleCount} triangles; {findingRows.Count} findings",
            ct: ct);

        return Result<MeshAnalysisDetails>.Ok(ToDetails(analysis, asset,
            findingRows.Select(ToFinding).ToList(), true, [], ctx.Has("assets.upload")));
    }

    public async Task<Result<MeshDerivedDetails>> CreateDerivedAsync(
        MembershipContext ctx, Guid assetId, Guid analysisId, string operation,
        CancellationToken ct = default)
    {
        if (!ctx.Has("assets.upload")) return Result<MeshDerivedDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MeshDerivedDetails>.Fail(writable.Error);
        if (!MeshDerivedOperations.IsSupported(operation))
            return Result<MeshDerivedDetails>.Fail(Errors.Validation("Unsupported derived operation."));

        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<MeshDerivedDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));
        var analysis = await analyses.GetAsync(ctx.OrgId, analysisId, ct);
        if (analysis is null || analysis.AssetId != assetId)
            return Result<MeshDerivedDetails>.Fail(Errors.NotFound("analysis", analysisId.ToString()));
        if (analysis.Status != MeshAnalysisStatuses.Completed)
            return Result<MeshDerivedDetails>.Fail(Errors.Conflict("A completed analysis is required."));
        if (!analysis.DetectedFormat.StartsWith("STL", StringComparison.Ordinal))
            return Result<MeshDerivedDetails>.Fail(Errors.Validation(
                "Derived STL export is available only for STL source assets."));
        if (asset.SizeBytes > MeshLimits.MaxFileBytes)
            return Result<MeshDerivedDetails>.Fail(Errors.Validation("The source exceeds the analysis limit."));

        byte[] bytes;
        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, ctx.OrgId, ct);
            if (opened.IsFailure) return Result<MeshDerivedDetails>.Fail(opened.Error);
            await using var stream = opened.Value.Content;
            var read = await MeshIo.ReadBoundedAsync(stream, (int)MeshLimits.MaxFileBytes, ct);
            if (read.IsFailure) return Result<MeshDerivedDetails>.Fail(read.Error);
            bytes = read.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Storage outage (not a missing key: that is the store's not-found above).
            return Result<MeshDerivedDetails>.Fail(Errors.DependencyUnavailable("file storage"));
        }
        var actualSha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(actualSha, asset.Sha256, StringComparison.OrdinalIgnoreCase))
            return Result<MeshDerivedDetails>.Fail(Errors.Conflict(
                "The stored source no longer matches its recorded SHA-256; no derived asset was created."));

        MeshData source;
        try
        {
            var detection = MeshFormatParser.Detect(bytes, asset.FileName);
            if (!detection.Supported || !detection.Format.StartsWith("stl", StringComparison.Ordinal))
                return Result<MeshDerivedDetails>.Fail(Errors.Validation("The source is not an analyzable STL."));
            source = MeshFormatParser.Parse(bytes, detection.Format, asset.FileName);
        }
        catch (MeshParseException ex)
        {
            return Result<MeshDerivedDetails>.Fail(Errors.Validation(ex.Message));
        }

        MeshDeriveResult result;
        try
        {
            result = MeshDerivedOperationEngine.Apply(source, operation);
        }
        catch (MeshParseException ex)
        {
            return Result<MeshDerivedDetails>.Fail(Errors.Validation(ex.Message));
        }
        if (result.RemovedTriangles == 0)
            return Result<MeshDerivedDetails>.Fail(Errors.Validation(
                "No degenerate triangles were detected; no derived asset was created."));

        var output = MeshDerivedOperationEngine.WriteBinaryStl(result.Mesh);
        var name = $"{Path.GetFileNameWithoutExtension(asset.FileName)}-degenerate-removed.stl";
        using var content = new MemoryStream(output);
        var uploaded = await digitalAssets.UploadAsync(ctx, name, "model/stl", output.Length,
            content, null, ct, supersedesAssetId: asset.AssetId);
        if (uploaded.IsFailure) return Result<MeshDerivedDetails>.Fail(uploaded.Error);

        var derived = new MeshDerivedAsset
        {
            DerivedId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            SourceAssetId = asset.AssetId,
            SourceVersion = asset.Version,
            AnalysisId = analysis.AnalysisId,
            DerivedAssetId = uploaded.Value.AssetId,
            DerivedVersion = uploaded.Value.Version,
            Operation = operation,
            AlgorithmVersion = MeshDerivedOperationEngine.AlgorithmVersion,
            RemovedTriangleCount = result.RemovedTriangles,
            RemainingTriangleCount = result.RemainingTriangles,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
        };
        await analyses.AddDerivedAsync(derived, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "mesh.derived-created", "asset", asset.AssetId.ToString(), "success",
            detail: $"{operation}; removed {result.RemovedTriangles} degenerate triangles; v{uploaded.Value.Version}",
            ct: ct);
        return Result<MeshDerivedDetails>.Ok(ToDerived(derived));
    }

    public async Task<Result<MeshFindingDetails>> ReviewFindingAsync(
        MembershipContext ctx, Guid assetId, Guid analysisId, Guid findingId,
        string? disposition, string? note, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<MeshFindingDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<MeshFindingDetails>.Fail(writable.Error);
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<MeshFindingDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));
        var analysis = await analyses.GetAsync(ctx.OrgId, analysisId, ct);
        if (analysis is null || analysis.AssetId != assetId)
            return Result<MeshFindingDetails>.Fail(Errors.NotFound("analysis", analysisId.ToString()));
        var finding = await analyses.GetFindingAsync(ctx.OrgId, findingId, ct);
        if (finding is null || finding.AnalysisId != analysisId)
            return Result<MeshFindingDetails>.Fail(Errors.NotFound("finding", findingId.ToString()));

        var next = string.IsNullOrWhiteSpace(disposition) ? MeshFindingDispositions.Acknowledged : disposition.Trim();
        if (!MeshFindingDispositions.IsSupported(next))
            return Result<MeshFindingDetails>.Fail(Errors.Validation(
                "Disposition must be Open, Acknowledged, or NotApplicable."));
        var trimmed = (note ?? string.Empty).Trim();
        if (trimmed.Length > 1000)
            return Result<MeshFindingDetails>.Fail(Errors.Validation("Review note is limited to 1000 characters."));

        finding.Disposition = next;
        finding.ReviewNote = trimmed.Length == 0 ? null : trimmed;
        finding.ReviewedByMembershipId = ctx.MembershipId;
        finding.ReviewedAtUtc = clock.UtcNow;
        await analyses.UpdateFindingAsync(finding, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return Result<MeshFindingDetails>.Fail(Errors.Conflict(
                "The finding was updated elsewhere; reload and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "mesh.finding-reviewed", "asset", assetId.ToString(), "success",
            detail: $"{finding.Code}: {next}", ct: ct);
        return Result<MeshFindingDetails>.Ok(ToFinding(finding));
    }

    private async Task<Result<MeshAnalysisDetails>> PersistFailureAsync(
        MembershipContext ctx, DigitalAsset asset, string code, string message, CancellationToken ct)
    {
        var row = new MeshAnalysis
        {
            AnalysisId = Guid.NewGuid(), OrgId = ctx.OrgId, AssetId = asset.AssetId,
            AssetVersion = asset.Version, FileName = asset.FileName,
            DetectedFormat = "unknown", Status = MeshAnalysisStatuses.Failed,
            AnalyzerVersion = AnalyzerVersion, SourceSha256 = asset.Sha256,
            FileSizeBytes = asset.SizeBytes, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow, CompletedAtUtc = clock.UtcNow,
            ErrorCode = code, ErrorMessage = message,
            MetricsJson = "{}", ChecksJson = "[]", MetadataJson = "{}",
        };
        await analyses.AddAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "mesh.analysis-failed", "asset", asset.AssetId.ToString(), "failure",
            detail: code, ct: ct);
        return Result<MeshAnalysisDetails>.Ok(ToDetails(row, asset, Array.Empty<MeshAnalysisFinding>(), true));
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

    private static MeshAnalysisSummary ToSummary(MeshAnalysis row, DigitalAsset asset) => new(
        row.AnalysisId, row.AssetId, row.AssetVersion, row.FileName, row.DetectedFormat,
        row.Status, row.AnalyzerVersion, row.SourceSha256, row.FileSizeBytes,
        row.CreatedAtUtc, row.CompletedAtUtc, row.ErrorCode, row.ErrorMessage,
        row.FindingCount,
        row.AssetVersion != asset.Version || !string.Equals(row.SourceSha256, asset.Sha256, StringComparison.OrdinalIgnoreCase));

    private static MeshAnalysisDetails ToDetails(
        MeshAnalysis row, DigitalAsset asset, IReadOnlyList<MeshAnalysisFinding> findings, bool canReview,
        IReadOnlyList<MeshDerivedDetails>? derived = null, bool canDerive = false)
        => ToDetails(row, asset, findings.Select(ToFinding).ToList(), canReview, derived, canDerive);

    private static MeshAnalysisDetails ToDetails(
        MeshAnalysis row, DigitalAsset asset, IReadOnlyList<MeshFindingDetails> findings, bool canReview,
        IReadOnlyList<MeshDerivedDetails>? derived = null, bool canDerive = false)
    {
        MeshMetrics? metrics = null;
        IReadOnlyList<MeshCheck> checks = [];
        Dictionary<string, string> metadata = [];
        try
        {
            if (!string.IsNullOrWhiteSpace(row.MetricsJson) && row.MetricsJson != "{}")
                metrics = JsonSerializer.Deserialize<MeshMetrics>(row.MetricsJson, Json);
            checks = JsonSerializer.Deserialize<List<MeshCheck>>(row.ChecksJson, Json) ?? [];
            metadata = JsonSerializer.Deserialize<Dictionary<string, string>>(row.MetadataJson, Json) ?? [];
        }
        catch (JsonException)
        {
            // A corrupt historical payload is exposed as missing data, never guessed.
        }
        var stale = row.AssetVersion != asset.Version ||
            !string.Equals(row.SourceSha256, asset.Sha256, StringComparison.OrdinalIgnoreCase);
        return new MeshAnalysisDetails(
            row.AnalysisId, row.AssetId, row.AssetVersion, row.FileName, row.DetectedFormat,
            row.Status, row.AnalyzerVersion, row.SourceSha256, row.FileSizeBytes,
            row.CreatedByMembershipId, row.CreatedAtUtc, row.CompletedAtUtc,
            row.ErrorCode, row.ErrorMessage, metrics, checks, metadata,
            findings, stale, canReview, derived ?? [], canDerive);
    }

    private static MeshDerivedDetails ToDerived(MeshDerivedAsset d) => new(
        d.DerivedId, d.SourceAssetId, d.SourceVersion, d.DerivedAssetId, d.DerivedVersion,
        d.Operation, d.AlgorithmVersion, d.RemovedTriangleCount, d.RemainingTriangleCount,
        d.CreatedAtUtc);

    private static MeshFindingDetails ToFinding(MeshAnalysisFinding f) => new(
        f.FindingId, f.Code, f.Category, f.Severity, f.Title, f.Detail, f.Evidence,
        f.Disposition, f.ReviewNote, f.ReviewedByMembershipId, f.ReviewedAtUtc);
}
