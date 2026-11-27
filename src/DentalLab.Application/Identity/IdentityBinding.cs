// M36: account-level mobile/national-code binding primitives.
// - National codes are NEVER stored as plaintext: HMAC-SHA256 with a server-side
//   pepper (OtpOptions.NationalCodePepper) gives a deterministic, unique-indexable
//   lookup token that resists offline cracking without the pepper.
// - Mobile is stored E.164 (needed for delivery + UX masking, same sensitivity
//   class as the already-stored email); logs/audits only ever carry the masked form.

using System.Security.Cryptography;
using System.Text;
using DentalLab.Domain.Identity;

namespace DentalLab.Application.Identity;

public static class IdentityBinding
{
    public static string HashNationalCode(string pepper, string nationalCodeInput)
    {
        var digits = IranianNationalCode.NormalizeDigits(nationalCodeInput)
            ?? throw new ArgumentException("National code is invalid.", nameof(nationalCodeInput));
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(pepper));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"national-code:{digits}")));
    }

    public static bool MatchesNationalCode(string pepper, string? storedHash, string nationalCodeInput)
    {
        if (string.IsNullOrEmpty(storedHash)) return false;
        string candidate;
        try { candidate = HashNationalCode(pepper, nationalCodeInput); }
        catch (ArgumentException) { return false; }
        var a = Encoding.UTF8.GetBytes(candidate);
        var b = Encoding.UTF8.GetBytes(storedHash);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    /// <summary>Log/audit-safe mobile: +98912****01 (prefix + last 2 digits).</summary>
    public static string MaskMobile(string mobileE164)
    {
        if (string.IsNullOrEmpty(mobileE164) || mobileE164.Length < 6) return "***";
        return mobileE164[..5] + "****" + mobileE164[^2..];
    }

    /// <summary>Log/audit-safe email: j***@lab.test (first char + domain).
    /// Never the full address in logs.</summary>
    public static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "***";
        var at = email.IndexOf('@');
        if (at <= 0) return "***";
        var domain = email[(at + 1)..];
        if (string.IsNullOrEmpty(domain)) return "***";
        return $"{email[0]}***@{domain}";
    }

    /// <summary>Canonical email key: trimmed + lowercased (invariant).
    /// Lookup and storage must always use this form.</summary>
    public static string? NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var trimmed = email.Trim();
        if (trimmed.Length > 320 || !trimmed.Contains('@')) return null;
        return trimmed.ToLowerInvariant();
    }
}
