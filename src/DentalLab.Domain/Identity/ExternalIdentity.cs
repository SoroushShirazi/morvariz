// Identity linkage: one internal user, many external provider identities.
// A row exists only AFTER the provider's own cryptographic verification
// (ID token / auth code exchange) — never from an unverified email claim.
// Uniqueness is database-enforced: one (Provider, ProviderSubject) pair
// belongs to exactly one user, which makes duplicate/parallel linking
// attempts fail closed at the constraint instead of forking identities.

namespace DentalLab.Domain.Identity;

public static class ExternalProviders
{
    public const string Google = "google";
    public const string Facebook = "facebook";
    public const string Apple = "apple";
}

public sealed class ExternalIdentity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Provider { get; set; } = string.Empty;
    /// <summary>OPAQUE provider subject (sub). Never a guessable email address.</summary>
    public string ProviderSubject { get; set; } = string.Empty;
    public string? ProviderEmail { get; set; }
    /// <summary>True only when the provider itself asserted verification
    /// (e.g. Google email_verified=true, Apple private-relay verified).</summary>
    public bool ProviderEmailVerified { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset LastAuthenticatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
