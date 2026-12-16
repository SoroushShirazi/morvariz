// MP16: model comparison application service.
// Compares exact asset versions in one existing version chain. File, metadata,
// structure and a real sampled nearest-surface geometry pass are distinct; no
// registration/scale normalization, no signed distance, and no clinical claim.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Comparison.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Mesh;
using DentalLab.Application.Reviews.Ports;
using DentalLab.Application.Studio.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Studio;

namespace DentalLab.Application.Comparison;

public sealed record ComparisonFileView(
    string ReferenceSha256, string TargetSha256, bool SameBinary,
    long ReferenceSizeBytes, long TargetSizeBytes, bool SameSize,
    string ReferenceContentType, string TargetContentType,
    string ReferenceExtension, string TargetExtension,
    string ReferenceDetectedFormat, string TargetDetectedFormat, bool SameDetectedFormat);

public sealed record ComparisonMetadataChange(
    string Key, string? Reference, string? Target, string Status);

public sealed record ComparisonMetadataView(
    IReadOnlyList<ComparisonMetadataChange> Changes, int UnchangedCount);

public sealed record ComparisonStructureRow(
    string Code, string? ReferenceValue, string? TargetValue, bool Changed);

public sealed record ComparisonStructureView(
    IReadOnlyList<ComparisonStructureRow> Rows, bool TopologyChanged);

public sealed record ComparisonFinding(
    string Code, string Category, string Severity, string Title, string Detail);

public sealed record ComparisonVersionOption(
    Guid AssetId, int Version, string FileName, long SizeBytes, string Sha256,
    Guid? SupersedesAssetId, DateTimeOffset CreatedAtUtc, bool IsTarget);

public sealed record ComparisonRevisionContext(
    Guid RevisionId, Guid CaseId, string CaseNumber, Guid DesignId, int RevisionNumber,
    string ChangeSummary, string Objective, string Constraints, string HandoffNotes,
    Guid? SourceAssetId, int? SourceAssetVersion, DateTimeOffset CreatedAtUtc,
    Guid? ReviewSessionId, string? ReviewStatus, string? ReviewTitle);

public sealed record ComparisonMeasurementContext(
    Guid MeasurementId, Guid CaseId, string Name, string Type, string Method,
    double ResultValue, string UnitLabel, string? SourceSha256, int? AssetVersion,
    DateTimeOffset CreatedAtUtc, string Continuity);

public sealed record ComparisonHistoryItem(
    Guid ComparisonId, string Status, string Compatibility,
    int ReferenceVersion, int TargetVersion,
    string ReferenceFileName, string TargetFileName,
    DateTimeOffset CreatedAtUtc, bool ExactBinary,
    double? SymmetricMax, string? UnitLabel);

public sealed record ComparisonWorkspace(
    Guid TargetAssetId, int TargetVersion, string TargetFileName,
    string TargetContentType, long TargetSizeBytes, string TargetSha256,
    IReadOnlyList<ComparisonVersionOption> Versions,
    Guid? DefaultReferenceAssetId,
    IReadOnlyList<ComparisonHistoryItem> History,
    IReadOnlyList<ComparisonRevisionContext> Revisions,
    IReadOnlyList<ComparisonMeasurementContext> Measurements,
    bool CanRun);

public sealed record ComparisonDetails(
    Guid ComparisonId, string Status, string Compatibility,
    string AlgorithmVersion, string ConfigurationHash, string ConfigurationJson,
    Guid ReferenceAssetId, int ReferenceVersion, string ReferenceFileName, string ReferenceSha256,
    Guid TargetAssetId, int TargetVersion, string TargetFileName, string TargetSha256,
    ComparisonFileView? File,
    ComparisonMetadataView? Metadata,
    ComparisonStructureView? Structure,
    GeometryDifferenceResult? Geometry,
    IReadOnlyList<ComparisonFinding> Findings,
    string? ErrorCode, string? ErrorMessage,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset? CompletedAtUtc);

