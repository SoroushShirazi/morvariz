// M35: OTP challenge truth (SMS login building block, provider-agnostic).
// Raw codes are NEVER persisted — only a per-challenge salt + SHA-256 hash. Mobile is stored in
// canonical E.164 (see IranianMobile). No account-existence signal leaks:
// verification failure is uniform regardless of cause.

namespace DentalLab.Domain.Identity;

public static class OtpPurposes
{
    public const string Login = "login";
    public const string Recovery = "recovery";
    public const string Link = "link";
    /// <summary>M37 email OTP login: a code delivered to the address itself
    /// proves ownership, so no second factor (national code) is involved —
    /// unlike the mobile channel, which binds mobile + national code.</summary>
    public const string EmailLogin = "email-login";
    /// <summary>Phase 10 Identity Center: email-change ownership proof. Reuses the
    /// same salted-hash/single-use/time-boxed challenge primitive; a verified
    /// challenge authorizes exactly one address replacement, never a login.</summary>
    public const string EmailChange = "email-change";
}

public sealed class OtpChallenge
{
    public Guid Id { get; set; }
    public string MobileE164 { get; set; } = string.Empty;
    /// <summary>Email channel (M37 email OTP): normalized lowercase at write
    /// time. Null for mobile challenges; the purpose decides which channel a
    /// row belongs to — never both.</summary>
    public string? Email { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string CodeSalt { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; }
    public DateTimeOffset LastSentAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    /// <summary>Optimistic-concurrency token: two simultaneous verifies cannot both
    /// consume the challenge — the loser gets a concurrency conflict (uniform failure).</summary>
    public byte[] RowVersion { get; set; } = [];
}
