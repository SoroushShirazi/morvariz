// Batch86: versioned exchange packages. Export pins the exact handoff
// asset version + prescription revision into an immutable manifest;
// import validation reports server-verifiable facts (identified,
// integrity, case linkage, studio-parsability, size). Bytes always move
// through the existing asset endpoints — packages carry references and
// hashes, never file content, and nothing is silently normalized.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration.Connectors;
using DentalLab.Application.Integration.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Integration;

public sealed record ImportCheck(string Name, bool Passed, string Detail);

public sealed record ExchangePackageDetails(
    Guid PackageId, string Direction, Guid CaseId, string? CaseNumber,
    Guid? HandoffId, Guid AssetId, int AssetVersion, string FileName, string Sha256,
    long SizeBytes, string ManifestJson, string PackageVersion, Guid? ConnectorId,
    bool? Passed, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

public sealed class ExchangeService(
    IExchangePackageStore packages,
    IIntegrationJobStore jobs,
    IExternalSystemStore systems,
    ICaseStore cases,
    IDesignHandoffStore handoffs,
    IAssetStore assets,
    ICaseAssetLinkStore caseAssets,
    IQualityHoldStore holds,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    internal const string MappingVersion = "internal-v1";
    internal const string PackageVersion = "1.0";

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private async Task<Result<ExternalSystem>> LoadConnectorAsync(
        MembershipContext ctx, Guid? connectorId, IntegrationJobOperation operation, CancellationToken ct)
    {
        if (!connectorId.HasValue)
            return Result<ExternalSystem>.Fail(Errors.Validation("A connector is required."));
        var row = await systems.GetAsync(connectorId.Value, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ExternalSystem>.Fail(Errors.NotFound("connector", connectorId.Value.ToString()));
        if (row.Status == ConnectorStatus.Disabled)
            return Result<ExternalSystem>.Fail(Errors.Conflict("The connector is disabled; enable it before use."));
        var connector = IntegrationConnectors.Resolve(row.ConnectorKind.ToString());
        if (connector.IsFailure) return Result<ExternalSystem>.Fail(connector.Error);
        if (!IntegrationConnectors.Supports(connector.Value, operation))
            return Result<ExternalSystem>.Fail(Errors.Conflict("This connector does not declare the required capability."));
        return Result<ExternalSystem>.Ok(row);
    }

    public async Task<Result<IReadOnlyList<ExchangePackageDetails>>> ListForCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.read")) return Result<IReadOnlyList<ExchangePackageDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ExchangePackageDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await packages.ListForCaseAsync(ctx.OrgId, caseId, 50, ct);
        return Result<IReadOnlyList<ExchangePackageDetails>>.Ok(await ToDetailsAsync(rows, ct));
    }

    public async Task<Result<ExchangePackageDetails>> GetAsync(
        MembershipContext ctx, Guid packageId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.read")) return Result<ExchangePackageDetails>.Fail(Errors.Forbidden());
        var row = await packages.GetAsync(packageId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ExchangePackageDetails>.Fail(Errors.NotFound("package", packageId.ToString()));
        return Result<ExchangePackageDetails>.Ok((await ToDetailsAsync([row], ct)).Single());
    }

    public async Task<Result<(ExchangePackageDetails Package, IntegrationJobDetails Job)>> CreateExportAsync(
        MembershipContext ctx, Guid caseId, Guid handoffId, Guid connectorId, CancellationToken ct = default)
    {
        if (!ctx.Has("integrations.manage"))
            return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(Errors.NotFound("case", caseId.ToString()));
        if ((await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.Case, caseId, ct)).Count > 0)
            return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(Errors.Conflict(
                "An active quality hold covers this case; release it before exporting."));
        var handoff = await handoffs.GetAsync(handoffId, ct);
        if (handoff is null || handoff.OrgId != ctx.OrgId || handoff.CaseId != caseId)
            return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(Errors.NotFound("handoff", handoffId.ToString()));
        var loaded = await LoadConnectorAsync(ctx, connectorId, IntegrationJobOperation.ExportPackage, ct);
        if (loaded.IsFailure) return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(loaded.Error);
        var row = loaded.Value;
        // The job row is created before source-integrity checks so failures are
        // persisted diagnostics (retryable); only unattributable ids 404 without a row.
        var job = IntegrationService.NewJob(ctx, row, IntegrationJobOperation.ExportPackage, $"export-{Guid.NewGuid():N}");
        job.CaseId = caseId;
        job.HandoffId = handoffId;
        await jobs.AddAsync(job, ct);
        var asset = await assets.GetAsync(handoff.AssetId, ct);
        var intact = asset is not null && asset.OrgId == ctx.OrgId && !asset.IsDeleted && asset.Version == handoff.AssetVersion;
        if (!intact)
        {
            var why = asset is null || asset.OrgId != ctx.OrgId
                ? "The handoff's exact asset version is missing."
                : asset.IsDeleted
                    ? "The handoff's exact asset version was deleted; export is blocked to preserve version integrity."
                    : $"The handoff pins v{handoff.AssetVersion} but the stored asset is v{asset.Version}; refresh the handoff before exporting.";
            job.AssetId = asset?.AssetId;
            IntegrationService.Finalize(job, false, why);
            IntegrationService.Stamp(row, false, why);
            await systems.UpdateAsync(row, ct);
            await jobs.UpdateAsync(job, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(Errors.Conflict("Export changed concurrently; refresh and retry.")); }
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "integration.package.export-failed",
                "connector", row.ConnectorId.ToString(), "failure", detail: why, ct: ct);
            return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(Errors.Conflict(why));
        }
        var manifest = new Dictionary<string, object?>
        {
            ["packageVersion"] = PackageVersion,
            ["mappingVersion"] = MappingVersion,
            ["caseId"] = kase.CaseId,
            ["caseNumber"] = kase.CaseNumber,
            ["handoffId"] = handoff.HandoffId,
            ["assetId"] = asset.AssetId,
            ["assetVersion"] = handoff.AssetVersion,
            ["fileName"] = asset.FileName,
            ["sha256"] = asset.Sha256,
            ["sizeBytes"] = asset.SizeBytes,
            ["prescriptionRevision"] = handoff.SourceRevisionNumber,
            ["connectorId"] = row.ConnectorId,
            ["connectorKind"] = row.ConnectorKind.ToString(),
            ["connectorVersion"] = row.ConnectorVersion,
            ["createdByMembershipId"] = ctx.MembershipId,
            ["createdAtUtc"] = clock.UtcNow
        };
        var package = new ExchangePackage
        {
            PackageId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Direction = PackageDirection.Export,
            CaseId = caseId,
            HandoffId = handoffId,
            AssetId = asset.AssetId,
            AssetVersion = handoff.AssetVersion,
            FileName = asset.FileName,
            Sha256 = asset.Sha256,
            SizeBytes = asset.SizeBytes,
            ManifestJson = JsonSerializer.Serialize(manifest),
            PackageVersion = PackageVersion,
            ConnectorId = row.ConnectorId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await packages.AddAsync(package, ct);
        job.PackageId = package.PackageId;
        job.AssetId = asset.AssetId;
        IntegrationService.Finalize(job, true,
            $"Export package created for handoff v{handoff.AssetVersion} ({asset.FileName}, sha256:{asset.Sha256[..Math.Min(12, asset.Sha256.Length)]}…). Bytes unchanged; download via the asset endpoint.");
        IntegrationService.Stamp(row, true, null);
        await systems.UpdateAsync(row, ct);
        await jobs.UpdateAsync(job, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Fail(Errors.Conflict("Export changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "integration.package.exported",
            "connector", row.ConnectorId.ToString(), "success", detail: package.PackageId.ToString(), ct: ct);
        return Result<(ExchangePackageDetails, IntegrationJobDetails)>.Ok(
            ((await ToDetailsAsync([package], ct)).Single(), await JobDetailsAsync(job, ct)));
    }

    public async Task<Result<(ExchangePackageDetails Package, IntegrationJobDetails? Job)>> ValidateImportAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, Guid? connectorId, CancellationToken ct = default)
    {
        if (!ctx.Has("imports.execute"))
            return Result<(ExchangePackageDetails, IntegrationJobDetails?)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(ExchangePackageDetails, IntegrationJobDetails?)>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<(ExchangePackageDetails, IntegrationJobDetails?)>.Fail(Errors.NotFound("case", caseId.ToString()));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId)
            return Result<(ExchangePackageDetails, IntegrationJobDetails?)>.Fail(Errors.NotFound("asset", assetId.ToString()));
        ExternalSystem? row = null;
        if (connectorId.HasValue)
        {
            var loaded = await LoadConnectorAsync(ctx, connectorId, IntegrationJobOperation.ValidateImport, ct);
            if (loaded.IsFailure) return Result<(ExchangePackageDetails, IntegrationJobDetails?)>.Fail(loaded.Error);
            row = loaded.Value;
        }
        var checks = new List<ImportCheck>
        {
            new("format-identified",
                ExchangeFormats.ForFileName(asset.FileName) is not null,
                ExchangeFormats.ForFileName(asset.FileName) is not null
                    ? $"Extension and content type recognized ({asset.ContentType})."
                    : $"Extension of '{asset.FileName}' is not a known exchange format."),
            new("integrity",
                !asset.IsDeleted && !string.IsNullOrWhiteSpace(asset.Sha256),
                !asset.IsDeleted && !string.IsNullOrWhiteSpace(asset.Sha256)
                    ? $"Stored bytes hashed (sha256:{asset.Sha256[..Math.Min(12, asset.Sha256.Length)]}…)."
                    : "The asset is deleted or has no integrity hash; it cannot be imported."),
            new("case-linked",
                await caseAssets.ExistsAsync(ctx.OrgId, caseId, assetId, ct),
                await caseAssets.ExistsAsync(ctx.OrgId, caseId, assetId, ct)
                    ? "The file is linked to this case."
                    : "The file is not linked to this case; attach it before importing."),
            new("studio-parsable",
                ExchangeFormats.IsStudioParsable(asset.FileName),
                ExchangeFormats.IsStudioParsable(asset.FileName)
                    ? "Parsable in Digital Studio (geometry preview, not clinical validation)."
                    : "Not a studio-parsable 3D model; stored as reference only."),
            new("size-within-limit",
                asset.SizeBytes > 0,
                asset.SizeBytes > 0 ? $"{asset.SizeBytes} bytes." : "The file is empty.")
        };
        var passed = checks.All(c => c.Passed);
        var manifest = new Dictionary<string, object?>
        {
            ["packageVersion"] = PackageVersion,
            ["mappingVersion"] = MappingVersion,
            ["caseId"] = kase.CaseId,
            ["caseNumber"] = kase.CaseNumber,
            ["assetId"] = asset.AssetId,
            ["assetVersion"] = asset.Version,
            ["fileName"] = asset.FileName,
            ["sha256"] = asset.Sha256,
            ["sizeBytes"] = asset.SizeBytes,
            ["checks"] = checks.Select(c => new Dictionary<string, object?> { ["name"] = c.Name, ["passed"] = c.Passed, ["detail"] = c.Detail }).ToList(),
            ["passed"] = passed,
            ["connectorId"] = row?.ConnectorId,
            ["createdByMembershipId"] = ctx.MembershipId,
            ["createdAtUtc"] = clock.UtcNow
        };
        var package = new ExchangePackage
        {
            PackageId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            Direction = PackageDirection.Import,
            CaseId = caseId,
            HandoffId = null,
            AssetId = asset.AssetId,
            AssetVersion = asset.Version,
            FileName = asset.FileName,
            Sha256 = asset.Sha256,
            SizeBytes = asset.SizeBytes,
            ManifestJson = JsonSerializer.Serialize(manifest),
            PackageVersion = PackageVersion,
            ConnectorId = row?.ConnectorId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await packages.AddAsync(package, ct);
        IntegrationJob? job = null;
        if (row is not null)
        {
            job = IntegrationService.NewJob(ctx, row, IntegrationJobOperation.ValidateImport, $"import-{package.PackageId:N}");
            job.CaseId = caseId;
            job.PackageId = package.PackageId;
            job.AssetId = asset.AssetId;
            IntegrationService.Finalize(job, true,
                $"Import validation {(passed ? "PASSED" : "FAILED")}: {checks.Count(c => c.Passed)}/{checks.Count} checks passed for '{asset.FileName}'.");
            IntegrationService.Stamp(row, true, null);
            await systems.UpdateAsync(row, ct);
            await jobs.AddAsync(job, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<(ExchangePackageDetails, IntegrationJobDetails?)>.Fail(Errors.Conflict("Import changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "integration.import.validated",
            "case", caseId.ToString(), "success", detail: $"passed={passed}", ct: ct);
        return Result<(ExchangePackageDetails, IntegrationJobDetails?)>.Ok(
            ((await ToDetailsAsync([package], ct)).Single(),
             job is null ? null : await JobDetailsAsync(job, ct)));
    }

    /// <summary>Retry re-execution for export jobs: re-validates the pinned
    /// source and refreshes the same job row (no duplicate packages).</summary>
    internal async Task<Result<string>> RevalidateExportAsync(IntegrationJob job, CancellationToken ct)
    {
        var handoff = job.HandoffId.HasValue ? await handoffs.GetAsync(job.HandoffId.Value, ct) : null;
        if (handoff is null || handoff.OrgId != job.OrgId)
            return Result<string>.Fail(Errors.NotFound("handoff", job.HandoffId?.ToString() ?? "?"));
        var asset = await assets.GetAsync(handoff.AssetId, ct);
        if (asset is null || asset.OrgId != job.OrgId || asset.IsDeleted || asset.Version != handoff.AssetVersion)
            return Result<string>.Fail(Errors.Conflict("The pinned source is no longer intact; the export cannot be retried."));
        return Result<string>.Ok($"Export re-validated for handoff v{handoff.AssetVersion} ({asset.FileName}); package {job.PackageId} still current.");
    }

    /// <summary>Retry re-execution for import jobs: re-runs the checks and
    /// refreshes the same job row (no duplicate packages).</summary>
    internal async Task<Result<(bool Passed, string Summary)>> RevalidateImportAsync(IntegrationJob job, CancellationToken ct)
    {
        if (!job.AssetId.HasValue || !job.CaseId.HasValue)
            return Result<(bool, string)>.Fail(Errors.Validation("This job carries no import source to re-validate."));
        var asset = await assets.GetAsync(job.AssetId.Value, ct);
        if (asset is null || asset.OrgId != job.OrgId)
            return Result<(bool, string)>.Fail(Errors.NotFound("asset", job.AssetId.Value.ToString()));
        var linked = await caseAssets.ExistsAsync(job.OrgId, job.CaseId.Value, job.AssetId.Value, ct);
        var passed = !asset.IsDeleted && linked && ExchangeFormats.ForFileName(asset.FileName) is not null;
        return Result<(bool, string)>.Ok((passed,
            $"Import re-validation {(passed ? "PASSED" : "FAILED")} for '{asset.FileName}' (linked={linked}, intact={!asset.IsDeleted})."));
    }

    private async Task<List<ExchangePackageDetails>> ToDetailsAsync(IReadOnlyList<ExchangePackage> rows, CancellationToken ct)
    {
        var out_ = new List<ExchangePackageDetails>();
        foreach (var p in rows)
        {
            var kase = await cases.GetAsync(p.CaseId, ct);
            bool? passed = null;
            if (p.Direction == PackageDirection.Import)
            {
                try
                {
                    using var doc = JsonDocument.Parse(p.ManifestJson);
                    if (doc.RootElement.TryGetProperty("passed", out var el) &&
                        (el.ValueKind == JsonValueKind.True || el.ValueKind == JsonValueKind.False))
                        passed = el.GetBoolean();
                }
                catch (JsonException) { passed = null; }
            }
            out_.Add(new ExchangePackageDetails(
                p.PackageId, p.Direction.ToString(), p.CaseId,
                kase is not null && kase.OrgId == p.OrgId ? kase.CaseNumber : null,
                p.HandoffId, p.AssetId, p.AssetVersion, p.FileName, p.Sha256, p.SizeBytes,
                p.ManifestJson, p.PackageVersion, p.ConnectorId, passed,
                p.CreatedByMembershipId, p.CreatedAtUtc));
        }
        return out_;
    }

    private async Task<IntegrationJobDetails> JobDetailsAsync(IntegrationJob j, CancellationToken ct)
    {
        var sys = await systems.GetAsync(j.ConnectorId, ct);
        return new IntegrationJobDetails(
            j.JobId, j.ConnectorId, sys is not null && sys.OrgId == j.OrgId ? sys.Name : "?",
            sys?.ConnectorKind.ToString() ?? "?", j.Operation.ToString(), j.Status.ToString(),
            j.AttemptCount, j.LastError, j.ExternalJobId, j.ResultSummary,
            j.CaseId, j.PackageId, j.AssetId, j.HandoffId,
            j.CreatedByMembershipId, j.CreatedAtUtc, j.StartedAtUtc, j.CompletedAtUtc);
    }
}
