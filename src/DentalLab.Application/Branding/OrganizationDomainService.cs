// Feature 40: custom-domain lifecycle + hostname resolution.
// Honest infrastructure boundary: issuance, ownership, expiry, attempts and
// host safety are fully implemented; activation additionally requires the
// deployment capability flag (TLS/reverse-proxy automation), which is off
// until that infrastructure exists — Active is unreachable and tested as
// rejected, never faked.

using System.Globalization;
using System.Security.Cryptography;
using DentalLab.Application.Audit;
using DentalLab.Application.Branding.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Branding;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Branding;

public sealed record OrganizationDomainView(
    Guid DomainId, string Host, string Status,
    string? ChallengeName, string? ChallengeValue, DateTimeOffset? ChallengeExpiresAtUtc,
    int AttemptCount, DateTimeOffset? LastAttemptAtUtc, string? LastAttemptResult,
    DateTimeOffset? VerifiedAtUtc, bool CanActivate, DateTimeOffset CreatedAtUtc);

/// <summary>DNS TXT lookup seam. Production uses DnsClient against the real
/// resolver; tests substitute a stub for lifecycle coverage (never as proof
/// of real verification — the integration test asserts the honest failure
/// path against real DNS).</summary>
public interface IDnsTxtResolver
{
    Task<Result<IReadOnlyList<string>>> GetTxtAsync(string host, CancellationToken ct = default);
}

