// M04: JWT access tokens (ADR-0005 amendment: token format decision).
// Short-lived (15m default), signed HS256 with an env-held key (≥32 chars, fail-fast).
// Claims: sub, membership_id, org, branch?, perms[], MV (membership token version for revocation).

using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DentalLab.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; set; } = "dentallab";
    [Required] public string Audience { get; set; } = "dentallab-api";
    [Required, MinLength(32)] public string SigningKey { get; set; } = string.Empty;
    [Range(1, 120)] public int AccessMinutes { get; set; } = 15;
}

public sealed class JwtIssuer(IOptions<JwtOptions> options, Domain.Common.IClock clock) : IJwtIssuer
{
    public (string Token, DateTimeOffset ExpiresAt) IssueAccessToken(
        Guid userId, Membership membership, IReadOnlyList<string> permissions, Guid? portalClinicId = null)
    {
        var expiresAt = clock.UtcNow.AddMinutes(options.Value.AccessMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("membership_id", membership.MembershipId.ToString()),
            new("org", membership.OrgId.ToString()),
            new("mv", membership.TokenVersion.ToString())
        };
        if (membership.BranchId.HasValue) claims.Add(new Claim("branch", membership.BranchId.Value.ToString()));
        // G06-S1: portal audience marker. Informational only — the middleware
        // re-checks the scope store per request and anonymous portal checks
        // never rely on this claim alone.
        if (portalClinicId.HasValue) claims.Add(new Claim("portal_clinic", portalClinicId.Value.ToString()));
        claims.AddRange(permissions.Distinct(StringComparer.Ordinal).Select(p => new Claim("perm", p)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SigningKey));
        var jwt = new JwtSecurityToken(
            issuer: options.Value.Issuer,
            audience: options.Value.Audience,
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(jwt), expiresAt);
    }

    public (string Token, DateTimeOffset ExpiresAt) IssueMemberlessToken(Guid userId)
    {
        var expiresAt = clock.UtcNow.AddMinutes(options.Value.AccessMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new("memberless", "true")
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.SigningKey));
        var jwt = new JwtSecurityToken(
            issuer: options.Value.Issuer,
            audience: options.Value.Audience,
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(jwt), expiresAt);
    }
}
