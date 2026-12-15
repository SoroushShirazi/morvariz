// MP15: precision measurement application service.
// Extends the existing case-scoped measurement subsystem with exact-version
// provenance, server-side recalculation, explicit raw-coordinate units, immutable
// results, archive-instead-of-delete, and comparison eligibility checks.
//
// Trust boundary: the browser provides reference points from a real raycast, but
// the trusted server re-parses the stored asset bytes, verifies SHA-256, and
// recalculates every stored numeric result. A client cannot declare a distance,
// angle or bounding box that its submitted references deny.

using System.Security.Cryptography;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Mesh;
using DentalLab.Application.Studio.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Studio;

namespace DentalLab.Application.Studio;

public sealed record PrecisionMeasurementAnchor(double X, double Y, double Z, int? FaceIndex = null);

public sealed record PrecisionMeasurementInput(
    string Type,
    Guid AssetId,
    string? Name,
    string? Note,
    string? FeatureKey,
    string? Tooth,
    IReadOnlyList<PrecisionMeasurementAnchor>? Anchors);

public sealed record PrecisionMeasurementSummary(
    Guid MeasurementId,
    Guid CaseId,
    Guid AssetId,
    string AssetFileName,
    int? AssetVersion,
    string? SourceSha256,
    string Type,
    string Method,
    string? Name,
    double ResultValue,
    string? ResultDetailJson,
    string UnitState,
    string UnitLabel,
    string CoordinateSpace,
    string? AlgorithmVersion,
    string? FeatureKey,
    string? Note,
    string? Tooth,
    IReadOnlyList<PrecisionMeasurementAnchor> Anchors,
    IReadOnlyList<SurfacePathPoint> Path,
    Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc,
    bool Stale,
    bool Superseded,
    bool Archived);

public sealed record PrecisionMeasurementVersion(
    Guid AssetId, int Version, string FileName, long SizeBytes, string Sha256,
    Guid? SupersedesAssetId, DateTimeOffset CreatedAtUtc);

public sealed record PrecisionMeasurementWorkspace(
    Guid CaseId,
    Guid AssetId,
    string FileName,
    string ContentType,
    long SizeBytes,
    int Version,
    string Sha256,
    Guid? SupersedesAssetId,
    string UnitState,
    string UnitLabel,
    string CoordinateSpace,
    bool CanCreate,
    bool CanRead,
    bool CanDownload,
    bool Superseded,
    bool UnitDeclared,
    PrecisionUnitDeclarationDetails? UnitDeclaration,
    IReadOnlyList<PrecisionMeasurementSummary> Measurements,
    IReadOnlyList<PrecisionMeasurementSummary> RelatedMeasurements,
    IReadOnlyList<PrecisionMeasurementVersion> Versions);

public sealed record PrecisionMeasurementComparison(
    Guid EarlierId,
    Guid LaterId,
    double EarlierValue,
    double LaterValue,
    double Difference,
    double? RelativeDifference,
    string Type,
    string Method,
    string UnitLabel,
    bool SameSourceGeometry,
    string Correspondence,
    string Note);

public sealed record PrecisionUnitDeclarationDetails(
    Guid DeclarationId, Guid AssetId, int AssetVersion, string SourceSha256,
    string Unit, string UnitState, string? Note, Guid DeclaredByMembershipId, DateTimeOffset DeclaredAtUtc);

public sealed record PrecisionSurfacePathResult(
    Guid AssetId, int AssetVersion, string SourceSha256,
    double Length, SurfacePathPoint Start, SurfacePathPoint End,
    bool StartProjectedToNearestVertex, bool EndProjectedToNearestVertex,
    bool Truncated, int GraphVertexCount, int GraphEdgeCount,
    string CoordinateSpace, string UnitState, string UnitLabel,
    IReadOnlyList<SurfacePathPoint> Points);

public sealed record PrecisionSectionRequest(
    Guid AssetId,
    double OriginX, double OriginY, double OriginZ,
    double NormalX, double NormalY, double NormalZ);

public sealed record PrecisionAxisSectionRequest(Guid AssetId, string Axis);

public sealed record PrecisionSectionResult(
    Guid AssetId,
    int AssetVersion,
    string SourceSha256,
    double OriginX, double OriginY, double OriginZ,
    double NormalX, double NormalY, double NormalZ,
    string CoordinateSpace,
    string UnitState,
    string UnitLabel,
    int SegmentCount,
    double TotalLength,
    bool Truncated,
    IReadOnlyList<MeasurementSectionSegment> Segments);

