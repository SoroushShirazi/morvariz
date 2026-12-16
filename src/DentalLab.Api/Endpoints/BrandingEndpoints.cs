// Feature 40: organization branding endpoints. Org-scoped staff routes plus a
// portal published-branding read. Every mutation revalidates ownership,
// asset refs and versions server-side; unknown/foreign ids are blind 404s.
// Draft content never leaves staff endpoints; portal/clients see published only.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Branding;
using DentalLab.Application.Identity;
using DomainErrors = DentalLab.Domain.Common.Errors;
using FluentValidation;

namespace DentalLab.Api.Endpoints;

public sealed record BrandingDraftRequest(
    string? DisplayName, string? ShortName, string? WelcomeText,
    Guid? PrimaryLogoAssetId, Guid? DarkLogoAssetId,
    Guid? CompactLogoAssetId, Guid? FaviconAssetId,
    string? PrimaryColor, string? SecondaryColor, string? AccentColor,
    string? ThemeMode, string? EmailDisplayName, string? EmailFooterText,
    bool? EmailUseBrandAccent, int ExpectedDraftVersion);

public sealed class BrandingDraftValidator : AbstractValidator<BrandingDraftRequest>
{
    public BrandingDraftValidator()
    {
        RuleFor(x => x.DisplayName).MaximumLength(120);
        RuleFor(x => x.ShortName).MaximumLength(24);
        RuleFor(x => x.WelcomeText).MaximumLength(500);
        RuleFor(x => x.PrimaryColor).MaximumLength(7).Matches("^#[0-9A-Fa-f]{6}$").When(x => !string.IsNullOrEmpty(x.PrimaryColor));
        RuleFor(x => x.SecondaryColor).MaximumLength(7).Matches("^#[0-9A-Fa-f]{6}$").When(x => !string.IsNullOrEmpty(x.SecondaryColor));
        RuleFor(x => x.AccentColor).MaximumLength(7).Matches("^#[0-9A-Fa-f]{6}$").When(x => !string.IsNullOrEmpty(x.AccentColor));
        RuleFor(x => x.EmailDisplayName).MaximumLength(120);
        RuleFor(x => x.EmailFooterText).MaximumLength(500);
    }
}

public sealed record BrandingPublishRequest(int ExpectedDraftVersion);

public sealed record BrandingDomainRequest(string Host);

public sealed class BrandingDomainValidator : AbstractValidator<BrandingDomainRequest>
{
    public BrandingDomainValidator()
    {
        RuleFor(x => x.Host).NotEmpty().MaximumLength(253);
    }
}

public sealed record BrandingDomainDisableRequest(string? Reason);

