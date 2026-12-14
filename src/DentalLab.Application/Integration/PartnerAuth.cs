// Batch93: partner authentication + SSRF guard + backoff. Hash-only credentials,
// constant-time compare, no secret ever logged or returned.

using System.Net;
using System.Security.Cryptography;
using System.Text;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;

namespace DentalLab.Application.Integration;

public sealed record PartnerContext(Guid OrgId, Guid PartnerId, Guid CredentialId, string[] Scopes);

/// <summary>Credential identity resolved during authentication, including on
/// failures where the credential row is known (revoked/expired/unapproved/
/// wrong-scope). Unknown keys carry no identity.</summary>
public sealed record ResolvedCredential(Guid CredentialId, Guid OrgId, Guid PartnerId, bool Usable);

public static class PartnerAuth
{
    public const string HeaderName = "X-Api-Key";
    public const string KeyPrefix = "dlp_";

    public static string NewKey(out string hash, out string prefix)
    {
        var raw = RandomNumberGenerator.GetBytes(32);
        var key = KeyPrefix + Convert.ToBase64String(raw).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        prefix = key[..Math.Min(12, key.Length)];
        hash = Sha256Hex(key);
        return key;
    }

    public static string Sha256Hex(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static async Task<Result<PartnerContext>> ResolveAsync(
        IPartnerStore partners,
        IPartnerCredentialStore credentials,
        string? presented,
        string requiredScope,
        CancellationToken ct)
    {
        var (outcome, _) = await ResolveWithIdentityAsync(partners, credentials, presented, requiredScope, ct);
        return outcome;
    }

    public static async Task<(Result<PartnerContext> Outcome, ResolvedCredential? Resolved)> ResolveWithIdentityAsync(
        IPartnerStore partners,
        IPartnerCredentialStore credentials,
        string? presented,
        string requiredScope,
        CancellationToken ct)
    {
        ResolvedCredential? resolved = null;
        if (string.IsNullOrWhiteSpace(presented) || !presented.StartsWith(KeyPrefix, StringComparison.Ordinal))
            return (Result<PartnerContext>.Fail(Errors.AuthenticationFailed()), resolved);
        var hash = Sha256Hex(presented);
        var prefix = presented[..Math.Min(12, presented.Length)];
        PartnerCredential? found = null;
        // Prefix narrows the candidate set; the hash comparison below is the gate.
        foreach (var candidate in await credentials.ListByPrefixAsync(prefix, ct))
        {
            if (CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(candidate.KeyHash),
                    Encoding.UTF8.GetBytes(hash)))
            {
                found = candidate;
                break;
            }
        }
        if (found is null)
            return (Result<PartnerContext>.Fail(Errors.AuthenticationFailed()), resolved);
        var app = await partners.GetAsync(found.PartnerId, ct);
        if (app is null || app.OrgId != found.OrgId)
            return (Result<PartnerContext>.Fail(Errors.AuthenticationFailed()), resolved);
        var usable = !found.RevokedAtUtc.HasValue
            && !(found.ExpiresAtUtc.HasValue && found.ExpiresAtUtc.Value <= DateTimeOffset.UtcNow)
            && app.Status == PartnerStatus.Approved;
        resolved = new ResolvedCredential(found.CredentialId, found.OrgId, found.PartnerId, usable);
        if (found.RevokedAtUtc.HasValue)
            return (Result<PartnerContext>.Fail(Errors.Forbidden("Credential revoked.")), resolved);
        if (found.ExpiresAtUtc.HasValue && found.ExpiresAtUtc.Value <= DateTimeOffset.UtcNow)
            return (Result<PartnerContext>.Fail(Errors.Forbidden("Credential expired.")), resolved);
        if (app.Status != PartnerStatus.Approved)
            return (Result<PartnerContext>.Fail(Errors.Forbidden("Partner is not approved.")), resolved);
        var scopes = app.ApprovedScopes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!scopes.Contains(requiredScope, StringComparer.Ordinal))
            return (Result<PartnerContext>.Fail(Errors.Forbidden("Scope not granted.")), resolved);
        return (Result<PartnerContext>.Ok(new PartnerContext(app.OrgId, app.PartnerId, found.CredentialId, scopes)), resolved);
    }

    public static bool HasScope(PartnerContext ctx, string scope) =>
        ctx.Scopes.Contains(scope, StringComparer.Ordinal);
}

/// <summary>Callback URL guard. Blocks non-http(s), credentials in URL,
/// loopback/link-local/private/reserved hosts and special-use names — unless
/// the subscription is explicitly flagged test-only (loopback + custom ports
/// allowed there, never for live). DNS rebinding is a documented limitation:
/// live HTTP dispatch is disabled, so a validated URL is never fetched.</summary>
public static class CallbackUrlValidator
{
    public static string? Validate(string? url, bool isTestOnly)
    {
        if (string.IsNullOrWhiteSpace(url)) return "Callback URL is required.";
        url = url.Trim();
        if (url.Length > 1000) return "Callback URL is limited to 1000 characters.";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return "Callback URL must be absolute.";
        if (uri.Scheme is not "http" and not "https") return "Callback URL must use http(s).";
        if (!string.IsNullOrEmpty(uri.UserInfo)) return "Callback URL must not embed credentials.";
        if (uri.HostNameType == UriHostNameType.IPv6)
        {
            if (IPAddress.TryParse(uri.Host, out var ip6) && (IPAddress.IsLoopback(ip6) || ip6.IsIPv6LinkLocal || ip6.IsIPv6Multicast || ip6.IsIPv6SiteLocal))
                return isTestOnly ? null : "Callback host is not publicly routable.";
            if (!isTestOnly) return "Callback host must be a public DNS name.";
            return null;
        }
        if (IPAddress.TryParse(uri.Host, out var ip))
        {
            if (IPAddress.IsLoopback(ip)) return isTestOnly ? null : "Callback host is not publicly routable.";
            var b = ip.GetAddressBytes();
            var priv = b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254) || b[0] is 0 or 127 || (b[0] >= 224);
            if (priv) return isTestOnly ? null : "Callback host is not publicly routable.";
            return isTestOnly ? null : "IP-literal callbacks require explicit review; use a public DNS name.";
        }
        var host = uri.Host.ToLowerInvariant();
        if (host is "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal)
            || host.EndsWith(".local", StringComparison.Ordinal) || host.EndsWith(".internal", StringComparison.Ordinal)
            || host.EndsWith(".invalid", StringComparison.Ordinal) || host.EndsWith(".test", StringComparison.Ordinal))
            return isTestOnly ? null : "Callback host is not publicly routable.";
        if (!isTestOnly && uri.Scheme != "https") return "Live callbacks require https.";
        if (!isTestOnly && !uri.IsDefaultPort) return "Live callbacks must use the default port.";
        return null;
    }
}

public static class DeliveryBackoff
{
    public static TimeSpan Compute(int attempt, TimeSpan maxDelay)
    {
        var seconds = Math.Min(5 * Math.Pow(2, Math.Max(0, attempt)), maxDelay.TotalSeconds);
        return TimeSpan.FromSeconds(seconds);
    }
}