public sealed class OrganizationDomainService(
    IOrganizationDomainStore domains,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    IDnsTxtResolver dns,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOptions<BrandingOptions> options)
{
    public static string ChallengeNameFor(string hostLower) => $"_brandverify.{hostLower}";

    private async Task<Result> RequireManageAsync(MembershipContext ctx, CancellationToken ct)
    {
        if (!ctx.Has("branding.manage") || ctx.PortalClinicId is not null)
            return Result.Fail(Errors.Forbidden());
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.Status != MembershipStatus.Active
            || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
            return Result.Fail(Errors.AuthenticationFailed());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null || org.Status != OrgStatus.Active)
            return Result.Fail(Errors.Forbidden(
                "This organization is not available; contact the laboratory."));
        return Result.Ok();
    }

    private async Task<Result> RequireReadAsync(MembershipContext ctx, CancellationToken ct)
    {
        if (!ctx.Has("branding.read") || ctx.PortalClinicId is not null)
            return Result.Fail(Errors.Forbidden());
        var membership = await memberships.GetAsync(ctx.MembershipId, ct);
        if (membership is null || membership.Status != MembershipStatus.Active
            || membership.OrgId != ctx.OrgId || membership.TokenVersion != ctx.TokenVersion)
            return Result.Fail(Errors.AuthenticationFailed());
        return Result.Ok();
    }

    /// <summary>Strict hostname normalization. Returns null when the input
    /// can never be a custom domain (scheme/path/port/IP/localhost/private/
    /// reserved/platform host).</summary>
    public string? NormalizeHost(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var raw = input.Trim().ToLowerInvariant();
        if (raw.StartsWith("http://", StringComparison.Ordinal) || raw.StartsWith("https://", StringComparison.Ordinal))
            return null;
        if (raw.Contains('/') || raw.Contains('?') || raw.Contains('#') || raw.Contains('@'))
            return null;
        var host = raw.TrimEnd('.');
        if (host.Contains(':')) return null;
        if (host.Length is < 4 or > 253) return null;
        if (System.Net.IPAddress.TryParse(host, out _)) return null;
        if (host is "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal)
            || host.EndsWith(".local", StringComparison.Ordinal) || host.EndsWith(".internal", StringComparison.Ordinal)
            || host.EndsWith(".invalid", StringComparison.Ordinal) || host.EndsWith(".test", StringComparison.Ordinal)
            || host.EndsWith(".example", StringComparison.Ordinal))
            return null;
        string ascii;
        try { ascii = new IdnMapping().GetAscii(host); }
        catch (ArgumentException) { return null; }
        if (ascii.Length > 253) return null;
        foreach (var label in ascii.Split('.'))
        {
            if (label.Length is < 1 or > 63) return null;
            if (label.StartsWith('-') || label.EndsWith('-')) return null;
            if (!label.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')) return null;
        }
        var reserved = options.Value.ReservedHosts ?? [];
        if (reserved.Any(r => string.Equals(r, ascii, StringComparison.OrdinalIgnoreCase)))
            return null;
        if (ascii.EndsWith(".dentallab.local", StringComparison.Ordinal)
            || ascii.EndsWith(".dentallab.os", StringComparison.Ordinal))
            return null;
        return ascii;
    }

    private static OrganizationDomainView ToView(OrganizationDomain d, bool canActivate) => new(
        d.DomainId, d.HostLower, d.Status,
        d.Status is OrganizationDomainStatuses.Pending or OrganizationDomainStatuses.Failed
            ? ChallengeNameFor(d.HostLower) : null,
        d.Status is OrganizationDomainStatuses.Pending or OrganizationDomainStatuses.Failed
            ? d.ChallengeToken : null,
        d.Status is OrganizationDomainStatuses.Pending or OrganizationDomainStatuses.Failed
            ? d.ChallengeExpiresAtUtc : null,
        d.AttemptCount, d.LastAttemptAtUtc, d.LastAttemptResult,
        d.VerifiedAtUtc, canActivate, d.CreatedAtUtc);

    public async Task<Result<IReadOnlyList<OrganizationDomainView>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var gate = await RequireReadAsync(ctx, ct);
        if (gate.IsFailure) return Result<IReadOnlyList<OrganizationDomainView>>.Fail(gate.Error);
        var rows = await domains.ListByOrgAsync(ctx.OrgId, ct);
        var canActivate = options.Value.CustomDomainActivationEnabled;
        return Result<IReadOnlyList<OrganizationDomainView>>.Ok(
            rows.Select(d => ToView(d, canActivate && d.Status == OrganizationDomainStatuses.Verified)).ToList());
    }

    public async Task<Result<OrganizationDomainView>> AddAsync(
        MembershipContext ctx, string host, CancellationToken ct = default)
    {
        var gate = await RequireManageAsync(ctx, ct);
        if (gate.IsFailure) return Result<OrganizationDomainView>.Fail(gate.Error);
        var normalized = NormalizeHost(host);
        if (normalized is null)
            return Result<OrganizationDomainView>.Fail(Errors.Validation(
                "Enter a valid bare hostname (no scheme, path, port or IP)."));
        var existing = await domains.GetByHostAsync(normalized, ct);
        if (existing is not null)
        {
            // No enumeration: same response whether we own it or not.
            return Result<OrganizationDomainView>.Fail(Errors.Conflict(
                "This domain cannot be registered."));
        }
        var tokenBytes = RandomNumberGenerator.GetBytes(BrandingRules.ChallengeTokenBytes);
        var domain = new OrganizationDomain
        {
            DomainId = Guid.NewGuid(), OrgId = ctx.OrgId, HostLower = normalized,
            Status = OrganizationDomainStatuses.Pending,
            ChallengeToken = Convert.ToBase64String(tokenBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'),
            ChallengeExpiresAtUtc = clock.UtcNow.AddHours(BrandingRules.ChallengeTtlHours),
            CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
        };
        await domains.AddAsync(domain, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            // Pre-check raced a concurrent claim: same blind outcome, no enumeration.
            return Result<OrganizationDomainView>.Fail(Errors.Conflict("This domain cannot be registered."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "branding.domain-added", "organization-domain", domain.DomainId.ToString(), "success",
            detail: normalized, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<OrganizationDomainView>.Ok(ToView(domain, canActivate: false));
    }

    public async Task<Result<OrganizationDomainView>> VerifyAsync(
        MembershipContext ctx, Guid domainId, CancellationToken ct = default)
    {
        var gate = await RequireManageAsync(ctx, ct);
        if (gate.IsFailure) return Result<OrganizationDomainView>.Fail(gate.Error);
        var domain = await domains.GetAsync(domainId, ct);
        if (domain is null || domain.OrgId != ctx.OrgId)
            return Result<OrganizationDomainView>.Fail(Errors.NotFound("organization-domain", domainId.ToString()));
        if (domain.Status is not (OrganizationDomainStatuses.Pending or OrganizationDomainStatuses.Failed))
            return Result<OrganizationDomainView>.Fail(Errors.Conflict(
                $"Only a pending domain can be verified (current: {domain.Status})."));
        if (domain.AttemptCount >= BrandingRules.MaxVerificationAttempts)
            return Result<OrganizationDomainView>.Fail(Errors.Conflict(
                "Verification attempts are exhausted; remove the domain and register it again."));
        if (clock.UtcNow > domain.ChallengeExpiresAtUtc)
        {
            domain.Status = OrganizationDomainStatuses.Failed;
            domain.LastAttemptResult = "expired";
            domain.UpdatedAtUtc = clock.UtcNow;
            await domains.UpdateAsync(domain, ct);
            await uow.SaveChangesAsync(ct);
            return Result<OrganizationDomainView>.Fail(Errors.Conflict(
                "The verification challenge expired; remove the domain and register it again."));
        }

        domain.AttemptCount++;
        domain.LastAttemptAtUtc = clock.UtcNow;
        var lookup = await dns.GetTxtAsync(ChallengeNameFor(domain.HostLower), ct);
        if (lookup.IsFailure || !lookup.Value.Contains(domain.ChallengeToken, StringComparer.Ordinal))
        {
            domain.Status = OrganizationDomainStatuses.Failed;
            domain.LastAttemptResult = lookup.IsFailure ? "dns-error" : "mismatch";
            domain.UpdatedAtUtc = clock.UtcNow;
            await domains.UpdateAsync(domain, ct);
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                "branding.domain-verification-failed", "organization-domain", domain.DomainId.ToString(), "failure",
                detail: domain.LastAttemptResult, ct: ct);
            await uow.SaveChangesAsync(ct);
            return Result<OrganizationDomainView>.Fail(Errors.Validation(
                "The required TXT record was not found. Publish it and retry."));
        }

        domain.Status = OrganizationDomainStatuses.Verified;
        domain.VerifiedAtUtc = clock.UtcNow;
        domain.LastAttemptResult = "verified";
        domain.UpdatedAtUtc = clock.UtcNow;
        await domains.UpdateAsync(domain, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "branding.domain-verified", "organization-domain", domain.DomainId.ToString(), "success",
            detail: domain.HostLower, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<OrganizationDomainView>.Ok(ToView(domain,
            canActivate: options.Value.CustomDomainActivationEnabled));
    }

    public async Task<Result<OrganizationDomainView>> DisableAsync(
        MembershipContext ctx, Guid domainId, string? reason, CancellationToken ct = default)
    {
        var gate = await RequireManageAsync(ctx, ct);
        if (gate.IsFailure) return Result<OrganizationDomainView>.Fail(gate.Error);
        var domain = await domains.GetAsync(domainId, ct);
        if (domain is null || domain.OrgId != ctx.OrgId)
            return Result<OrganizationDomainView>.Fail(Errors.NotFound("organization-domain", domainId.ToString()));
        if (domain.Status is OrganizationDomainStatuses.Removed or OrganizationDomainStatuses.Disabled)
            return Result<OrganizationDomainView>.Ok(ToView(domain, canActivate: false));
        domain.Status = OrganizationDomainStatuses.Disabled;
        domain.DisabledAtUtc = clock.UtcNow;
        domain.DisabledReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()[..Math.Min(200, reason.Trim().Length)];
        domain.UpdatedAtUtc = clock.UtcNow;
        await domains.UpdateAsync(domain, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "branding.domain-disabled", "organization-domain", domain.DomainId.ToString(), "success",
            detail: domain.HostLower, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<OrganizationDomainView>.Ok(ToView(domain, canActivate: false));
    }

    public async Task<Result> RemoveAsync(
        MembershipContext ctx, Guid domainId, CancellationToken ct = default)
    {
        var gate = await RequireManageAsync(ctx, ct);
        if (gate.IsFailure) return gate;
        var domain = await domains.GetAsync(domainId, ct);
        if (domain is null || domain.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("organization-domain", domainId.ToString()));
        if (domain.Status == OrganizationDomainStatuses.Active)
            return Result.Fail(Errors.Conflict(
                "Disable the active domain before removal."));
        domain.Status = OrganizationDomainStatuses.Removed;
        domain.UpdatedAtUtc = clock.UtcNow;
        await domains.UpdateAsync(domain, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "branding.domain-removed", "organization-domain", domain.DomainId.ToString(), "success",
            detail: domain.HostLower, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result.Ok();
    }

    /// <summary>Activation is a separate, infrastructure-gated step. Without
    /// the deployment capability flag it is honestly rejected (never faked).</summary>
    public async Task<Result<OrganizationDomainView>> ActivateAsync(
        MembershipContext ctx, Guid domainId, CancellationToken ct = default)
    {
        var gate = await RequireManageAsync(ctx, ct);
        if (gate.IsFailure) return Result<OrganizationDomainView>.Fail(gate.Error);
        var domain = await domains.GetAsync(domainId, ct);
        if (domain is null || domain.OrgId != ctx.OrgId)
            return Result<OrganizationDomainView>.Fail(Errors.NotFound("organization-domain", domainId.ToString()));
        if (domain.Status != OrganizationDomainStatuses.Verified)
            return Result<OrganizationDomainView>.Fail(Errors.Conflict(
                $"Only a verified domain can be activated (current: {domain.Status})."));
        if (!options.Value.CustomDomainActivationEnabled)
            return Result<OrganizationDomainView>.Fail(Errors.Conflict(
                "Custom-domain activation is not provisioned in this deployment; the domain stays verified and the canonical portal remains in use."));
        domain.Status = OrganizationDomainStatuses.Active;
        domain.UpdatedAtUtc = clock.UtcNow;
        await domains.UpdateAsync(domain, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "branding.domain-activated", "organization-domain", domain.DomainId.ToString(), "success",
            detail: domain.HostLower, ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<OrganizationDomainView>.Ok(ToView(domain, canActivate: false));
    }
}

/// <summary>Hostname → organization resolution for the public branding path.
/// The request host is untrusted: only verified+active domains resolve, and
/// only to their owning org. Anything else yields null (canonical fallback).
/// X-Forwarded-Host is never consulted.</summary>
public sealed class BrandingHostResolver(IOrganizationDomainStore domains)
{
    public async Task<Guid?> ResolveOrgIdAsync(string? host, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host)) return null;
        var normalized = host.Trim().ToLowerInvariant().TrimEnd('.');
        if (normalized.Contains(':')) normalized = normalized.Split(':')[0];
        if (normalized.Length is < 4 or > 253) return null;
        var row = await domains.GetByHostAsync(normalized, ct);
        if (row is null || row.Status != OrganizationDomainStatuses.Active) return null;
        return row.OrgId;
    }
}
