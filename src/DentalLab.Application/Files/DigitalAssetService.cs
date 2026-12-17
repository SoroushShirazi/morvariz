// M07: digital asset workflow (D07 attachments + file platform).
// Security posture:
//   * bytes never enter SQL and never touch a public path (IFileStore generates keys);
//   * every read/write re-checks the caller's org, and cross-org ids are blind 404s;
//   * permissions: assets.read / assets.upload / assets.download / assets.delete;
//   * deletions are soft in SQL (history integrity) and remove bytes once unlinked.
// Versioning (G09-S1) IS implemented here: uploads may supersede one prior asset
// (chain links + denormalized Version, identical-SHA rejected, no auto-attach).
// 3D preview processing is NOT implemented and is not claimed: the asset
// row already carries sha256 + content type so a later preview slice can build on it.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Files;

public sealed record AssetDetails(
    Guid AssetId, Guid OrgId, string FileName, string ContentType, long SizeBytes,
    string Sha256, DateTimeOffset CreatedAtUtc, Guid UploadedByMembershipId,
    int Version, Guid? SupersedesAssetId);

/// <summary>Batch106: case-scoped asset read model. Flat like the previous
/// contract (additive `Role` field) so existing file UIs keep working; the
/// role is the scan role of this caseâ†”asset link (null = unassigned).</summary>
public sealed record CaseAssetDetails(
    Guid AssetId, Guid OrgId, string FileName, string ContentType, long SizeBytes,
    string Sha256, DateTimeOffset CreatedAtUtc, Guid UploadedByMembershipId,
    int Version, Guid? SupersedesAssetId, string? Role);

public sealed record AssetSearchItem(AssetDetails Asset, IReadOnlyList<Guid> CaseIds);

public sealed record AssetSearchPage(IReadOnlyList<AssetSearchItem> Items, int Total);

public sealed record DownloadedAsset(Stream Content, string FileName, string ContentType, long SizeBytes);

