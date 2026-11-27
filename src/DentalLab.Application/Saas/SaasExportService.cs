// Batch96: scoped tenant export/offboarding. Manifests record what was
// requested and what happened; they never contain another org's data and
// never delete anything. Deletion, if ever lawful, is a separate human
// decision outside this service (documented as blocked by default).

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas;

public sealed record ExportManifestDetails(
    Guid ExportId, Guid OrgId, string Scope, string Format, string Status,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? CompletedAtUtc,
    string? ResultSummary, string? IntegrityHash);

public sealed class SaasExportService(
    IExportManifestStore exports,
    ITenantRegistryStore registries,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static readonly string[] AllowedScopes =
        ["profile", "memberships", "clinics", "cases", "assets", "production", "quality", "inventory", "finance", "shipments", "documents"];

    private async Task<Result> EnsureWritableAsync(MembershipContext ctx, CancellationToken ct)
    {
        if (!ctx.Has("saas.manage")) return Result.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        return org.Status == OrgStatus.Archived
            ? Result.Fail(Errors.Forbidden("Archived organizations cannot start new exports."))
            : Result.Ok();
    }

    public async Task<Result<IReadOnlyList<ExportManifestDetails>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<IReadOnlyList<ExportManifestDetails>>.Fail(Errors.Forbidden());
        var rows = await exports.ListByOrgAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<ExportManifestDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<ExportManifestDetails>> RequestAsync(
        MembershipContext ctx, string scope, string format, CancellationToken ct = default)
    {
        var writable = await EnsureWritableAsync(ctx, ct);
        if (writable.IsFailure) return Result<ExportManifestDetails>.Fail(writable.Error!);
        scope = (scope ?? string.Empty).Trim().ToLowerInvariant();
        if (!AllowedScopes.Contains(scope, StringComparer.Ordinal))
            return Result<ExportManifestDetails>.Fail(Errors.Validation(
                $"Scope must be one of: {string.Join(", ", AllowedScopes)}."));
        format = string.IsNullOrWhiteSpace(format) ? "json" : format.Trim().ToLowerInvariant();
        if (format is not ("json" or "csv"))
            return Result<ExportManifestDetails>.Fail(Errors.Validation("Format must be json or csv."));

        var row = new TenantExportManifest
        {
            OrgId = ctx.OrgId,
            Scope = scope,
            Format = format,
            Status = ExportManifestStatus.Requested,
            RequestedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await exports.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ExportManifestDetails>.Fail(Errors.Conflict("Export changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "export.requested",
            "export", row.ExportId.ToString(), "success", detail: $"{scope}.{format}", ct: ct);
        return Result<ExportManifestDetails>.Ok(ToDetails(row));
    }

    /// <summary>Marks a manifest Ready with a caller-computed summary + hash.
    /// The service never reads customer content here: the summary/hash are
    /// recorded verbatim from the authorized export job (see export doc).</summary>
    public async Task<Result<ExportManifestDetails>> MarkReadyAsync(
        MembershipContext ctx, Guid exportId, string summary, string integrityHash, CancellationToken ct = default)
    {
        var writable = await EnsureWritableAsync(ctx, ct);
        if (writable.IsFailure) return Result<ExportManifestDetails>.Fail(writable.Error!);
        var row = await exports.GetAsync(exportId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ExportManifestDetails>.Fail(Errors.NotFound("export", exportId.ToString()));
        if (row.Status is not (ExportManifestStatus.Requested or ExportManifestStatus.Preparing))
            return Result<ExportManifestDetails>.Fail(Errors.Conflict($"Export is {row.Status}; only Requested/Preparing can become Ready."));
        if (summary.Length > 1000)
            return Result<ExportManifestDetails>.Fail(Errors.Validation("Summary is limited to 1000 characters."));
        row.Status = ExportManifestStatus.Ready;
        row.ResultSummary = summary;
        row.IntegrityHash = integrityHash.Length > 128 ? integrityHash[..128] : integrityHash;
        row.CompletedAtUtc = clock.UtcNow;
        await exports.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ExportManifestDetails>.Fail(Errors.Conflict("Export changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "export.ready",
            "export", exportId.ToString(), "success", ct: ct);
        return Result<ExportManifestDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<ExportManifestDetails>> CancelAsync(
        MembershipContext ctx, Guid exportId, CancellationToken ct = default)
    {
        var writable = await EnsureWritableAsync(ctx, ct);
        if (writable.IsFailure) return Result<ExportManifestDetails>.Fail(writable.Error!);
        var row = await exports.GetAsync(exportId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<ExportManifestDetails>.Fail(Errors.NotFound("export", exportId.ToString()));
        if (row.Status is ExportManifestStatus.Delivered or ExportManifestStatus.Cancelled)
            return Result<ExportManifestDetails>.Fail(Errors.Conflict($"Export is already {row.Status}."));
        row.Status = ExportManifestStatus.Cancelled;
        row.CompletedAtUtc = clock.UtcNow;
        await exports.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<ExportManifestDetails>.Fail(Errors.Conflict("Export changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "export.cancelled",
            "export", exportId.ToString(), "success", ct: ct);
        return Result<ExportManifestDetails>.Ok(ToDetails(row));
    }

    /// <summary>Offboarding request: moves the registry to Offboarding without
    /// touching customer rows. Deactivation/archive/deletion stay separate
    /// human decisions (never automatic).</summary>
    public async Task<Result> RequestOffboardingAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var writable = await EnsureWritableAsync(ctx, ct);
        if (writable.IsFailure) return writable;
        var reg = await registries.GetAsync(ctx.OrgId, ct);
        if (reg is null) return Result.Fail(Errors.NotFound("tenant", ctx.OrgId.ToString()));
        reg.LifecycleState = TenantLifecycle.Offboarding;
        reg.OffboardingState = "Requested";
        reg.ConfigRevision++;
        await registries.UpdateAsync(reg, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result.Fail(Errors.Conflict("Tenant changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "tenant.offboarding-requested",
            "tenant", ctx.OrgId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public static string IntegrityOf(Guid orgId, string scope, DateTimeOffset createdAtUtc)
    {
        var raw = $"{orgId:N}:{scope}:{createdAtUtc:O}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }

    private static ExportManifestDetails ToDetails(TenantExportManifest r) => new(
        r.ExportId, r.OrgId, r.Scope, r.Format, r.Status, r.CreatedAtUtc,
        r.CompletedAtUtc, r.ResultSummary, r.IntegrityHash);
}
