// M04: opaque single-use security tokens (password reset, email confirm).
// Deliberately NOT Identity DataProtection tokens: storage-backed, hashed, expiring, consumable,
// auditable — and honest about delivery (senders never claim provider delivery).

namespace DentalLab.Domain.Identity;

public static class SecurityTokenPurposes
{
    public const string PasswordReset = "password-reset";
    public const string EmailConfirm = "email-confirm";
}

public sealed class SecurityToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