public sealed class DigitalAssetService(
    IFileStore files,
    IAssetStore assets,
    ICaseAssetLinkStore links,
    ICaseStore cases,
    ICaseHistoryStore history,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<AssetDetails>> UploadAsync(
        MembershipContext ctx, string fileName, string contentType, long declaredSize,
        Stream content, Guid? caseId, CancellationToken ct = default,
        Guid? supersedesAssetId = null)
    {
        if (!ctx.Has("assets.upload")) return Result<AssetDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AssetDetails>.Fail(writable.Error);

        var basic = CheckUploadBasics(fileName, contentType, declaredSize);
        if (basic.IsFailure) return Result<AssetDetails>.Fail(basic.Error);

        if (caseId.HasValue)
        {
            var target = await cases.GetAsync(caseId.Value, ct);
            if (target is null || target.OrgId != ctx.OrgId)
                return Result<AssetDetails>.Fail(Errors.NotFound("case", caseId.Value.ToString()));
        }

        // G09-S1: version chain head checks (blind 404s, same posture as every read).
        DigitalAsset? superseded = null;
        if (supersedesAssetId.HasValue)
        {
            superseded = await assets.GetAsync(supersedesAssetId.Value, ct);
            if (superseded is null || superseded.OrgId != ctx.OrgId || superseded.IsDeleted)
                return Result<AssetDetails>.Fail(Errors.NotFound("asset", supersedesAssetId.Value.ToString()));
        }

        return await StoreNewAssetAsync(ctx, fileName, contentType, declaredSize, content,
            caseId, superseded, "asset.uploaded", portalVisible: false, ct);
    }

    /// <summary>Module 03: clinic prescription attachment upload. Reuses the
    /// same hardened store pipeline (allowlist/size/sniffing/tenant key) but
    /// the asset is not linked to a case until the prescription is submitted.</summary>
    public async Task<Result<AssetDetails>> UploadPrescriptionAssetAsync(
        MembershipContext ctx, string fileName, string contentType, long declaredSize,
        Stream content, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || !ctx.Has("portal.orders.create") || ctx.PortalClinicId is null)
            return Result<AssetDetails>.Fail(Errors.Forbidden(
                "Prescription attachments require a clinic-scoped ordering membership."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AssetDetails>.Fail(writable.Error);
        var basic = CheckUploadBasics(fileName, contentType, declaredSize);
        if (basic.IsFailure) return Result<AssetDetails>.Fail(basic.Error);
        return await StoreNewAssetAsync(ctx, fileName, contentType, declaredSize, content,
            caseId: null, superseded: null, "portal.prescription-file-uploaded", portalVisible: false, ct);
    }

    /// <summary>G06-S4: clinic file upload through the dentist portal. Same
    /// hardened store pipeline (allowlist, byte cap, signature sniffing,
    /// tenant-keyed keys), but scoped to the caller's clinic, always attached
    /// to one working case, never a version supersede, and audited distinctly.</summary>
    public async Task<Result<AssetDetails>> UploadPortalAsync(
        MembershipContext ctx, Guid caseId, string fileName, string contentType, long declaredSize,
        Stream content, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result<AssetDetails>.Fail(Errors.Forbidden("Portal uploads require a clinic-scoped membership."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<AssetDetails>.Fail(writable.Error);

        var basic = CheckUploadBasics(fileName, contentType, declaredSize);
        if (basic.IsFailure) return Result<AssetDetails>.Fail(basic.Error);

        var target = await cases.GetAsync(caseId, ct);
        if (target is null || target.OrgId != ctx.OrgId || target.ClinicId != ctx.PortalClinicId)
            return Result<AssetDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (target.Status is CaseStatus.Completed or CaseStatus.Cancelled or CaseStatus.Rejected)
            return Result<AssetDetails>.Fail(Errors.Conflict(
                $"Only working cases accept new files (current: {target.Status})."));

        return await StoreNewAssetAsync(ctx, fileName, contentType, declaredSize, content,
            caseId, superseded: null, "portal.asset-uploaded", portalVisible: true, ct);
    }

    private static Result CheckUploadBasics(string fileName, string contentType, long declaredSize)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return Result.Fail(Errors.Validation("A file name is required."));
        if (string.IsNullOrWhiteSpace(contentType))
            return Result.Fail(Errors.Validation("A content type is required."));
        if (declaredSize <= 0)
            return Result.Fail(Errors.Validation("The uploaded file is empty."));
        return Result.Ok();
    }

    /// <summary>Shared storeâ†’rowâ†’linkâ†’eventâ†’audit tail (single hardened path for
    /// lab and portal uploads). Never call without the caller's own gates.</summary>
    private async Task<Result<AssetDetails>> StoreNewAssetAsync(
        MembershipContext ctx, string fileName, string contentType, long declaredSize,
        Stream content, Guid? caseId, DigitalAsset? superseded, string auditAction,
        bool portalVisible, CancellationToken ct)
    {
        // The store enforces the allowlist, the byte cap, and signature sniffing before commit.
        // A write-side storage failure is 503 (dependency), never a masked success or 5xx leak.
        StoredFile bytes;
        try
        {
            var stored = await files.StoreAsync(content, contentType, fileName, ctx.OrgId, ct);
            if (stored.IsFailure) return Result<AssetDetails>.Fail(stored.Error);
            bytes = stored.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result<AssetDetails>.Fail(Errors.DependencyUnavailable("file storage"));
        }

        if (superseded is not null)
        {
            // An identical re-upload is not a new version — reject before writing any row.
            if (string.Equals(bytes.Sha256, superseded.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                await files.DeleteAsync(bytes.Key, ctx.OrgId, ct);
                return Result<AssetDetails>.Fail(Errors.Conflict(
                    "This file is identical to the version it would supersede."));
            }
            // Chains only: a version that already has a successor cannot gain a second one.
            if (await assets.HasSuccessorAsync(ctx.OrgId, superseded.AssetId, ct))
            {
                await files.DeleteAsync(bytes.Key, ctx.OrgId, ct);
                return Result<AssetDetails>.Fail(Errors.Conflict(
                    "This version already has a newer version."));
            }
        }

        var asset = new DigitalAsset
        {
            OrgId = ctx.OrgId,
            FileName = FileNameSanitizer.Sanitize(fileName),
            ContentType = bytes.ContentType,
            SizeBytes = bytes.SizeBytes,
            Sha256 = bytes.Sha256,
            StorageKey = bytes.Key,
            UploadedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            SupersedesAssetId = superseded?.AssetId,
            Version = (superseded?.Version ?? 0) + 1
        };
        await assets.AddAsync(asset, ct);

        if (caseId.HasValue)
        {
            await links.AddAsync(new CaseAssetLink
            {
                OrgId = ctx.OrgId,
                CaseId = caseId.Value,
                AssetId = asset.AssetId,
                PortalVisible = portalVisible,
                CreatedAtUtc = clock.UtcNow,
                CreatedByMembershipId = ctx.MembershipId
            }, ct);
        }

        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            // SQL rejected the row: do not leave orphan bytes behind.
            await files.DeleteAsync(bytes.Key, ctx.OrgId, ct);
            return Result<AssetDetails>.Fail(Errors.Conflict("The file could not be saved; retry the upload."));
        }

        if (caseId.HasValue)
        {
            await history.AddEventAsync(new CaseEvent
            {
                OrgId = ctx.OrgId,
                CaseId = caseId.Value,
                Action = "case.asset-attached",
                ActorMembershipId = ctx.MembershipId,
                Detail = asset.FileName,
                CreatedAtUtc = clock.UtcNow
            }, ct);
            await uow.SaveChangesAsync(ct);
        }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), auditAction,
            "asset", asset.AssetId.ToString(), "success",
            detail: $"{asset.FileName} ({asset.SizeBytes} bytes)", ct: ct);
        return Result<AssetDetails>.Ok(ToDetails(asset));
    }

    public async Task<Result<IReadOnlyList<CaseAssetDetails>>> ListForCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<IReadOnlyList<CaseAssetDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<CaseAssetDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await links.ListAssetsForCaseAsync(ctx.OrgId, caseId, ct);
        var linkRows = await links.ListLinksAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<CaseAssetDetails>>.Ok(rows.Select(a =>
        {
            var d = ToDetails(a);
            return new CaseAssetDetails(
                d.AssetId, d.OrgId, d.FileName, d.ContentType, d.SizeBytes,
                d.Sha256, d.CreatedAtUtc, d.UploadedByMembershipId,
                d.Version, d.SupersedesAssetId,
                linkRows.FirstOrDefault(l => l.AssetId == a.AssetId)?.Role);
        }).ToList());
    }

    /// <summary>Org-wide asset search for the Asset Library (read-only).
    /// All filters are optional; unknown sort fields and inverted ranges are
    /// rejected; LIKE wildcards are stripped from the name query so a literal
    /// search can never widen into a pattern match.</summary>
    public async Task<Result<AssetSearchPage>> SearchAsync(
        MembershipContext ctx, Guid? caseId, string? q, string? contentType,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        string? sort, bool desc, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<AssetSearchPage>.Fail(Errors.Forbidden());
        if (page <= 0) page = 1;
        if (pageSize is < 1 or > 200) pageSize = 50;
        var nameQuery = (q ?? string.Empty).Trim();
        if (nameQuery.Length > 100)
            return Result<AssetSearchPage>.Fail(Errors.Validation("Search text must be 100 characters or fewer."));
        nameQuery = new string([.. nameQuery.Where(c => c != '%' && c != '_' && c != '[' && c != '^')]);
        if (nameQuery.Length == 0) nameQuery = string.Empty;
        var typeFilter = (contentType ?? string.Empty).Trim();
        if (typeFilter.Length > 100)
            return Result<AssetSearchPage>.Fail(Errors.Validation("Content type must be 100 characters or fewer."));
        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
            return Result<AssetSearchPage>.Fail(Errors.Validation("The start date must be before the end date."));
        var sortKey = (sort ?? "createdAtUtc").Trim();
        if (sortKey is not ("createdAtUtc" or "fileName" or "sizeBytes"))
            return Result<AssetSearchPage>.Fail(Errors.Validation("Unknown sort field (createdAtUtc, fileName, sizeBytes)."));

        var result = await assets.SearchAsync(new AssetSearchQuery(
            ctx.OrgId, caseId,
            string.IsNullOrEmpty(nameQuery) ? null : nameQuery,
            string.IsNullOrEmpty(typeFilter) ? null : typeFilter,
            fromUtc, toUtc, sortKey, desc, page, pageSize), ct);
        var refs = await links.ListCaseRefsAsync(
            ctx.OrgId, result.Items.Select(a => a.AssetId).ToList(), ct);
        return Result<AssetSearchPage>.Ok(new AssetSearchPage(
            result.Items.Select(a => new AssetSearchItem(
                ToDetails(a),
                refs.Where(r => r.AssetId == a.AssetId).Select(r => r.CaseId).ToList())).ToList(),
            result.Total));
    }

    public async Task<Result<AssetDetails>> GetAsync(
        MembershipContext ctx, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.read")) return Result<AssetDetails>.Fail(Errors.Forbidden());
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<AssetDetails>.Fail(Errors.NotFound("asset", assetId.ToString()));
        return Result<AssetDetails>.Ok(ToDetails(asset));
    }

    public async Task<Result<DownloadedAsset>> DownloadAsync(
        MembershipContext ctx, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.download")) return Result<DownloadedAsset>.Fail(Errors.Forbidden());
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("asset", assetId.ToString()));

        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, ctx.OrgId, ct);
            // Missing key or tenant-prefix mismatch is the store's blind not-found; genuine
            // storage failures are 503 and never echo paths, keys, or exception text.
            if (opened.IsFailure) return Result<DownloadedAsset>.Fail(opened.Error);
            var file = opened.Value;
            return Result<DownloadedAsset>.Ok(
                new DownloadedAsset(file.Content, asset.FileName, asset.ContentType, asset.SizeBytes));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result<DownloadedAsset>.Fail(Errors.DependencyUnavailable("file storage"));
        }
    }

    public async Task<Result<IReadOnlyList<AssetDetails>>> ListPortalAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result<IReadOnlyList<AssetDetails>>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != ctx.PortalClinicId)
            return Result<IReadOnlyList<AssetDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        // Feature 37 (M115): portal-visible links only — lab-internal files stay hidden.
        var rows = await links.ListPortalAssetsForCaseAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<AssetDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<DownloadedAsset>> DownloadPortalAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result<DownloadedAsset>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != ctx.PortalClinicId)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("case", caseId.ToString()));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("asset", assetId.ToString()));
        // Feature 37 (M115): portal downloads require an explicitly shared link.
        var link = await links.GetLinkAsync(ctx.OrgId, kase.CaseId, asset.AssetId, ct);
        if (link is null || !link.PortalVisible)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("asset", assetId.ToString()));

        try
        {
            var opened = await files.OpenReadAsync(asset.StorageKey, ctx.OrgId, ct);
            // Missing key or tenant-prefix mismatch is the store's blind not-found; genuine
            // storage failures are 503 and never echo paths, keys, or exception text.
            if (opened.IsFailure) return Result<DownloadedAsset>.Fail(opened.Error);
            var file = opened.Value;
            return Result<DownloadedAsset>.Ok(
                new DownloadedAsset(file.Content, asset.FileName, asset.ContentType, asset.SizeBytes));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result<DownloadedAsset>.Fail(Errors.DependencyUnavailable("file storage"));
        }
    }

    public async Task<Result> DeleteAsync(MembershipContext ctx, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.delete")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("asset", assetId.ToString()));
        if (asset.IsDeleted) return Result.Ok();

        // Bytes are removed first: a metadata row that still says "available" must never point
        // at a missing object, and a missing object must never be downloadable.
        var removed = await files.DeleteAsync(asset.StorageKey, ctx.OrgId, ct);
        if (removed.IsFailure) return Result.Fail(removed.Error);

        asset.IsDeleted = true;
        asset.DeletedAtUtc = clock.UtcNow;
        await assets.UpdateAsync(asset, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "asset.deleted",
            "asset", assetId.ToString(), "success", detail: asset.FileName, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> AttachAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, string? role = null, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.upload")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        role = BlankToNull(role);
        if (role is not null && !AssetScanRole.IsSupported(role))
            return Result.Fail(Errors.Validation(
                $"Unknown scan role '{role}'. Use one of: {string.Join(", ", AssetScanRole.All)}."));
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result.Fail(Errors.NotFound("asset", assetId.ToString()));
        if (await links.ExistsAsync(ctx.OrgId, caseId, assetId, ct))
            return Result.Fail(Errors.Conflict("This file is already attached to the case."));

        await links.AddAsync(new CaseAssetLink
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            AssetId = assetId,
            Role = role,
            CreatedAtUtc = clock.UtcNow,
            CreatedByMembershipId = ctx.MembershipId
        }, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.asset-attached",
            ActorMembershipId = ctx.MembershipId,
            Detail = asset.FileName,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "asset.attached",
            "case", caseId.ToString(), "success", detail: asset.FileName, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> DetachAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.upload")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        if (!await links.ExistsAsync(ctx.OrgId, caseId, assetId, ct))
            return Result.Fail(Errors.NotFound("attachment", assetId.ToString()));

        await links.RemoveAsync(ctx.OrgId, caseId, assetId, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.asset-detached",
            ActorMembershipId = ctx.MembershipId,
            Detail = assetId.ToString(),
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "asset.detached",
            "case", caseId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    /// <summary>Batch106: assigns (or clears, when null/blank) the scan role of
    /// an existing caseâ†”asset link. The asset row is never touched; the role is
    /// an explicit human decision recorded in the audit trail.</summary>
    public async Task<Result> SetLinkRoleAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, string? role, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.upload")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        role = BlankToNull(role);
        if (role is not null && !AssetScanRole.IsSupported(role))
            return Result.Fail(Errors.Validation(
                $"Unknown scan role '{role}'. Use one of: {string.Join(", ", AssetScanRole.All)}."));
        var link = await links.GetLinkAsync(ctx.OrgId, caseId, assetId, ct);
        if (link is null)
            return Result.Fail(Errors.NotFound("attachment", assetId.ToString()));
        link.Role = role;
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("The attachment changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "asset.role-set",
            "case", caseId.ToString(), "success", detail: role ?? "(cleared)", ct: ct);
        return Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static AssetDetails ToDetails(DigitalAsset a) => new(
        a.AssetId, a.OrgId, a.FileName, a.ContentType, a.SizeBytes, a.Sha256,
        a.CreatedAtUtc, a.UploadedByMembershipId, a.Version, a.SupersedesAssetId);

    // Feature 37 (M115): explicit, audited portal visibility on a case asset link.
    public async Task<Result> SetPortalVisibilityAsync(
        MembershipContext ctx, Guid caseId, Guid assetId, bool visible, CancellationToken ct = default)
    {
        if (!ctx.Has("assets.share"))
            return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase == null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset == null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result.Fail(Errors.NotFound("asset", assetId.ToString()));
        var link = await links.GetLinkAsync(ctx.OrgId, caseId, assetId, ct);
        if (link == null)
            return Result.Fail(Errors.NotFound("asset", assetId.ToString()));
        if (link.PortalVisible == visible) return Result.Ok();
        link.PortalVisible = visible;
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            visible ? "asset.portal-shared" : "asset.portal-hidden", "case", caseId.ToString(),
            "success", asset.FileName, null, null, ct);
        return Result.Ok();
    }
}