public static class BrandingEndpoints
{
    public static IEndpointRouteBuilder MapBranding(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Branding").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/branding", async (
                Guid orgId, BrandingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetDraftAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetBrandingDraft").RequireAuthorization("perm:branding.read");

        orgs.MapPut("/{orgId:guid}/branding/draft", async (
                Guid orgId, BrandingDraftRequest dto, BrandingService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateDraftAsync(ctx, new UpdateBrandingDraftInput(
                    dto.DisplayName, dto.ShortName, dto.WelcomeText,
                    dto.PrimaryLogoAssetId, dto.DarkLogoAssetId,
                    dto.CompactLogoAssetId, dto.FaviconAssetId,
                    dto.PrimaryColor, dto.SecondaryColor, dto.AccentColor,
                    dto.ThemeMode, dto.EmailDisplayName, dto.EmailFooterText,
                    dto.EmailUseBrandAccent, dto.ExpectedDraftVersion), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateBrandingDraft").RequireAuthorization("perm:branding.manage")
            .AddEndpointFilter<ValidationFilter<BrandingDraftRequest>>();

        orgs.MapPost("/{orgId:guid}/branding/validate", async (
                Guid orgId, BrandingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ValidateDraftAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ValidateBrandingDraft").RequireAuthorization("perm:branding.read");

        orgs.MapPost("/{orgId:guid}/branding/publish", async (
                Guid orgId, BrandingPublishRequest dto, BrandingService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PublishAsync(ctx, dto.ExpectedDraftVersion, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PublishBranding").RequireAuthorization("perm:branding.manage");

        orgs.MapGet("/{orgId:guid}/branding/publications", async (
                Guid orgId, BrandingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPublicationsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListBrandingPublications").RequireAuthorization("perm:branding.read");

        orgs.MapPost("/{orgId:guid}/branding/logos", async (
                Guid orgId, IFormFile file, BrandingService service,
                HttpContext http, CancellationToken ct,
                string variant = "primary", int expectedDraftVersion = 0) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                if (file is null || file.Length == 0)
                    return Fail(DomainErrors.Validation("An uploaded file is required."), http);
                await using var stream = file.OpenReadStream();
                var uploaded = await service.UploadLogoAsync(
                    ctx, file.FileName, file.ContentType, file.Length, stream, ct);
                if (uploaded.IsFailure) return Fail(uploaded.Error, http);
                var outcome = await service.AssignLogoAsync(ctx, variant, uploaded.Value.AssetId, expectedDraftVersion, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UploadBrandingLogo").RequireAuthorization("perm:branding.manage")
            .RequireRateLimiting(RateLimitPolicies.Uploads)
            .DisableAntiforgery();

        orgs.MapDelete("/{orgId:guid}/branding/logos/{variant}", async (
                Guid orgId, string variant, BrandingService service,
                HttpContext http, CancellationToken ct, int expectedDraftVersion = 0) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AssignLogoAsync(ctx, variant, null, expectedDraftVersion, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RemoveBrandingLogo").RequireAuthorization("perm:branding.manage");

        orgs.MapGet("/{orgId:guid}/branding/logos/{variant}/content", async (
                Guid orgId, string variant, BrandingService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DownloadDraftLogoAsync(ctx, variant, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.File(outcome.Value.Content, outcome.Value.ContentType, outcome.Value.FileName);
            })
            .WithName("DownloadBrandingDraftLogo").RequireAuthorization("perm:branding.read");

        // Custom domains.
        orgs.MapGet("/{orgId:guid}/branding/domains", async (
                Guid orgId, OrganizationDomainService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListBrandingDomains").RequireAuthorization("perm:branding.read");

        orgs.MapPost("/{orgId:guid}/branding/domains", async (
                Guid orgId, BrandingDomainRequest dto, OrganizationDomainService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddAsync(ctx, dto.Host, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/branding/domains/{outcome.Value.DomainId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddBrandingDomain").RequireAuthorization("perm:branding.manage")
            .AddEndpointFilter<ValidationFilter<BrandingDomainRequest>>();

        orgs.MapPost("/{orgId:guid}/branding/domains/{domainId:guid}/verify", async (
                Guid orgId, Guid domainId, OrganizationDomainService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.VerifyAsync(ctx, domainId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("VerifyBrandingDomain").RequireAuthorization("perm:branding.manage");

        orgs.MapPost("/{orgId:guid}/branding/domains/{domainId:guid}/activate", async (
                Guid orgId, Guid domainId, OrganizationDomainService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ActivateAsync(ctx, domainId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ActivateBrandingDomain").RequireAuthorization("perm:branding.manage");

        orgs.MapPost("/{orgId:guid}/branding/domains/{domainId:guid}/disable", async (
                Guid orgId, Guid domainId, BrandingDomainDisableRequest dto, OrganizationDomainService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DisableAsync(ctx, domainId, dto?.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DisableBrandingDomain").RequireAuthorization("perm:branding.manage");

        orgs.MapDelete("/{orgId:guid}/branding/domains/{domainId:guid}", async (
                Guid orgId, Guid domainId, OrganizationDomainService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RemoveAsync(ctx, domainId, ct);
                return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
            })
            .WithName("RemoveBrandingDomain").RequireAuthorization("perm:branding.manage");

        // Email branding preview (synthetic data only; never sends).
        orgs.MapGet("/{orgId:guid}/branding/email/preview", async (
                Guid orgId, BrandingService service, HttpContext http, CancellationToken ct,
                string template = "invite", string lang = "en", bool draft = false) =>
            {
                var ctx = Ctx(http, orgId, out var wrongOrg);
                if (ctx is null) return Fail(wrongOrg ? DomainErrors.Forbidden() : DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.PreviewEmailAsync(ctx, template, lang, draft, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PreviewBrandedEmail").RequireAuthorization("perm:branding.read");

        // Portal published branding (caller's own org only; published or fallback).
        var portal = app.MapGroup("/api/v1/portal").WithTags("Branding").RequireAuthorization();
        portal.MapGet("/branding", async (
                BrandingService service, BrandingHostResolver resolver,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                // Host-header safety: an untrusted Host never selects the
                // tenant. If it resolves to an active domain of ANOTHER org,
                // refuse rather than serve anything under a foreign hostname.
                var resolved = await resolver.ResolveOrgIdAsync(http.Request.Host.Host, ct);
                if (resolved.HasValue && resolved.Value != ctx.OrgId)
                    return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetPublishedForPortalAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PortalBranding").RequireAuthorization("perm:portal.read");

        portal.MapGet("/branding/logos/{variant}/content", async (
                string variant, BrandingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DownloadPublishedLogoAsync(ctx, variant, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.File(outcome.Value.Content, outcome.Value.ContentType, outcome.Value.FileName);
            })
            .WithName("PortalBrandingLogo").RequireAuthorization("perm:portal.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http, Guid orgId, out bool wrongOrg)
    {
        var ctx = MembershipAccess.GetContext(http);
        wrongOrg = ctx is not null && ctx.OrgId != orgId;
        return wrongOrg ? null : ctx;
    }

    private static IResult Fail(DentalLab.Domain.Common.Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
