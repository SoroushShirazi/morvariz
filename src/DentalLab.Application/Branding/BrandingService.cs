// Feature 40: organization branding application service.
// Draft + atomic publish (immutable snapshot versions), server-side
// validation (hex, contrast, assets, lengths), clinic-safe public views.
// No branding state is ever trusted from the client: ownership, asset
// refs and versions are re-checked here on every mutation.

using DentalLab.Application.Audit;
using DentalLab.Application.Branding.Ports;
using DentalLab.Application.Files;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Branding;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Branding;

public sealed record BrandingLogoRef(Guid AssetId, string FileName, string ContentType);

public sealed record BrandingDraftView(
    Guid OrgId, string DisplayName, string? ShortName, string? WelcomeText,
    BrandingLogoRef? PrimaryLogo, BrandingLogoRef? DarkLogo,
    BrandingLogoRef? CompactLogo, BrandingLogoRef? Favicon,
    string? PrimaryColor, string? SecondaryColor, string? AccentColor,
    string ThemeMode, string? EmailDisplayName, string? EmailFooterText,
    bool EmailUseBrandAccent, int DraftVersion, int PublishedVersion,
    DateTimeOffset UpdatedAtUtc);

public sealed record PublishedBrandingView(
    Guid OrgId, string DisplayName, string? ShortName, string? WelcomeText,
    BrandingLogoRef? PrimaryLogo, BrandingLogoRef? DarkLogo,
    BrandingLogoRef? CompactLogo, BrandingLogoRef? Favicon,
    string? PrimaryColor, string? SecondaryColor, string? AccentColor,
    string ThemeMode, string? EmailDisplayName, string? EmailFooterText,
    bool EmailUseBrandAccent, int Version, DateTimeOffset PublishedAtUtc,
    bool IsFallback);

public sealed record BrandingValidationIssue(
    string Field, string Severity, string Code, string Message, string? Suggestion);

public sealed record BrandingValidationResult(
    IReadOnlyList<BrandingValidationIssue> Errors,
    IReadOnlyList<BrandingValidationIssue> Warnings,
    bool CanPublish);

public sealed record UpdateBrandingDraftInput(
    string? DisplayName, string? ShortName, string? WelcomeText,
    Guid? PrimaryLogoAssetId, Guid? DarkLogoAssetId,
    Guid? CompactLogoAssetId, Guid? FaviconAssetId,
    string? PrimaryColor, string? SecondaryColor, string? AccentColor,
    string? ThemeMode, string? EmailDisplayName, string? EmailFooterText,
    bool? EmailUseBrandAccent, int ExpectedDraftVersion);

/// <summary>Deployment-controlled branding switches (appsettings "Branding").
/// CustomDomainActivationEnabled stays false until TLS/reverse-proxy
/// automation exists; the lifecycle is honest about that.</summary>
public sealed class BrandingOptions
{
    public bool CustomDomainActivationEnabled { get; set; }
    public string? PublicPortalBaseUrl { get; set; }
    public string[] ReservedHosts { get; set; } = [];
}