public sealed class PrecisionMeasurementService(
    IMeasurementStore measurements,
    ICaseAssetLinkStore links,
    ICaseStore cases,
    IAssetStore assets,
    IFileStore files,
    ICaseHistoryStore history,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private const double MaxCoordinate = 1_000_000d;
    private const int MaxResults = 500;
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

    private async Task<Result<(Case Case, DigitalAsset Asset)>> LoadContextAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, CancellationToken ct)
    {
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<(Case, DigitalAsset)>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (!await links.ExistsAsync(ctx.OrgId, caseId, assetId, ct))
            return Result<(Case, DigitalAsset)>.Fail(Errors.NotFound("asset", assetId.ToString()));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<(Case, DigitalAsset)>.Fail(Errors.NotFound("asset", assetId.ToString()));
        return Result<(Case, DigitalAsset)>.Ok((kase, asset));
    }

    public async Task<Result<PrecisionMeasurementWorkspace>> GetWorkspaceAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.read")) return Result<PrecisionMeasurementWorkspace>.Fail(Errors.Forbidden());
        var loaded = await LoadContextAsync(ctx, caseId, assetId, ct);
        if (loaded.IsFailure) return Result<PrecisionMeasurementWorkspace>.Fail(loaded.Error);
        var (_, asset) = loaded.Value;

        var declaration = await measurements.GetUnitDeclarationAsync(
            ctx.OrgId, asset.AssetId, asset.Version, asset.Sha256, ct);
        var unitState = declaration is null ? MeasurementUnitStates.Unknown : MeasurementUnitStates.Declared;
        var unitLabel = declaration is null ? MeasurementAlgorithm.UnverifiedUnitLabel : MeasurementAlgorithm.DeclaredMillimetreLabel;

        var allRows = (await measurements.ListAsync(ctx.OrgId, caseId, null, ct))
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(MaxResults)
            .ToList();
        var assetCache = new Dictionary<Guid, DigitalAsset?> { [asset.AssetId] = asset };
        var supersededCache = new Dictionary<Guid, bool> { [asset.AssetId] = false };
        var summaries = new List<PrecisionMeasurementSummary>();
        foreach (var row in allRows)
        {
            if (!assetCache.TryGetValue(row.AssetId, out var rowAsset))
            {
                rowAsset = await assets.GetAsync(row.AssetId, ct);
                assetCache[row.AssetId] = rowAsset;
            }
            if (rowAsset is null || rowAsset.OrgId != ctx.OrgId || rowAsset.IsDeleted) continue;
            if (!supersededCache.TryGetValue(row.AssetId, out var rowSuperseded))
            {
                rowSuperseded = await assets.HasSuccessorAsync(ctx.OrgId, row.AssetId, ct);
                supersededCache[row.AssetId] = rowSuperseded;
            }
            summaries.Add(ToSummary(row, rowAsset, rowSuperseded));
        }
        var current = summaries.Where(s => s.AssetId == asset.AssetId).ToList();
        var related = summaries
            .Where(s => s.AssetId != asset.AssetId && !s.Archived &&
                        !string.IsNullOrWhiteSpace(s.FeatureKey))
            .Take(100)
            .ToList();
        var superseded = await assets.HasSuccessorAsync(ctx.OrgId, asset.AssetId, ct);
        var chain = await assets.ListVersionChainAsync(ctx.OrgId, asset.AssetId, ct);

        return Result<PrecisionMeasurementWorkspace>.Ok(new PrecisionMeasurementWorkspace(
            caseId, asset.AssetId, asset.FileName, asset.ContentType, asset.SizeBytes,
            asset.Version, asset.Sha256, asset.SupersedesAssetId,
            unitState, unitLabel,
            MeasurementScopes.MeshLocal,
            ctx.Has("design.upload"), true, ctx.Has("assets.download"), superseded,
            declaration is not null,
            declaration is null ? null : new PrecisionUnitDeclarationDetails(
                declaration.DeclarationId, declaration.AssetId, declaration.AssetVersion,
                declaration.SourceSha256, declaration.Unit, declaration.UnitState,
                declaration.Note, declaration.DeclaredByMembershipId, declaration.DeclaredAtUtc),
            current,
            related,
            chain.OrderBy(a => a.Version).Select(a => new PrecisionMeasurementVersion(
                a.AssetId, a.Version, a.FileName, a.SizeBytes, a.Sha256,
                a.SupersedesAssetId, a.CreatedAtUtc)).ToList()));
    }

    public async Task<Result<PrecisionMeasurementSummary>> GetAsync(
        MembershipContext ctx, Guid caseId, Guid measurementId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.read")) return Result<PrecisionMeasurementSummary>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("case", caseId.ToString()));
        var row = await measurements.GetAsync(ctx.OrgId, measurementId, ct);
        if (row is null || row.CaseId != caseId)
            return Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("measurement", measurementId.ToString()));
        var asset = await assets.GetAsync(row.AssetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("asset", row.AssetId.ToString()));
        var superseded = await assets.HasSuccessorAsync(ctx.OrgId, row.AssetId, ct);
        return Result<PrecisionMeasurementSummary>.Ok(ToSummary(row, asset, superseded));
    }

    public async Task<Result<PrecisionMeasurementSummary>> CreateAsync(
        MembershipContext ctx, Guid caseId, PrecisionMeasurementInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<PrecisionMeasurementSummary>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PrecisionMeasurementSummary>.Fail(writable.Error);
        if (!MeasurementTypes.IsSupported(input.Type))
            return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation("Unsupported measurement type."));
        var loaded = await LoadContextAsync(ctx, caseId, input.AssetId, ct);
        if (loaded.IsFailure) return Result<PrecisionMeasurementSummary>.Fail(loaded.Error);
        var (_, asset) = loaded.Value;

        var name = NormalizeName(input.Name, input.Type);
        if (name.IsFailure) return Result<PrecisionMeasurementSummary>.Fail(name.Error);
        var featureKey = NormalizeText(input.FeatureKey, 80);
        var note = NormalizeText(input.Note, 2000);
        var tooth = string.IsNullOrWhiteSpace(input.Tooth) ? null : input.Tooth.Trim();
        if (tooth is not null && !ToothNumbering.IsValidFdi(tooth))
            return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                "Tooth must be FDI notation (11-48 permanent, 51-85 deciduous)."));

        var anchors = (input.Anchors ?? []).Select(a => new MeasurementAnchor(a.X, a.Y, a.Z, a.FaceIndex)).ToList();
        if (anchors.Any(a => !double.IsFinite(a.X) || !double.IsFinite(a.Y) || !double.IsFinite(a.Z) ||
                             Math.Abs(a.X) > MaxCoordinate || Math.Abs(a.Y) > MaxCoordinate || Math.Abs(a.Z) > MaxCoordinate))
            return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                "Measurement references must be finite and within the supported range."));

        byte[] bytes;
        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, ctx.OrgId, ct);
            if (opened.IsFailure) return Result<PrecisionMeasurementSummary>.Fail(opened.Error);
            await using var stream = opened.Value.Content;
            var read = await MeshIo.ReadBoundedAsync(stream, (int)MeshLimits.MaxFileBytes, ct);
            if (read.IsFailure) return Result<PrecisionMeasurementSummary>.Fail(read.Error);
            bytes = read.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Storage outage (not a missing key: that is the store's not-found above).
            return Result<PrecisionMeasurementSummary>.Fail(Errors.DependencyUnavailable("file storage"));
        }
        var actualSha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(actualSha, asset.Sha256, StringComparison.OrdinalIgnoreCase))
            return Result<PrecisionMeasurementSummary>.Fail(Errors.Conflict(
                "The stored source no longer matches its recorded SHA-256; no measurement was saved."));

        MeshData mesh;
        try
        {
            var detection = MeshFormatParser.Detect(bytes, asset.FileName);
            if (!detection.Supported)
                return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                    "The server measurement engine does not support this file format."));
            mesh = MeshFormatParser.Parse(bytes, detection.Format, asset.FileName);
        }
        catch (MeshParseException ex)
        {
            return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(ex.Message));
        }

        var declaration = await measurements.GetUnitDeclarationAsync(
            ctx.OrgId, asset.AssetId, asset.Version, asset.Sha256, ct);
        var unitState = declaration is null ? MeasurementUnitStates.Unknown : MeasurementUnitStates.Declared;
        var unitLabel = declaration is null ? MeasurementAlgorithm.UnverifiedUnitLabel : MeasurementAlgorithm.DeclaredMillimetreLabel;

        double resultValue;
        string? resultDetail = null;
        string? pathJson = null;
        try
        {
            switch (input.Type)
            {
                case MeasurementTypes.Distance:
                    if (anchors.Count != 2)
                        return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                            "A distance measurement requires exactly two reference points."));
                    resultValue = MeasurementGeometry.Distance(anchors[0], anchors[1]);
                    if (resultValue <= 1e-12)
                        return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                            "The two reference points must be distinct."));
                    break;
                case MeasurementTypes.Angle:
                    if (anchors.Count != 3)
                        return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                            "An angle measurement requires exactly three reference points."));
                    resultValue = MeasurementGeometry.AngleDegrees(anchors[0], anchors[1], anchors[2]);
                    break;
                case MeasurementTypes.SurfaceDistance:
                    if (anchors.Count != 2)
                        return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                            "A surface-distance measurement requires exactly two reference points."));
                    var path = MeasurementGeometry.SurfaceShortestPath(mesh,
                        new MeshPoint(anchors[0].X, anchors[0].Y, anchors[0].Z),
                        new MeshPoint(anchors[1].X, anchors[1].Y, anchors[1].Z));
                    if (path is null)
                        return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                            "No connected path exists between the two references on this mesh."));
                    resultValue = path.Length;
                    pathJson = JsonSerializer.Serialize(path.Points, JsonOptions);
                    resultDetail = JsonSerializer.Serialize(new
                    {
                        pathMethod = MeasurementMethods.SurfaceEdgeDijkstra,
                        startProjectedToNearestVertex = path.StartProjectedToNearestVertex,
                        endProjectedToNearestVertex = path.EndProjectedToNearestVertex,
                        truncated = path.Truncated,
                        graphVertexCount = path.GraphVertexCount,
                        graphEdgeCount = path.GraphEdgeCount,
                        pathPointCount = path.Points.Count
                    }, JsonOptions);
                    break;
                default:
                    anchors = [];
                    var aabb = MeasurementGeometry.Aabb(mesh.Vertices);
                    resultValue = aabb.Diagonal;
                    resultDetail = JsonSerializer.Serialize(new
                    {
                        sizeX = aabb.SizeX, sizeY = aabb.SizeY, sizeZ = aabb.SizeZ,
                        minX = aabb.MinX, minY = aabb.MinY, minZ = aabb.MinZ,
                        maxX = aabb.MaxX, maxY = aabb.MaxY, maxZ = aabb.MaxZ
                    }, JsonOptions);
                    break;
            }
        }
        catch (MeasurementGeometryException ex)
        {
            return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(ex.Message));
        }

        var row = new CaseMeasurement
        {
            CaseMeasurementId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            AssetId = asset.AssetId,
            Label = name.Value,
            Type = input.Type,
            Method = MeasurementMethods.ForType(input.Type),
            AssetVersion = asset.Version,
            SourceSha256 = asset.Sha256,
            CoordinateSpace = MeasurementScopes.MeshLocal,
            UnitState = unitState,
            UnitLabel = unitLabel,
            AnchorsJson = anchors.Count == 0 ? null : JsonSerializer.Serialize(anchors, JsonOptions),
            ResultDetailJson = resultDetail,
            PathJson = pathJson,
            ResultValue = resultValue,
            AlgorithmVersion = MeasurementAlgorithm.Version,
            FeatureKey = featureKey,
            Note = note,
            Tooth = tooth,
            AX = anchors.Count > 0 ? anchors[0].X : 0,
            AY = anchors.Count > 0 ? anchors[0].Y : 0,
            AZ = anchors.Count > 0 ? anchors[0].Z : 0,
            BX = anchors.Count > 1 ? anchors[1].X : 0,
            BY = anchors.Count > 1 ? anchors[1].Y : 0,
            BZ = anchors.Count > 1 ? anchors[1].Z : 0,
            DistanceModelUnits = input.Type == MeasurementTypes.Distance ? resultValue : 0,
            ScaleIsMillimetres = false,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await measurements.AddAsync(row, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.precision-measurement-added",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"{row.Label} ({input.Type}, v{asset.Version})",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "precision-measurement.created", "case", caseId.ToString(), "success",
            detail: $"{input.Type}; {resultValue:0.####} {MeasurementAlgorithm.UnverifiedUnitLabel}; asset v{asset.Version}",
            ct: ct);
        var superseded = await assets.HasSuccessorAsync(ctx.OrgId, row.AssetId, ct);
        return Result<PrecisionMeasurementSummary>.Ok(ToSummary(row, asset, superseded));
    }

    public async Task<Result<PrecisionMeasurementSummary>> UpdateMetadataAsync(
        MembershipContext ctx, Guid caseId, Guid measurementId,
        string? name, string? note, string? featureKey, string? tooth, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<PrecisionMeasurementSummary>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PrecisionMeasurementSummary>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("case", caseId.ToString()));
        var row = await measurements.GetAsync(ctx.OrgId, measurementId, ct);
        if (row is null || row.CaseId != caseId)
            return Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("measurement", measurementId.ToString()));

        if (name is not null)
        {
            var normalized = NormalizeName(name, row.Type);
            if (normalized.IsFailure) return Result<PrecisionMeasurementSummary>.Fail(normalized.Error);
            row.Label = normalized.Value;
        }
        if (note is not null) row.Note = NormalizeText(note, 2000);
        else row.Note = null;
        if (featureKey is not null) row.FeatureKey = NormalizeText(featureKey, 80);
        else row.FeatureKey = null;
        if (tooth is not null)
        {
            var next = string.IsNullOrWhiteSpace(tooth) ? null : tooth.Trim();
            if (next is not null && !ToothNumbering.IsValidFdi(next))
                return Result<PrecisionMeasurementSummary>.Fail(Errors.Validation(
                    "Tooth must be FDI notation (11-48 permanent, 51-85 deciduous)."));
            row.Tooth = next;
        }
        else row.Tooth = null;

        await measurements.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PrecisionMeasurementSummary>.Fail(Errors.Conflict("Measurement changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "precision-measurement.metadata-updated", "case", caseId.ToString(), "success",
            detail: row.Label, ct: ct);
        var asset = await assets.GetAsync(row.AssetId, ct);
        return asset is null
            ? Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("asset", row.AssetId.ToString()))
            : Result<PrecisionMeasurementSummary>.Ok(ToSummary(row, asset, await assets.HasSuccessorAsync(ctx.OrgId, row.AssetId, ct)));
    }

    public async Task<Result<PrecisionMeasurementSummary>> ArchiveAsync(
        MembershipContext ctx, Guid caseId, Guid measurementId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<PrecisionMeasurementSummary>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PrecisionMeasurementSummary>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("case", caseId.ToString()));
        var row = await measurements.GetAsync(ctx.OrgId, measurementId, ct);
        if (row is null || row.CaseId != caseId)
            return Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("measurement", measurementId.ToString()));
        row.ArchivedAtUtc ??= clock.UtcNow;
        await measurements.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PrecisionMeasurementSummary>.Fail(Errors.Conflict("Measurement changed concurrently; refresh and retry.")); }
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.precision-measurement-archived",
            ActorMembershipId = ctx.MembershipId,
            Detail = row.Label,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "precision-measurement.archived", "case", caseId.ToString(), "success",
            detail: row.Label, ct: ct);
        var asset = await assets.GetAsync(row.AssetId, ct);
        return asset is null
            ? Result<PrecisionMeasurementSummary>.Fail(Errors.NotFound("asset", row.AssetId.ToString()))
            : Result<PrecisionMeasurementSummary>.Ok(ToSummary(row, asset, await assets.HasSuccessorAsync(ctx.OrgId, row.AssetId, ct)));
    }

    public async Task<Result<PrecisionMeasurementComparison>> CompareAsync(
        MembershipContext ctx, Guid caseId, Guid earlierId, Guid laterId, CancellationToken ct = default)
    {
        if (!ctx.Has("design.read")) return Result<PrecisionMeasurementComparison>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<PrecisionMeasurementComparison>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (earlierId == laterId)
            return Result<PrecisionMeasurementComparison>.Fail(Errors.Validation("Select two different measurements."));
        var first = await measurements.GetAsync(ctx.OrgId, earlierId, ct);
        var second = await measurements.GetAsync(ctx.OrgId, laterId, ct);
        if (first is null || first.CaseId != caseId || second is null || second.CaseId != caseId)
            return Result<PrecisionMeasurementComparison>.Fail(Errors.NotFound("measurement", "comparison"));
        if (first.Type != second.Type || first.Method != second.Method)
            return Result<PrecisionMeasurementComparison>.Fail(Errors.Conflict(
                "Only measurements with the same type and method can be compared."));
        if (first.UnitLabel != second.UnitLabel || first.CoordinateSpace != second.CoordinateSpace)
            return Result<PrecisionMeasurementComparison>.Fail(Errors.Conflict(
                "The measurements use different unit or coordinate contexts."));
        var key = string.IsNullOrWhiteSpace(first.FeatureKey) ? null : first.FeatureKey.Trim();
        if (key is null || !string.Equals(key, second.FeatureKey?.Trim(), StringComparison.Ordinal))
            return Result<PrecisionMeasurementComparison>.Fail(Errors.Conflict(
                "Assign the same feature key to both measurements to declare that they refer to the same feature. " +
                "The system does not infer feature correspondence."));

        var (earlier, later) = first.CreatedAtUtc <= second.CreatedAtUtc ? (first, second) : (second, first);
        var e = EffectiveValue(earlier);
        var l = EffectiveValue(later);
        var sameSource = !string.IsNullOrWhiteSpace(earlier.SourceSha256) &&
                         string.Equals(earlier.SourceSha256, later.SourceSha256, StringComparison.OrdinalIgnoreCase);
        var comparison = new PrecisionMeasurementComparison(
            earlier.CaseMeasurementId, later.CaseMeasurementId, e, l, l - e,
            Math.Abs(e) > 1e-12 ? (l - e) / e : null,
            earlier.Type, earlier.Method, earlier.UnitLabel, sameSource,
            "user-declared feature key; no geometric registration was performed",
            sameSource
                ? "Both records reference the same source geometry. The feature correspondence is user-declared."
                : "Different source versions. The feature correspondence is user-declared; anchors were not remapped.");
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "precision-measurement.compared", "case", caseId.ToString(), "success",
            detail: $"{earlier.CaseMeasurementId} vs {later.CaseMeasurementId}", ct: ct);
        return Result<PrecisionMeasurementComparison>.Ok(comparison);
    }

    public async Task<Result<PrecisionSectionResult>> ComputeSectionAsync(
        MembershipContext ctx, Guid caseId, PrecisionSectionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("design.read")) return Result<PrecisionSectionResult>.Fail(Errors.Forbidden());
        var loaded = await LoadContextAsync(ctx, caseId, input.AssetId, ct);
        if (loaded.IsFailure) return Result<PrecisionSectionResult>.Fail(loaded.Error);
        var (_, asset) = loaded.Value;
        if (input.OriginX is not (>= -MaxCoordinate and <= MaxCoordinate) ||
            input.OriginY is not (>= -MaxCoordinate and <= MaxCoordinate) ||
            input.OriginZ is not (>= -MaxCoordinate and <= MaxCoordinate) ||
            input.NormalX is not (>= -MaxCoordinate and <= MaxCoordinate) ||
            input.NormalY is not (>= -MaxCoordinate and <= MaxCoordinate) ||
            input.NormalZ is not (>= -MaxCoordinate and <= MaxCoordinate))
            return Result<PrecisionSectionResult>.Fail(Errors.Validation("Section plane values are outside the supported range."));

        var declaration = await measurements.GetUnitDeclarationAsync(
            ctx.OrgId, asset.AssetId, asset.Version, asset.Sha256, ct);
        var unitState = declaration is null ? MeasurementUnitStates.Unknown : MeasurementUnitStates.Declared;
        var unitLabel = declaration is null ? MeasurementAlgorithm.UnverifiedUnitLabel : MeasurementAlgorithm.DeclaredMillimetreLabel;
        var source = await ReadMeshAsync(ctx.OrgId, asset, ct);
        if (source.IsFailure) return Result<PrecisionSectionResult>.Fail(source.Error);
        var mesh = source.Value;
        MeasurementSectionResult result;
        try
        {
            result = MeasurementGeometry.Section(mesh,
                new MeshPoint(input.OriginX, input.OriginY, input.OriginZ),
                new MeshPoint(input.NormalX, input.NormalY, input.NormalZ));
        }
        catch (MeasurementGeometryException ex)
        {
            return Result<PrecisionSectionResult>.Fail(Errors.Validation(ex.Message));
        }

        return Result<PrecisionSectionResult>.Ok(new PrecisionSectionResult(
            asset.AssetId, asset.Version, asset.Sha256,
            input.OriginX, input.OriginY, input.OriginZ,
            input.NormalX, input.NormalY, input.NormalZ,
            MeasurementScopes.MeshLocal, unitState,
            unitLabel,
            result.Segments.Count, result.TotalLength, result.Truncated, result.Segments));
    }

    public async Task<Result<PrecisionSectionResult>> ComputeAxisSectionAsync(
        MembershipContext ctx, Guid caseId, PrecisionAxisSectionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("design.read")) return Result<PrecisionSectionResult>.Fail(Errors.Forbidden());
        var axis = input.Axis?.Trim().ToLowerInvariant();
        if (axis is not ("x" or "y" or "z"))
            return Result<PrecisionSectionResult>.Fail(Errors.Validation("Section axis must be x, y or z."));
        var loaded = await LoadContextAsync(ctx, caseId, input.AssetId, ct);
        if (loaded.IsFailure) return Result<PrecisionSectionResult>.Fail(loaded.Error);
        var (_, asset) = loaded.Value;
        var declaration = await measurements.GetUnitDeclarationAsync(
            ctx.OrgId, asset.AssetId, asset.Version, asset.Sha256, ct);
        var unitState = declaration is null ? MeasurementUnitStates.Unknown : MeasurementUnitStates.Declared;
        var unitLabel = declaration is null ? MeasurementAlgorithm.UnverifiedUnitLabel : MeasurementAlgorithm.DeclaredMillimetreLabel;
        var source = await ReadMeshAsync(ctx.OrgId, asset, ct);
        if (source.IsFailure) return Result<PrecisionSectionResult>.Fail(source.Error);
        var mesh = source.Value;
        MeasurementAabb bounds;
        try { bounds = MeasurementGeometry.Aabb(mesh.Vertices); }
        catch (MeasurementGeometryException ex) { return Result<PrecisionSectionResult>.Fail(Errors.Validation(ex.Message)); }

        var origin = axis switch
        {
            "x" => new MeshPoint((bounds.MinX + bounds.MaxX) / 2, 0, 0),
            "y" => new MeshPoint(0, (bounds.MinY + bounds.MaxY) / 2, 0),
            _ => new MeshPoint(0, 0, (bounds.MinZ + bounds.MaxZ) / 2)
        };
        var normal = axis switch
        {
            "x" => new MeshPoint(1, 0, 0),
            "y" => new MeshPoint(0, 1, 0),
            _ => new MeshPoint(0, 0, 1)
        };
        MeasurementSectionResult result;
        try { result = MeasurementGeometry.Section(mesh, origin, normal); }
        catch (MeasurementGeometryException ex)
        {
            return Result<PrecisionSectionResult>.Fail(Errors.Validation(ex.Message));
        }
        return Result<PrecisionSectionResult>.Ok(new PrecisionSectionResult(
            asset.AssetId, asset.Version, asset.Sha256,
            origin.X, origin.Y, origin.Z, normal.X, normal.Y, normal.Z,
            MeasurementScopes.MeshLocal, unitState,
            unitLabel,
            result.Segments.Count, result.TotalLength, result.Truncated, result.Segments));
    }

    public async Task<Result<PrecisionSurfacePathResult>> ComputeSurfacePathAsync(
        MembershipContext ctx, Guid caseId, Guid assetId,
        double ax, double ay, double az, double bx, double by, double bz,
        CancellationToken ct = default)
    {
        if (!ctx.Has("design.read")) return Result<PrecisionSurfacePathResult>.Fail(Errors.Forbidden());
        var loaded = await LoadContextAsync(ctx, caseId, assetId, ct);
        if (loaded.IsFailure) return Result<PrecisionSurfacePathResult>.Fail(loaded.Error);
        var (_, asset) = loaded.Value;
        var values = new[] { ax, ay, az, bx, by, bz };
        if (values.Any(v => !double.IsFinite(v) || Math.Abs(v) > MaxCoordinate))
            return Result<PrecisionSurfacePathResult>.Fail(Errors.Validation(
                "Surface references must be finite and within the supported range."));
        var source = await ReadMeshAsync(ctx.OrgId, asset, ct);
        if (source.IsFailure) return Result<PrecisionSurfacePathResult>.Fail(source.Error);
        var path = MeasurementGeometry.SurfaceShortestPath(source.Value,
            new MeshPoint(ax, ay, az), new MeshPoint(bx, by, bz));
        if (path is null)
            return Result<PrecisionSurfacePathResult>.Fail(Errors.Validation(
                "No connected path exists between the two references on this mesh."));
        var declaration = await measurements.GetUnitDeclarationAsync(
            ctx.OrgId, asset.AssetId, asset.Version, asset.Sha256, ct);
        var unitState = declaration is null ? MeasurementUnitStates.Unknown : MeasurementUnitStates.Declared;
        var unitLabel = declaration is null ? MeasurementAlgorithm.UnverifiedUnitLabel : MeasurementAlgorithm.DeclaredMillimetreLabel;
        return Result<PrecisionSurfacePathResult>.Ok(new PrecisionSurfacePathResult(
            asset.AssetId, asset.Version, asset.Sha256, path.Length,
            path.Start, path.End, path.StartProjectedToNearestVertex,
            path.EndProjectedToNearestVertex, path.Truncated,
            path.GraphVertexCount, path.GraphEdgeCount,
            MeasurementScopes.MeshLocal, unitState, unitLabel, path.Points));
    }

    public async Task<Result<PrecisionUnitDeclarationDetails>> DeclareUnitAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, string unit, string? note,
        CancellationToken ct = default)
    {
        if (!ctx.Has("design.upload")) return Result<PrecisionUnitDeclarationDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PrecisionUnitDeclarationDetails>.Fail(writable.Error);
        if (!MeasurementUnitCatalog.IsSupported(unit))
            return Result<PrecisionUnitDeclarationDetails>.Fail(Errors.Validation("Only millimetres are supported."));
        var loaded = await LoadContextAsync(ctx, caseId, assetId, ct);
        if (loaded.IsFailure) return Result<PrecisionUnitDeclarationDetails>.Fail(loaded.Error);
        var (_, asset) = loaded.Value;
        var existing = await measurements.GetUnitDeclarationAsync(
            ctx.OrgId, asset.AssetId, asset.Version, asset.Sha256, ct);
        if (existing is not null)
            return Result<PrecisionUnitDeclarationDetails>.Fail(Errors.Conflict(
                "This exact asset version already has a unit declaration."));
        var declaration = new MeasurementUnitDeclaration
        {
            DeclarationId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            AssetId = asset.AssetId,
            AssetVersion = asset.Version,
            SourceSha256 = asset.Sha256,
            Unit = MeasurementUnitCatalog.Millimetres,
            UnitState = MeasurementUnitStates.Declared,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            DeclaredByMembershipId = ctx.MembershipId,
            DeclaredAtUtc = clock.UtcNow
        };
        await measurements.AddUnitDeclarationAsync(declaration, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.precision-unit-declared",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"v{asset.Version}: coordinates declared as {declaration.Unit}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "precision-measurement.unit-declared", "asset", asset.AssetId.ToString(), "success",
            detail: $"v{asset.Version}: {declaration.Unit}", ct: ct);
        return Result<PrecisionUnitDeclarationDetails>.Ok(new PrecisionUnitDeclarationDetails(
            declaration.DeclarationId, declaration.AssetId, declaration.AssetVersion,
            declaration.SourceSha256, declaration.Unit, declaration.UnitState,
            declaration.Note, declaration.DeclaredByMembershipId, declaration.DeclaredAtUtc));
    }

    private async Task<Result<MeshData>> ReadMeshAsync(Guid orgId, DigitalAsset asset, CancellationToken ct)
    {
        if (asset.SizeBytes > MeshLimits.MaxFileBytes)
            return Result<MeshData>.Fail(Errors.Validation("The source exceeds the measurement engine limit."));
        byte[] bytes;
        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, orgId, ct);
            if (opened.IsFailure) return Result<MeshData>.Fail(opened.Error);
            await using var stream = opened.Value.Content;
            var read = await MeshIo.ReadBoundedAsync(stream, (int)MeshLimits.MaxFileBytes, ct);
            if (read.IsFailure) return Result<MeshData>.Fail(read.Error);
            bytes = read.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Storage outage (not a missing key: that is the store's not-found above).
            return Result<MeshData>.Fail(Errors.DependencyUnavailable("file storage"));
        }
        var actualSha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(actualSha, asset.Sha256, StringComparison.OrdinalIgnoreCase))
            return Result<MeshData>.Fail(Errors.Conflict(
                "The stored source no longer matches its recorded SHA-256."));
        try
        {
            var detection = MeshFormatParser.Detect(bytes, asset.FileName);
            if (!detection.Supported)
                return Result<MeshData>.Fail(Errors.Validation(
                    "The server measurement engine does not support this file format."));
            return Result<MeshData>.Ok(MeshFormatParser.Parse(bytes, detection.Format, asset.FileName));
        }
        catch (MeshParseException ex)
        {
            return Result<MeshData>.Fail(Errors.Validation(ex.Message));
        }
    }

    private static Result<string> NormalizeName(string? value, string type)
    {
        var fallback = type switch
        {
            MeasurementTypes.Angle => "Angle",
            MeasurementTypes.Bounds => "Bounding dimensions",
            _ => "Distance"
        };
        var name = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        return name.Length > 80
            ? Result<string>.Fail(Errors.Validation("The name must be 80 characters or fewer."))
            : Result<string>.Ok(name);
    }

    private static string? NormalizeText(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    private static double EffectiveValue(CaseMeasurement m) =>
        m.ResultValue ?? m.DistanceModelUnits;

    private static PrecisionMeasurementSummary ToSummary(CaseMeasurement m, DigitalAsset asset, bool superseded)
    {
        var stale = !string.IsNullOrWhiteSpace(m.SourceSha256) &&
                    (!string.Equals(m.SourceSha256, asset.Sha256, StringComparison.OrdinalIgnoreCase) ||
                     (m.AssetVersion.HasValue && m.AssetVersion.Value != asset.Version));
        var anchors = DeserializeAnchors(m.AnchorsJson);
        return new PrecisionMeasurementSummary(
            m.CaseMeasurementId, m.CaseId, m.AssetId, asset.FileName, m.AssetVersion, m.SourceSha256,
            string.IsNullOrWhiteSpace(m.Type) ? MeasurementTypes.Distance : m.Type,
            string.IsNullOrWhiteSpace(m.Method) ? MeasurementMethods.Euclidean3D : m.Method,
            m.Label, EffectiveValue(m), m.ResultDetailJson,
            string.IsNullOrWhiteSpace(m.UnitState) ? MeasurementUnitStates.Unknown : m.UnitState,
            string.IsNullOrWhiteSpace(m.UnitLabel) ? MeasurementAlgorithm.UnverifiedUnitLabel : m.UnitLabel,
            string.IsNullOrWhiteSpace(m.CoordinateSpace) ? MeasurementScopes.MeshLocal : m.CoordinateSpace,
            m.AlgorithmVersion, m.FeatureKey, m.Note, m.Tooth, anchors,
            DeserializePath(m.PathJson),
            m.CreatedByMembershipId, m.CreatedAtUtc, stale,
            superseded, m.ArchivedAtUtc is not null);
    }

    private static IReadOnlyList<SurfacePathPoint> DeserializePath(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<SurfacePathPoint>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static IReadOnlyList<PrecisionMeasurementAnchor> DeserializeAnchors(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<PrecisionMeasurementAnchor>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
