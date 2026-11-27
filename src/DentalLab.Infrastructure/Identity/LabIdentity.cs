// M04: credential identity (ASP.NET Core Identity storage ONLY — ADR-0005).
// Authorization truth lives in Domain membership/role tables; this type carries NO permissions.

using Microsoft.AspNetCore.Identity;

namespace DentalLab.Infrastructure.Identity;

public sealed class LabUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    /// <summary>Canonical E.164 mobile (M36, account-level). Null until the owner links
    /// and verifies it via OTP. Unique when set: one mobile belongs to one account.</summary>
    public string? MobileE164 { get; set; }
    public DateTimeOffset? MobileVerifiedAtUtc { get; set; }
    /// <summary>HMAC(pepper, national-code digits) — exact-match lookup token, never plaintext.</summary>
    public string? NationalCodeHash { get; set; }
    public DateTimeOffset? NationalCodeVerifiedAtUtc { get; set; }
}

public sealed class LabRole : IdentityRole<Guid>
{
    // Reserved for Identity-framework compatibility. Org-scoped authorization roles are
    // Domain OrgRole rows (identity.OrgRoles), NOT these rows. These stay empty by design.
}