public sealed class BrandingService(
    IOrganizationBrandingStore brands,
    IAssetStore assets,
    IFileStore files,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    DigitalAssetService assetService,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOptions<BrandingOptions> options)
{
    private static readonly string[] LogoContentTypes = ["image/png", "image/jpeg"];
    private const long MaxLogoBytes = 2 * 1024 * 1024;

    private static bool IsStaff(MembershipContext ctx) => ctx.PortalClinicId is null;

    private async Task<Result<Organization>> EnsureOrgAsync(MembershipContext ctx, CancellationToken ct)
    {
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<Organization>.Fail(Errors.Forbidden(
                "This organization is not available; contact the laboratory."));
        return Result<Organization>.Ok(org);
    }

    private async Task<Result<Organization>> RequireOrgAsync(MembershipContext ctx, CancellationToken ct)
    {
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.Status != MembershipStatus.Active
            || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
            return Result<Organization>.Fail(Errors.AuthenticationFailed());
        return await EnsureOrgAsync(ctx, ct);
    }

    private async Task<Result> RequireStaffAsync(MembershipContext ctx, string permission, CancellationToken ct)
    {
        if (!ctx.Has(permission) || !IsStaff(ctx)) return Result.Fail(Errors.Forbidden());
        var org = await RequireOrgAsync(ctx, ct);
        return org.IsFailure ? Result.Fail(org.Error) : Result.Ok();
    }

    private async Task<Result> RequirePortalAsync(MembershipContext ctx, CancellationToken ct)
    {
        if (!ctx.Has("portal.read") || !ctx.PortalClinicId.HasValue)
            return Result.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var org = await RequireOrgAsync(ctx, ct);
        return org.IsFailure ? Result.Fail(org.Error) : Result.Ok();
    }

    private async Task<Result> RequireAsync(MembershipContext ctx, string permission, bool write, CancellationToken ct)
    {
        // Staff-only surface: portal principals never satisfy this, even for
        // reads (write flag retained for call-site intent). Portal branding
        // access goes through RequirePortalAsync.
        _ = write;
        return await RequireStaffAsync(ctx, permission, ct);
    }

    private async Task<OrganizationBranding> GetOrCreateDraftAsync(
        MembershipContext ctx, Organization org, CancellationToken ct)
    {
        var existing = await brands.GetByOrgAsync(ctx.OrgId, ct);
        if (existing is not null) return existing;
        var draft = new OrganizationBranding
        {
            BrandingId = Guid.NewGuid(), OrgId = ctx.OrgId,
            DisplayName = org.LegalName, ThemeMode = BrandingThemeModes.System,
            DraftVersion = 1, UpdatedAtUtc = clock.UtcNow,
            UpdatedByMembershipId = ctx.MembershipId
        };
        await brands.AddBrandingAsync(draft, ct);
        await uow.SaveChangesAsync(ct);
        return draft;
    }

    private async Task<BrandingLogoRef?> ToLogoRefAsync(
        MembershipContext ctx, Guid? assetId, CancellationToken ct)
    {
        if (assetId is not { } id) return null;
        var asset = await assets.GetAsync(id, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted) return null;
        return new BrandingLogoRef(asset.AssetId, asset.FileName, asset.ContentType);
    }

    private async Task<BrandingDraftView> ToDraftViewAsync(
        MembershipContext ctx, OrganizationBranding b, CancellationToken ct) => new(
        b.OrgId, b.DisplayName, b.ShortName, b.WelcomeText,
        await ToLogoRefAsync(ctx, b.PrimaryLogoAssetId, ct),
        await ToLogoRefAsync(ctx, b.DarkLogoAssetId, ct),
        await ToLogoRefAsync(ctx, b.CompactLogoAssetId, ct),
        await ToLogoRefAsync(ctx, b.FaviconAssetId, ct),
        b.PrimaryColor, b.SecondaryColor, b.AccentColor, b.ThemeMode,
        b.EmailDisplayName, b.EmailFooterText, b.EmailUseBrandAccent,
        b.DraftVersion, b.PublishedVersion, b.UpdatedAtUtc);

    private static PublishedBrandingView ToPublishedView(OrganizationBrandingPublication p, bool fallback) => new(
        p.OrgId, p.DisplayName, p.ShortName, p.WelcomeText,
        p.PrimaryLogoAssetId is { } a ? new BrandingLogoRef(a, string.Empty, string.Empty) : null,
        p.DarkLogoAssetId is { } b ? new BrandingLogoRef(b, string.Empty, string.Empty) : null,
        p.CompactLogoAssetId is { } c ? new BrandingLogoRef(c, string.Empty, string.Empty) : null,
        p.FaviconAssetId is { } d ? new BrandingLogoRef(d, string.Empty, string.Empty) : null,
        p.PrimaryColor, p.SecondaryColor, p.AccentColor, p.ThemeMode,
        p.EmailDisplayName, p.EmailFooterText, p.EmailUseBrandAccent,
        p.Version, p.PublishedAtUtc, fallback);

    public async Task<Result<BrandingDraftView>> GetDraftAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, "branding.read", write: false, ct);
        if (gate.IsFailure) return Result<BrandingDraftView>.Fail(gate.Error);
        var org = (await EnsureOrgAsync(ctx, ct)).Value!;
        return Result<BrandingDraftView>.Ok(await ToDraftViewAsync(ctx,
            await GetOrCreateDraftAsync(ctx, org, ct), ct));
    }

    public async Task<Result<BrandingDraftView>> UpdateDraftAsync(
        MembershipContext ctx, UpdateBrandingDraftInput input, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, "branding.manage", write: true, ct);
        if (gate.IsFailure) return Result<BrandingDraftView>.Fail(gate.Error);
        var org = (await EnsureOrgAsync(ctx, ct)).Value!;
        var draft = await GetOrCreateDraftAsync(ctx, org, ct);
        if (input.ExpectedDraftVersion != draft.DraftVersion)
            return Result<BrandingDraftView>.Fail(Errors.Conflict(
                "The branding draft changed concurrently; reload and retry."));

        if (input.DisplayName is not null)
        {
            var name = input.DisplayName.Trim();
            if (name.Length is < 1 or > BrandingRules.DisplayNameMax)
                return Result<BrandingDraftView>.Fail(Errors.Validation(
                    $"Display name must be 1-{BrandingRules.DisplayNameMax} characters."));
            draft.DisplayName = name;
        }
        if (input.ShortName is not null)
        {
            var s = input.ShortName.Trim();
            if (s.Length > BrandingRules.ShortNameMax)
                return Result<BrandingDraftView>.Fail(Errors.Validation(
                    $"Short name must be at most {BrandingRules.ShortNameMax} characters."));
            draft.ShortName = s.Length == 0 ? null : s;
        }
        if (input.WelcomeText is not null)
        {
            var w = input.WelcomeText.Trim();
            if (w.Length > BrandingRules.WelcomeTextMax)
                return Result<BrandingDraftView>.Fail(Errors.Validation(
                    $"Welcome text must be at most {BrandingRules.WelcomeTextMax} characters."));
            draft.WelcomeText = w.Length == 0 ? null : w;
        }
        foreach (var (field, value) in new (string, string?)[]
            { ("primaryColor", input.PrimaryColor), ("secondaryColor", input.SecondaryColor), ("accentColor", input.AccentColor) })
        {
            if (value is null) continue;
            var v = value.Trim();
            if (v.Length == 0) { SetColor(draft, field, null); continue; }
            if (!BrandingRules.IsHexColor(v))
                return Result<BrandingDraftView>.Fail(Errors.Validation(
                    $"{field} must be a #rrggbb hex color."));
            SetColor(draft, field, BrandingRules.NormalizeHexColor(v));
        }
        if (input.ThemeMode is not null)
        {
            if (!BrandingThemeModes.All.Contains(input.ThemeMode, StringComparer.Ordinal))
                return Result<BrandingDraftView>.Fail(Errors.Validation(
                    "Theme mode must be Light or System."));
            draft.ThemeMode = input.ThemeMode;
        }
        if (input.EmailDisplayName is not null)
        {
            var e = input.EmailDisplayName.Trim();
            if (e.Length > BrandingRules.DisplayNameMax)
                return Result<BrandingDraftView>.Fail(Errors.Validation(
                    $"Email display name must be at most {BrandingRules.DisplayNameMax} characters."));
            draft.EmailDisplayName = e.Length == 0 ? null : e;
        }
        if (input.EmailFooterText is not null)
        {
            var f = input.EmailFooterText.Trim();
            if (f.Length > BrandingRules.EmailFooterMax)
                return Result<BrandingDraftView>.Fail(Errors.Validation(
                    $"Email footer must be at most {BrandingRules.EmailFooterMax} characters."));
            draft.EmailFooterText = f.Length == 0 ? null : f;
        }
        if (input.EmailUseBrandAccent.HasValue) draft.EmailUseBrandAccent = input.EmailUseBrandAccent.Value;

        var logos = new (string Field, Guid? Value)[]
        {
            ("primaryLogo", input.PrimaryLogoAssetId), ("darkLogo", input.DarkLogoAssetId),
            ("compactLogo", input.CompactLogoAssetId), ("favicon", input.FaviconAssetId)
        };
        foreach (var (field, value) in logos)
        {
            if (value is not { } id) continue;
            if (id == Guid.Empty) { SetLogo(draft, field, null); continue; }
            var asset = await assets.GetAsync(id, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                return Result<BrandingDraftView>.Fail(Errors.NotFound("asset", id.ToString()));
            if (!LogoContentTypes.Contains(asset.ContentType, StringComparer.OrdinalIgnoreCase))
                return Result<BrandingDraftView>.Fail(Errors.Validation(
                    "Branding logos must be PNG or JPEG images."));
            SetLogo(draft, field, id);
        }

        draft.DraftVersion++;
        draft.UpdatedAtUtc = clock.UtcNow;
        draft.UpdatedByMembershipId = ctx.MembershipId;
        await brands.UpdateBrandingAsync(draft, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<BrandingDraftView>.Fail(Errors.Conflict("The branding draft changed concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "branding.draft-updated", "organization", ctx.OrgId.ToString(), "success",
            detail: $"draft v{draft.DraftVersion}", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<BrandingDraftView>.Ok(await ToDraftViewAsync(ctx, draft, ct));
    }

    private static void SetColor(OrganizationBranding d, string field, string? value)
    {
        if (field == "primaryColor") d.PrimaryColor = value;
        else if (field == "secondaryColor") d.SecondaryColor = value;
        else d.AccentColor = value;
    }

    private static void SetLogo(OrganizationBranding d, string field, Guid? value)
    {
        if (field == "primaryLogo") d.PrimaryLogoAssetId = value;
        else if (field == "darkLogo") d.DarkLogoAssetId = value;
        else if (field == "compactLogo") d.CompactLogoAssetId = value;
        else d.FaviconAssetId = value;
    }

    /// <summary>Full draft validation: errors block publication, warnings do
    /// not (with accessible suggestions). Never mutates.</summary>
    public async Task<Result<BrandingValidationResult>> ValidateDraftAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, "branding.read", write: false, ct);
        if (gate.IsFailure) return Result<BrandingValidationResult>.Fail(gate.Error);
        var org = (await EnsureOrgAsync(ctx, ct)).Value!;
        return Result<BrandingValidationResult>.Ok(
            await ValidateAsync(ctx, await GetOrCreateDraftAsync(ctx, org, ct), ct));
    }

    private async Task<BrandingValidationResult> ValidateAsync(
        MembershipContext ctx, OrganizationBranding d, CancellationToken ct)
    {
        var errors = new List<BrandingValidationIssue>();
        var warnings = new List<BrandingValidationIssue>();
        if (string.IsNullOrWhiteSpace(d.DisplayName))
            errors.Add(new("displayName", "error", "required", "A display name is required.", null));
        foreach (var (field, value) in new (string, string?)[]
            { ("primaryColor", d.PrimaryColor), ("secondaryColor", d.SecondaryColor), ("accentColor", d.AccentColor) })
        {
            if (value is not null && !BrandingRules.IsHexColor(value))
                errors.Add(new(field, "error", "hex", $"{field} must be a #rrggbb hex color.", "Use the color picker; values are normalized on save."));
        }
        if (d.PrimaryColor is not null && BrandingRules.IsHexColor(d.PrimaryColor))
        {
            var onWhite = BrandingRules.ContrastRatio(d.PrimaryColor, "#ffffff");
            var onBlack = BrandingRules.ContrastRatio(d.PrimaryColor, "#000000");
            if (onWhite < 4.5 && onBlack < 4.5)
                warnings.Add(new("primaryColor", "warning", "contrast",
                    $"Primary color contrast is {Math.Max(onWhite, onBlack):0.0}:1 on both white and black (AA needs 4.5:1).",
                    $"Foreground {BrandingRules.SuggestForeground(d.PrimaryColor)} is used where this color is a background."));
            else if (onWhite < 4.5)
                warnings.Add(new("primaryColor", "warning", "contrast",
                    $"Primary color contrast on white is {onWhite:0.0}:1 (AA needs 4.5:1).",
                    $"White text on this color is avoided; {BrandingRules.SuggestForeground(d.PrimaryColor)} is used instead."));
        }
        foreach (var (field, id) in new (string, Guid?)[]
            { ("primaryLogo", d.PrimaryLogoAssetId), ("darkLogo", d.DarkLogoAssetId),
              ("compactLogo", d.CompactLogoAssetId), ("favicon", d.FaviconAssetId) })
        {
            if (id is not { } assetId) continue;
            var asset = await assets.GetAsync(assetId, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                errors.Add(new(field, "error", "asset", "The referenced logo is no longer available.", "Upload or select a current organization image."));
            else if (!LogoContentTypes.Contains(asset.ContentType, StringComparer.OrdinalIgnoreCase))
                errors.Add(new(field, "error", "asset-type", "Logos must be PNG or JPEG images.", "Re-upload as PNG or JPEG."));
        }
        return new BrandingValidationResult(errors, warnings, errors.Count == 0);
    }

    public async Task<Result<PublishedBrandingView>> PublishAsync(
        MembershipContext ctx, int expectedDraftVersion, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, "branding.manage", write: true, ct);
        if (gate.IsFailure) return Result<PublishedBrandingView>.Fail(gate.Error);
        var org = (await EnsureOrgAsync(ctx, ct)).Value!;
        var draft = await GetOrCreateDraftAsync(ctx, org, ct);
        if (expectedDraftVersion != draft.DraftVersion)
            return Result<PublishedBrandingView>.Fail(Errors.Conflict(
                "The branding draft changed concurrently; reload and retry."));
        var validation = await ValidateAsync(ctx, draft, ct);
        if (!validation.CanPublish)
            return Result<PublishedBrandingView>.Fail(Errors.Validation(
                "The draft has blocking errors: " + string.Join("; ", validation.Errors.Select(e => e.Message))));

        var version = draft.PublishedVersion + 1;
        var publication = new OrganizationBrandingPublication
        {
            PublicationId = Guid.NewGuid(), OrgId = ctx.OrgId, Version = version,
            DisplayName = draft.DisplayName, ShortName = draft.ShortName,
            WelcomeText = draft.WelcomeText, PrimaryLogoAssetId = draft.PrimaryLogoAssetId,
            DarkLogoAssetId = draft.DarkLogoAssetId, CompactLogoAssetId = draft.CompactLogoAssetId,
            FaviconAssetId = draft.FaviconAssetId, PrimaryColor = draft.PrimaryColor,
            SecondaryColor = draft.SecondaryColor, AccentColor = draft.AccentColor,
            ThemeMode = draft.ThemeMode, EmailDisplayName = draft.EmailDisplayName,
            EmailFooterText = draft.EmailFooterText, EmailUseBrandAccent = draft.EmailUseBrandAccent,
            PublishedAtUtc = clock.UtcNow, PublishedByMembershipId = ctx.MembershipId
        };
        await brands.AddPublicationAsync(publication, ct);
        draft.PublishedVersion = version;
        draft.PublishedId = publication.PublicationId;
        await brands.UpdateBrandingAsync(draft, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PublishedBrandingView>.Fail(Errors.Conflict("The branding changed concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "branding.published", "organization", ctx.OrgId.ToString(), "success",
            detail: $"v{version}", ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<PublishedBrandingView>.Ok(ToPublishedView(publication, fallback: false));
    }

    /// <summary>Published branding for the caller's own organization, or a
    /// safe platform fallback when nothing is published. Staff
    /// (branding.read) and clinic portal users (portal.read + scope) only.
    /// Never draft content.</summary>
    public async Task<Result<PublishedBrandingView>> GetPublishedForPortalAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        Result gate = IsStaff(ctx)
            ? await RequireStaffAsync(ctx, "branding.read", ct)
            : await RequirePortalAsync(ctx, ct);
        if (gate.IsFailure)
            return Result<PublishedBrandingView>.Fail(gate.Error);
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<PublishedBrandingView>.Fail(Errors.Forbidden(
                "This organization is not available; contact the laboratory."));
        var latest = await brands.GetLatestPublicationAsync(ctx.OrgId, ct);
        if (latest is null)
        {
            return Result<PublishedBrandingView>.Ok(new PublishedBrandingView(
                ctx.OrgId, org.LegalName, null, null, null, null, null, null,
                null, null, null, BrandingThemeModes.System, null, null, true,
                0, clock.UtcNow, true));
        }
        var view = ToPublishedView(latest, fallback: false);
        return Result<PublishedBrandingView>.Ok(await HydrateLogosAsync(ctx, view, ct));
    }

    private async Task<PublishedBrandingView> HydrateLogosAsync(
        MembershipContext ctx, PublishedBrandingView view, CancellationToken ct)
    {
        async Task<BrandingLogoRef?> hydrate(BrandingLogoRef? r)
        {
            if (r is null) return null;
            var asset = await assets.GetAsync(r.AssetId, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted) return null;
            return r with { FileName = asset.FileName, ContentType = asset.ContentType };
        }
        return view with
        {
            PrimaryLogo = await hydrate(view.PrimaryLogo),
            DarkLogo = await hydrate(view.DarkLogo),
            CompactLogo = await hydrate(view.CompactLogo),
            Favicon = await hydrate(view.Favicon)
        };
    }

    /// <summary>Logo download for published branding only (draft assets are
    /// never served here). Staff need branding.read; clinic users portal.read + scope.</summary>
    public async Task<Result<DownloadedAsset>> DownloadPublishedLogoAsync(
        MembershipContext ctx, string variant, CancellationToken ct = default)
    {
        Result gate = IsStaff(ctx)
            ? await RequireStaffAsync(ctx, "branding.read", ct)
            : await RequirePortalAsync(ctx, ct);
        if (gate.IsFailure)
            return Result<DownloadedAsset>.Fail(gate.Error);
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result<DownloadedAsset>.Fail(Errors.Forbidden(
                "This organization is not available; contact the laboratory."));
        var latest = await brands.GetLatestPublicationAsync(ctx.OrgId, ct);
        if (latest is null) return Result<DownloadedAsset>.Fail(Errors.NotFound("logo", variant));
        Guid? id = variant.ToLowerInvariant() switch
        {
            "primary" => latest.PrimaryLogoAssetId, "dark" => latest.DarkLogoAssetId,
            "compact" => latest.CompactLogoAssetId, "favicon" => latest.FaviconAssetId,
            _ => null
        };
        if (id is not { } assetId) return Result<DownloadedAsset>.Fail(Errors.NotFound("logo", variant));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("logo", variant));
        var opened = await files.OpenReadAsync(asset.StorageKey, ctx.OrgId, ct);
        if (opened.IsFailure) return Result<DownloadedAsset>.Fail(opened.Error);
        var file = opened.Value;
        return Result<DownloadedAsset>.Ok(
            new DownloadedAsset(file.Content, asset.FileName, asset.ContentType, asset.SizeBytes));
    }

    /// <summary>Logo assignment/removal on the draft (bytes are never deleted
    /// here). Reuses the full draft-update path: version check + validation.</summary>
    public async Task<Result<BrandingDraftView>> AssignLogoAsync(
        MembershipContext ctx, string variant, Guid? assetId, int expectedDraftVersion,
        CancellationToken ct = default)
    {
        var v = (variant ?? string.Empty).Trim().ToLowerInvariant();
        if (v is not ("primary" or "dark" or "compact" or "favicon"))
            return Result<BrandingDraftView>.Fail(Errors.Validation(
                "Logo variant must be primary, dark, compact or favicon."));
        UpdateBrandingDraftInput input = v switch
        {
            "dark" => new UpdateBrandingDraftInput(null, null, null, null, assetId, null, null, null, null, null, null, null, null, null, expectedDraftVersion),
            "compact" => new UpdateBrandingDraftInput(null, null, null, null, null, assetId, null, null, null, null, null, null, null, null, expectedDraftVersion),
            "favicon" => new UpdateBrandingDraftInput(null, null, null, null, null, null, assetId, null, null, null, null, null, null, null, expectedDraftVersion),
            _ => new UpdateBrandingDraftInput(null, null, null, assetId, null, null, null, null, null, null, null, null, null, null, expectedDraftVersion)
        };
        return await UpdateDraftAsync(ctx, input, ct);
    }

    /// <summary>Draft logo bytes for the staff preview (branding.read).
    /// Published bytes stay on the portal logo endpoint.</summary>
    public async Task<Result<DownloadedAsset>> DownloadDraftLogoAsync(
        MembershipContext ctx, string variant, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, "branding.read", write: false, ct);
        if (gate.IsFailure) return Result<DownloadedAsset>.Fail(gate.Error);
        var org = (await EnsureOrgAsync(ctx, ct)).Value!;
        var draft = await GetOrCreateDraftAsync(ctx, org, ct);
        Guid? id = (variant ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "primary" => draft.PrimaryLogoAssetId, "dark" => draft.DarkLogoAssetId,
            "compact" => draft.CompactLogoAssetId, "favicon" => draft.FaviconAssetId,
            _ => null
        };
        if (id is not { } assetId) return Result<DownloadedAsset>.Fail(Errors.NotFound("logo", variant));
        var asset = await assets.GetAsync(assetId, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result<DownloadedAsset>.Fail(Errors.NotFound("logo", variant));
        var opened = await files.OpenReadAsync(asset.StorageKey, ctx.OrgId, ct);
        if (opened.IsFailure) return Result<DownloadedAsset>.Fail(opened.Error);
        var file = opened.Value;
        return Result<DownloadedAsset>.Ok(
            new DownloadedAsset(file.Content, asset.FileName, asset.ContentType, asset.SizeBytes));
    }

    public sealed record BrandingPublicationSummary(int Version, DateTimeOffset PublishedAtUtc);

    public async Task<Result<IReadOnlyList<BrandingPublicationSummary>>> ListPublicationsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, "branding.read", write: false, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<BrandingPublicationSummary>>.Fail(gate.Error);
        var rows = await brands.ListPublicationsAsync(ctx.OrgId, 50, ct);
        return Result<IReadOnlyList<BrandingPublicationSummary>>.Ok(
            rows.Select(p => new BrandingPublicationSummary(p.Version, p.PublishedAtUtc)).ToList());
    }

    public sealed record BrandedEmailPreview(
        string Template, string Lang, string Source, string Subject, string Body);

    /// <summary>Branded email preview with synthetic data (never sends).
    /// Source is draft, published or fallback depending on what exists.</summary>
    public async Task<Result<BrandedEmailPreview>> PreviewEmailAsync(
        MembershipContext ctx, string template, string lang, bool useDraft,
        CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, "branding.read", write: false, ct);
        if (gate.IsFailure) return Result<BrandedEmailPreview>.Fail(gate.Error);
        var org = (await EnsureOrgAsync(ctx, ct)).Value!;
        var t = (template ?? "invite").Trim().ToLowerInvariant();
        if (t is not ("invite" or "reset" or "confirm"))
            return Result<BrandedEmailPreview>.Fail(Errors.Validation(
                "Template must be invite, reset or confirm."));
        var l = (lang ?? "en").Trim().ToLowerInvariant();
        if (l is not ("fa" or "en" or "ar" or "de" or "ru")) l = "en";

        string display = org.LegalName;
        string? emailIdentity = null;
        string? footer = null;
        var source = "fallback";
        if (useDraft)
        {
            var draft = await GetOrCreateDraftAsync(ctx, org, ct);
            if (!string.IsNullOrWhiteSpace(draft.DisplayName)) display = draft.DisplayName;
            emailIdentity = string.IsNullOrWhiteSpace(draft.EmailDisplayName) ? display : draft.EmailDisplayName;
            footer = draft.EmailFooterText;
            source = "draft";
        }
        else
        {
            var latest = await brands.GetLatestPublicationAsync(ctx.OrgId, ct);
            if (latest is not null)
            {
                display = latest.DisplayName;
                emailIdentity = string.IsNullOrWhiteSpace(latest.EmailDisplayName) ? display : latest.EmailDisplayName;
                footer = latest.EmailFooterText;
                source = "published";
            }
        }
        emailIdentity ??= display;
        var portalUrl = options.Value.PublicPortalBaseUrl;
        BrandedEmailContent content = t switch
        {
            "reset" => BrandedEmailComposer.Reset(emailIdentity, footer, portalUrl, l),
            "confirm" => BrandedEmailComposer.Confirm(emailIdentity, footer, portalUrl, l),
            _ => BrandedEmailComposer.Invite(emailIdentity, footer, portalUrl, l)
        };
        return Result<BrandedEmailPreview>.Ok(
            new BrandedEmailPreview(t, l, source, content.Subject, content.Body));
    }

    /// <summary>Staff logo upload through the existing hardened asset pipeline
    /// (allowlist, byte cap, signature sniffing). Requires assets.upload AND
    /// branding.manage; raster images only (no SVG — no sanitizer exists).</summary>
    public async Task<Result<BrandingLogoRef>> UploadLogoAsync(
        MembershipContext ctx, string fileName, string contentType, long declaredSize,
        Stream content, CancellationToken ct = default)
    {
        var gate = await RequireAsync(ctx, "branding.manage", write: true, ct);
        if (gate.IsFailure) return Result<BrandingLogoRef>.Fail(gate.Error);
        if (!ctx.Has("assets.upload"))
            return Result<BrandingLogoRef>.Fail(Errors.Forbidden(
                "Logo upload additionally requires the assets.upload permission."));
        if (!LogoContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
            return Result<BrandingLogoRef>.Fail(Errors.Validation(
                "Branding logos must be PNG or JPEG images (SVG is not accepted)."));
        if (declaredSize <= 0 || declaredSize > MaxLogoBytes)
            return Result<BrandingLogoRef>.Fail(Errors.Validation(
                $"Logo files must be 1 byte to {MaxLogoBytes / 1024 / 1024} MB."));
        // Dimension guard via header decode (no full image decode, no SVG
        // path — raster only). The hardened DigitalAssetService pipeline
        // re-validates type/size/signature before commit.
        try
        {
            using var ms = new MemoryStream();
            await content.CopyToAsync(ms, ct);
            if (ms.Length != declaredSize)
                return Result<BrandingLogoRef>.Fail(Errors.Validation("Declared file size does not match the uploaded content."));
            if (!ImageDimensions.TryRead(ms, contentType, out var imgWidth, out var imgHeight))
                return Result<BrandingLogoRef>.Fail(Errors.Validation("The image could not be read."));
            if (Math.Min(imgWidth, imgHeight) < 64)
                return Result<BrandingLogoRef>.Fail(Errors.Validation("Logos must be at least 64px on the shortest side."));
            if (Math.Max(imgWidth, imgHeight) > 4096)
                return Result<BrandingLogoRef>.Fail(Errors.Validation("Logos must be at most 4096px on the longest side."));
            ms.Position = 0;
            var uploaded = await assetService.UploadAsync(
                ctx, fileName, contentType, ms.Length, ms, caseId: null, ct);
            if (uploaded.IsFailure) return Result<BrandingLogoRef>.Fail(uploaded.Error);
            return Result<BrandingLogoRef>.Ok(new BrandingLogoRef(
                uploaded.Value.AssetId, uploaded.Value.FileName, uploaded.Value.ContentType));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result<BrandingLogoRef>.Fail(Errors.Validation("The image could not be read."));
        }
    }
}