public sealed class ModelComparisonService(
    IAssetStore assets,
    IFileStore files,
    ICaseAssetLinkStore links,
    ICaseStore cases,
    IRestorationDesignStore designs,
    IMeasurementStore measurements,
    IReviewStore reviews,
    IModelComparisonStore comparisons,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private const int MaxRawResults = 100;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<ComparisonWorkspace>> GetWorkspaceAsync(
        MembershipContext ctx, Guid targetAssetId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<ComparisonWorkspace>.Fail(Errors.Forbidden());
        var target = await assets.GetAsync(targetAssetId, ct);
        if (target is null || target.OrgId != ctx.OrgId || target.IsDeleted)
            return Result<ComparisonWorkspace>.Fail(Errors.NotFound("asset", targetAssetId.ToString()));

        var chain = await assets.ListVersionChainAsync(ctx.OrgId, target.AssetId, ct);
        if (chain.Count == 0) chain = [target];
        var ids = chain.Select(a => a.AssetId).ToList();
        var history = (await comparisons.ListForAssetsAsync(ctx.OrgId, ids, ct))
            .Take(MaxRawResults)
            .Select(ToHistoryItem).ToList();

        var revisions = new List<ComparisonRevisionContext>();
        var measurementRows = new List<ComparisonMeasurementContext>();
        var canReadReviews = ctx.Has("cases.read");
        var caseRefs = await links.ListCaseRefsAsync(ctx.OrgId, [target.AssetId], ct);
        foreach (var caseRef in caseRefs.GroupBy(r => r.CaseId).Select(g => g.First()).Take(10))
        {
            var kase = await cases.GetAsync(caseRef.CaseId, ct);
            if (kase is null || kase.OrgId != ctx.OrgId) continue;
            var design = await designs.GetByCaseAsync(ctx.OrgId, caseRef.CaseId, ct);
            if (design is not null)
            {
                var reviewSessions = canReadReviews
                    ? await reviews.ListSessionsAsync(ctx.OrgId, caseRef.CaseId, null, ct)
                    : [];
                var rows = await designs.ListRevisionsAsync(ctx.OrgId, caseRef.CaseId, ct);
                foreach (var revision in rows.OrderByDescending(r => r.RevisionNumber).Take(10))
                {
                    var review = reviewSessions
                        .Where(s => s.DesignRevisionId == revision.RevisionId ||
                            (s.DesignRevisionId is null && s.DesignRevisionNumber == revision.RevisionNumber))
                        .OrderByDescending(s => s.CreatedAtUtc)
                        .FirstOrDefault();
                    revisions.Add(new ComparisonRevisionContext(
                        revision.RevisionId, kase.CaseId, kase.CaseNumber, design.DesignId,
                        revision.RevisionNumber, revision.ChangeSummary, revision.Objective,
                        revision.Constraints, revision.HandoffNotes, revision.SourceAssetId,
                        revision.SourceAssetVersion, revision.CreatedAtUtc,
                        review?.SessionId, review?.Status, review?.Title));
                }
            }
            foreach (var chainAsset in chain)
            {
                foreach (var m in await measurements.ListAsync(ctx.OrgId, caseRef.CaseId, chainAsset.AssetId, ct))
                {
                    if (!string.Equals(m.Type, MeasurementTypes.Distance, StringComparison.Ordinal) &&
                        !string.Equals(m.Type, MeasurementTypes.Angle, StringComparison.Ordinal) &&
                        !string.Equals(m.Type, MeasurementTypes.Bounds, StringComparison.Ordinal) &&
                        !string.Equals(m.Type, MeasurementTypes.SurfaceDistance, StringComparison.Ordinal))
                        continue;
                    measurementRows.Add(new ComparisonMeasurementContext(
                        m.CaseMeasurementId, caseRef.CaseId, m.Label,
                        m.Type, m.Method, m.ResultValue ?? m.DistanceModelUnits,
                        m.UnitLabel,
                        m.SourceSha256,
                        m.AssetVersion,
                        m.CreatedAtUtc,
                        string.Equals(m.SourceSha256, target.Sha256, StringComparison.OrdinalIgnoreCase)
                            ? "exact-target-source"
                            : "historical-not-remapped"));
                }
            }
        }

        var versions = chain.OrderBy(a => a.Version).Select(a => new ComparisonVersionOption(
            a.AssetId, a.Version, a.FileName, a.SizeBytes, a.Sha256,
            a.SupersedesAssetId, a.CreatedAtUtc, a.AssetId == target.AssetId)).ToList();
        var defaultRef = versions.Where(v => v.AssetId != target.AssetId)
            .OrderByDescending(v => v.Version).FirstOrDefault();

        return Result<ComparisonWorkspace>.Ok(new ComparisonWorkspace(
            target.AssetId, target.Version, target.FileName, target.ContentType,
            target.SizeBytes, target.Sha256, versions, defaultRef?.AssetId,
            history, revisions, measurementRows.DistinctBy(x => x.MeasurementId).Take(100).ToList(),
            ctx.Has("design.upload")));
    }

    public async Task<Result<ComparisonDetails>> GetAsync(
        MembershipContext ctx, Guid comparisonId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<ComparisonDetails>.Fail(Errors.Forbidden());
        var row = await comparisons.GetAsync(ctx.OrgId, comparisonId, ct);
        if (row is null) return Result<ComparisonDetails>.Fail(Errors.NotFound("comparison", comparisonId.ToString()));
        return Result<ComparisonDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ComparisonDetails>> RunAsync(
        MembershipContext ctx, Guid targetAssetId, Guid referenceAssetId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<ComparisonDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<ComparisonDetails>.Fail(writable.Error);
        if (targetAssetId == referenceAssetId)
            return Result<ComparisonDetails>.Fail(Errors.Validation("Reference and target versions must differ."));

        var target = await assets.GetAsync(targetAssetId, ct);
        var reference = await assets.GetAsync(referenceAssetId, ct);
        if (target is null || target.OrgId != ctx.OrgId || target.IsDeleted ||
            reference is null || reference.OrgId != ctx.OrgId || reference.IsDeleted)
            return Result<ComparisonDetails>.Fail(Errors.NotFound("asset", targetAssetId.ToString()));

        var chain = await assets.ListVersionChainAsync(ctx.OrgId, target.AssetId, ct);
        if (!chain.Any(a => a.AssetId == reference.AssetId))
            return Result<ComparisonDetails>.Fail(Errors.Conflict(
                "The selected versions do not belong to the same version chain."));

        var referenceLoaded = await LoadAsync(ctx.OrgId, reference, ct);
        var targetLoaded = await LoadAsync(ctx.OrgId, target, ct);
        if (referenceLoaded.IsFailure) return Result<ComparisonDetails>.Fail(referenceLoaded.Error);
        if (targetLoaded.IsFailure) return Result<ComparisonDetails>.Fail(targetLoaded.Error);

        var (referenceBytes, referenceDetection, referenceMesh, referenceOutcome) = referenceLoaded.Value;
        var (targetBytes, targetDetection, targetMesh, targetOutcome) = targetLoaded.Value;
        _ = referenceBytes;
        _ = targetBytes;
        if (referenceMesh is null || targetMesh is null || referenceOutcome is null || targetOutcome is null)
            return await PersistUnsupportedAsync(ctx, reference, target, referenceDetection, targetDetection, ct);
        var refUnit = await measurements.GetUnitDeclarationAsync(
            ctx.OrgId, reference.AssetId, reference.Version, reference.Sha256, ct);
        var targetUnit = await measurements.GetUnitDeclarationAsync(
            ctx.OrgId, target.AssetId, target.Version, target.Sha256, ct);
        var refUnitState = refUnit is null ? MeasurementUnitStates.Unknown : MeasurementUnitStates.Declared;
        var targetUnitState = targetUnit is null ? MeasurementUnitStates.Unknown : MeasurementUnitStates.Declared;
        var refUnitLabel = refUnit is null ? MeasurementAlgorithm.UnverifiedUnitLabel : MeasurementAlgorithm.DeclaredMillimetreLabel;
        var targetUnitLabel = targetUnit is null ? MeasurementAlgorithm.UnverifiedUnitLabel : MeasurementAlgorithm.DeclaredMillimetreLabel;

        var sameBinary = string.Equals(reference.Sha256, target.Sha256, StringComparison.OrdinalIgnoreCase);
        var unitCompatible = refUnitState == targetUnitState;
        var unitLabel = unitCompatible ? refUnitLabel : targetUnitLabel;
        var file = new ComparisonFileView(
            reference.Sha256, target.Sha256, sameBinary,
            reference.SizeBytes, target.SizeBytes, reference.SizeBytes == target.SizeBytes,
            reference.ContentType, target.ContentType,
            Path.GetExtension(reference.FileName).TrimStart('.').ToLowerInvariant(),
            Path.GetExtension(target.FileName).TrimStart('.').ToLowerInvariant(),
            referenceDetection.Format, targetDetection.Format,
            string.Equals(referenceDetection.Format, targetDetection.Format, StringComparison.Ordinal));

        var metadata = BuildMetadata(reference, target, referenceMesh!, targetMesh!, referenceDetection.Format, targetDetection.Format);
        var structure = BuildStructure(referenceOutcome!, targetOutcome!);
        var geometry = ModelComparisonGeometry.Compare(referenceMesh!, targetMesh!, sameBinary, unitLabel,
            unitCompatible, unitCompatible ? null : "The two versions use different unit contexts; no physical geometric comparison is claimed.");

        var findings = BuildFindings(file, structure, geometry, unitCompatible, refUnitState, targetUnitState);
        var status = unitCompatible
            ? MeshComparisonStatuses.Completed
            : MeshComparisonStatuses.CompletedWithLimitations;
        var compatibility = sameBinary
            ? MeshComparisonCompatibility.SameBinary
            : !unitCompatible
                ? MeshComparisonCompatibility.UnitMismatch
                : refUnitState == MeasurementUnitStates.Declared
                    ? MeshComparisonCompatibility.DirectDeclared
                    : MeshComparisonCompatibility.DirectRaw;

        var configuration = $"{MeshComparisonAlgorithms.Configuration}|refUnit={refUnitState}|targetUnit={targetUnitState}";
        var configHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(configuration))).ToLowerInvariant();
        var reusable = await comparisons.FindReusableAsync(ctx.OrgId, reference.AssetId, target.AssetId,
            reference.Sha256, target.Sha256, MeshComparisonAlgorithms.Version, configHash, ct);
        if (reusable is not null) return Result<ComparisonDetails>.Ok(ToDetails(reusable));

        var row = new MeshComparison
        {
            ComparisonId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            ReferenceAssetId = reference.AssetId,
            ReferenceVersion = reference.Version,
            ReferenceSha256 = reference.Sha256,
            ReferenceFileName = reference.FileName,
            TargetAssetId = target.AssetId,
            TargetVersion = target.Version,
            TargetSha256 = target.Sha256,
            TargetFileName = target.FileName,
            Status = status,
            Compatibility = compatibility,
            AlgorithmVersion = MeshComparisonAlgorithms.Version,
            ConfigurationHash = configHash,
            ConfigurationJson = configuration,
            FileJson = JsonSerializer.Serialize(file, JsonOptions),
            MetadataJson = JsonSerializer.Serialize(metadata, JsonOptions),
            StructureJson = JsonSerializer.Serialize(structure, JsonOptions),
            GeometryJson = JsonSerializer.Serialize(geometry, JsonOptions),
            FindingsJson = JsonSerializer.Serialize(findings, JsonOptions),
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            CompletedAtUtc = clock.UtcNow
        };
        await comparisons.AddAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "mesh.comparison-completed", "asset", target.AssetId.ToString(), "success",
            detail: $"v{reference.Version}->v{target.Version}; {status}; {geometry?.SymmetricMax:0.###}", ct: ct);
        return Result<ComparisonDetails>.Ok(ToDetails(row));
    }

    private static ComparisonMetadataView BuildMetadata(
        DigitalAsset reference, DigitalAsset target,
        MeshData refMesh, MeshData targetMesh,
        string refFormat, string targetFormat)
    {
        var changes = new List<ComparisonMetadataChange>();
        var unchanged = 0;
        void Add(string key, string? a, string? b)
        {
            if (string.Equals(a, b, StringComparison.Ordinal)) { unchanged++; return; }
            changes.Add(new ComparisonMetadataChange(key, a, b,
                a is null ? "added" : b is null ? "removed" : "changed"));
        }
        Add("fileName", reference.FileName, target.FileName);
        Add("contentType", reference.ContentType, target.ContentType);
        Add("extension", Path.GetExtension(reference.FileName), Path.GetExtension(target.FileName));
        Add("detectedFormat", refFormat, targetFormat);
        Add("declaredUnits", refMesh.DeclaredUnits, targetMesh.DeclaredUnits);
        // Export order is not semantic; sort names so an order-only difference is
        // not reported as a metadata change. Duplicate names are preserved.
        Add("objectNames",
            string.Join(", ", refMesh.ObjectNames.OrderBy(n => n, StringComparer.Ordinal)),
            string.Join(", ", targetMesh.ObjectNames.OrderBy(n => n, StringComparer.Ordinal)));
        Add("materialNames",
            string.Join(", ", refMesh.MaterialNames.OrderBy(n => n, StringComparer.Ordinal)),
            string.Join(", ", targetMesh.MaterialNames.OrderBy(n => n, StringComparer.Ordinal)));
        var refMeta = refMesh.Metadata;
        var targetMeta = targetMesh.Metadata;
        foreach (var key in refMeta.Keys.Union(targetMeta.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal))
        {
            refMeta.TryGetValue(key, out var a);
            targetMeta.TryGetValue(key, out var b);
            Add($"parser.{key}", a, b);
        }
        return new ComparisonMetadataView(changes.Take(100).ToList(), unchanged);
    }

    private static ComparisonStructureView BuildStructure(MeshAnalysisOutcome a, MeshAnalysisOutcome b)
    {
        var x = a.Metrics;
        var y = b.Metrics;
        var rows = new List<ComparisonStructureRow>
        {
            Row("vertices", x.VertexCount, y.VertexCount),
            Row("triangles", x.TriangleCount, y.TriangleCount),
            Row("edges", x.EdgeCount, y.EdgeCount),
            Row("components", x.ComponentCount, y.ComponentCount),
            Row("boundaryEdges", x.BoundaryEdgeCount, y.BoundaryEdgeCount),
            Row("nonManifoldEdges", x.NonManifoldEdgeCount, y.NonManifoldEdgeCount),
            Row("duplicateVertices", x.DuplicateVertexCount, y.DuplicateVertexCount),
            Row("duplicateFaces", x.DuplicateFaceCount, y.DuplicateFaceCount),
            Row("degenerateTriangles", x.DegenerateTriangleCount, y.DegenerateTriangleCount),
            Row("windingInconsistentEdges", x.WindingInconsistentEdgeCount, y.WindingInconsistentEdgeCount),
            Row("objects", x.ObjectCount, y.ObjectCount),
            Row("sizeX", x.SizeX, y.SizeX),
            Row("sizeY", x.SizeY, y.SizeY),
            Row("sizeZ", x.SizeZ, y.SizeZ),
            Row("surfaceAreaRaw", x.SurfaceAreaRaw, y.SurfaceAreaRaw)
        };
        var topologyChanged =
            x.ComponentCount != y.ComponentCount ||
            x.BoundaryEdgeCount != y.BoundaryEdgeCount ||
            x.NonManifoldEdgeCount != y.NonManifoldEdgeCount ||
            x.DuplicateVertexCount != y.DuplicateVertexCount ||
            x.DuplicateFaceCount != y.DuplicateFaceCount ||
            x.DegenerateTriangleCount != y.DegenerateTriangleCount ||
            x.WindingInconsistentEdgeCount != y.WindingInconsistentEdgeCount;
        return new ComparisonStructureView(rows, topologyChanged);
    }

    private static ComparisonStructureRow Row(string code, double a, double b) => new(
        code, a.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
        b.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), Math.Abs(a - b) > 1e-9);

    private static IReadOnlyList<ComparisonFinding> BuildFindings(
        ComparisonFileView file, ComparisonStructureView structure,
        GeometryDifferenceResult geometry, bool unitCompatible,
        string refUnit, string targetUnit)
    {
        var findings = new List<ComparisonFinding>();
        findings.Add(new ComparisonFinding(
            file.SameBinary ? "file.binary-identical" : "file.binary-changed",
            "file", "info",
            file.SameBinary ? "Byte-identical source" : "Stored bytes differ",
            file.SameBinary
                ? "SHA-256 equality confirms byte identity for the stored files; this does not by itself prove all semantic properties."
                : "The source bytes differ. This may be metadata, serialization, format, or geometry."));
        if (!file.SameDetectedFormat)
            findings.Add(new ComparisonFinding("file.format-changed", "file", "info",
                "Detected format changed", $"{file.ReferenceDetectedFormat} -> {file.TargetDetectedFormat}."));
        if (structure.TopologyChanged)
            findings.Add(new ComparisonFinding("structure.topology-changed", "structure", "warning",
                "Mesh structure differs", "Vertex/topology-related counts differ; this is structural evidence, not automatically a defect."));
        if (!unitCompatible)
            findings.Add(new ComparisonFinding("compatibility.unit-mismatch", "compatibility", "warning",
                "Unit contexts differ", $"Reference={refUnit}; target={targetUnit}. Geometric values are not compared or converted."));
        else
            findings.Add(new ComparisonFinding("compatibility.no-registration", "compatibility", "info",
                "No registration applied", "Both meshes are compared in their stored mesh-local coordinates; no alignment or scale normalization was applied."));
        if (geometry.Available && !geometry.ExactBinary)
            findings.Add(new ComparisonFinding("geometry.sampled-nearest-surface", "geometry", "info",
                "Sampled geometric difference calculated",
                $"Unsigned nearest-surface sampling: symmetric max {geometry.SymmetricMax:0.###} {geometry.UnitLabel}; not exact Hausdorff distance."));
        if (!geometry.Available)
            findings.Add(new ComparisonFinding("geometry.unavailable", "geometry", "warning",
                "Geometric comparison unavailable", geometry.UnavailableReason ?? "Unsupported input."));
        return findings;
    }

    private async Task<Result<ComparisonDetails>> PersistUnsupportedAsync(
        MembershipContext ctx, DigitalAsset reference, DigitalAsset target,
        MeshDetection referenceDetection, MeshDetection targetDetection,
        CancellationToken ct)
    {
        var file = new ComparisonFileView(
            reference.Sha256, target.Sha256,
            string.Equals(reference.Sha256, target.Sha256, StringComparison.OrdinalIgnoreCase),
            reference.SizeBytes, target.SizeBytes, reference.SizeBytes == target.SizeBytes,
            reference.ContentType, target.ContentType,
            Path.GetExtension(reference.FileName).TrimStart('.').ToLowerInvariant(),
            Path.GetExtension(target.FileName).TrimStart('.').ToLowerInvariant(),
            referenceDetection.Format, targetDetection.Format, false);
        var geometry = new GeometryDifferenceResult(
            false, "sampled-nearest-surface-unsigned", false,
            MeasurementAlgorithm.UnverifiedUnitLabel, "mesh-local", "none",
            null, null, null, null, null, null, 0, 0, [],
            "One or both files are not supported by the server comparison parser.", []);
        var findings = new List<ComparisonFinding>
        {
            new("file.unsupported-format", "file", "warning", "Unsupported source format",
                $"Reference={referenceDetection.Format}; target={targetDetection.Format}. File-level identity remains available; geometry was not compared.")
        };
        var configuration = "unsupported-format";
        var row = new MeshComparison
        {
            ComparisonId = Guid.NewGuid(), OrgId = ctx.OrgId,
            ReferenceAssetId = reference.AssetId, ReferenceVersion = reference.Version,
            ReferenceSha256 = reference.Sha256, ReferenceFileName = reference.FileName,
            TargetAssetId = target.AssetId, TargetVersion = target.Version,
            TargetSha256 = target.Sha256, TargetFileName = target.FileName,
            Status = MeshComparisonStatuses.Incompatible,
            Compatibility = MeshComparisonCompatibility.Unsupported,
            AlgorithmVersion = MeshComparisonAlgorithms.Version,
            ConfigurationHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(configuration))).ToLowerInvariant(),
            ConfigurationJson = configuration,
            FileJson = JsonSerializer.Serialize(file, JsonOptions),
            GeometryJson = JsonSerializer.Serialize(geometry, JsonOptions),
            FindingsJson = JsonSerializer.Serialize(findings, JsonOptions),
            ErrorCode = "unsupported-format",
            ErrorMessage = "The server comparison parser does not support one or both source formats.",
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow, CompletedAtUtc = clock.UtcNow
        };
        await comparisons.AddAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "mesh.comparison-incompatible", "asset", target.AssetId.ToString(), "success",
            detail: $"{referenceDetection.Format} -> {targetDetection.Format}", ct: ct);
        return Result<ComparisonDetails>.Ok(ToDetails(row));
    }

    private async Task<Result<(byte[] Bytes, MeshDetection Detection, MeshData? Mesh, MeshAnalysisOutcome? Outcome)>> LoadAsync(
        Guid orgId, DigitalAsset asset, CancellationToken ct)
    {
        if (asset.SizeBytes > MeshLimits.MaxFileBytes)
            return Result<(byte[], MeshDetection, MeshData?, MeshAnalysisOutcome?)>.Fail(
                Errors.Validation("The source exceeds the comparison limit."));
        byte[] bytes;
        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, orgId, ct);
            if (opened.IsFailure)
                return Result<(byte[], MeshDetection, MeshData?, MeshAnalysisOutcome?)>.Fail(opened.Error);
            await using var stream = opened.Value.Content;
            var read = await MeshIo.ReadBoundedAsync(stream, (int)MeshLimits.MaxFileBytes, ct);
            if (read.IsFailure)
                return Result<(byte[], MeshDetection, MeshData?, MeshAnalysisOutcome?)>.Fail(read.Error);
            bytes = read.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Storage outage (not a missing key: that is the store's not-found above).
            return Result<(byte[], MeshDetection, MeshData?, MeshAnalysisOutcome?)>.Fail(
                Errors.DependencyUnavailable("file storage"));
        }
        var actualSha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(actualSha, asset.Sha256, StringComparison.OrdinalIgnoreCase))
            return Result<(byte[], MeshDetection, MeshData?, MeshAnalysisOutcome?)>.Fail(
                Errors.Conflict("The stored source no longer matches its recorded SHA-256."));
        var detection = MeshFormatParser.Detect(bytes, asset.FileName);
        if (!detection.Supported)
            return Result<(byte[], MeshDetection, MeshData?, MeshAnalysisOutcome?)>.Ok((bytes, detection, null, null));
        try
        {
            var mesh = MeshFormatParser.Parse(bytes, detection.Format, asset.FileName);
            var outcome = MeshInspector.Inspect(mesh, asset.FileName, asset.ContentType);
            return Result<(byte[], MeshDetection, MeshData?, MeshAnalysisOutcome?)>.Ok((bytes, detection, mesh, outcome));
        }
        catch (MeshParseException ex)
        {
            return Result<(byte[], MeshDetection, MeshData?, MeshAnalysisOutcome?)>.Fail(
                Errors.Validation(ex.Message));
        }
    }

    private static ComparisonHistoryItem ToHistoryItem(MeshComparison c)
    {
        GeometryDifferenceResult? geometry = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(c.GeometryJson))
                geometry = JsonSerializer.Deserialize<GeometryDifferenceResult>(c.GeometryJson, JsonOptions);
        }
        catch (JsonException) { }
        return new ComparisonHistoryItem(
            c.ComparisonId, c.Status, c.Compatibility,
            c.ReferenceVersion, c.TargetVersion, c.ReferenceFileName, c.TargetFileName,
            c.CreatedAtUtc, c.Compatibility == MeshComparisonCompatibility.SameBinary,
            geometry?.SymmetricMax, geometry?.UnitLabel);
    }

    private static ComparisonDetails ToDetails(MeshComparison c) => new(
        c.ComparisonId, c.Status, c.Compatibility, c.AlgorithmVersion,
        c.ConfigurationHash, c.ConfigurationJson,
        c.ReferenceAssetId, c.ReferenceVersion, c.ReferenceFileName, c.ReferenceSha256,
        c.TargetAssetId, c.TargetVersion, c.TargetFileName, c.TargetSha256,
        Deserialize<ComparisonFileView>(c.FileJson),
        Deserialize<ComparisonMetadataView>(c.MetadataJson),
        Deserialize<ComparisonStructureView>(c.StructureJson),
        Deserialize<GeometryDifferenceResult>(c.GeometryJson),
        Deserialize<List<ComparisonFinding>>(c.FindingsJson) ?? [],
        c.ErrorCode, c.ErrorMessage, c.CreatedByMembershipId, c.CreatedAtUtc, c.CompletedAtUtc);

    private static T? Deserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;
        try { return JsonSerializer.Deserialize<T>(json, JsonOptions); }
        catch (JsonException) { return default; }
    }
}
