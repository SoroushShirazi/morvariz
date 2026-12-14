// Feature 46: HMAC-SHA256 webhook signing. Canonical input:
// `{timestamp}.{eventId}.{sha256-hex(payload)}`. Verification is constant-time
// with a bounded timestamp tolerance; every rejection carries a category, never
// the secret.

using System.Security.Cryptography;
using System.Text;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Integration;

public sealed class WebhookSigner : IWebhookSigner
{
    public const string SignatureHeader = "X-DentalLab-Signature";
    public const string TimestampHeader = "X-DentalLab-Timestamp";
    public const string EventIdHeader = "X-DentalLab-Event";
    public const string SecretVersionHeader = "X-DentalLab-Key-Version";
    public const string SchemaVersionHeader = "X-DentalLab-Schema";

    /// <summary>New signing secret: derived per (subscription, version) from the
    /// platform HMAC master secret. Only the shown value can verify signatures;
    /// nothing recoverable is stored.</summary>
    public static (string Raw, int Version) NewSecret(string masterSecret, Guid subscriptionId, int version)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(masterSecret));
        var input = $"{subscriptionId:N}:v{version}";
        var raw = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(input)))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        return (raw, version);
    }

    public static string PayloadHash(string payloadJson)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(payloadJson ?? "{}"))).ToLowerInvariant();
    }

    public string Sign(string secret, string timestamp, string eventId, string payloadJson)
    {
        var input = $"{timestamp}.{eventId}.{PayloadHash(payloadJson)}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
    }

    public bool Verify(string secret, string timestamp, string eventId, string payloadJson,
        string signature, TimeSpan tolerance, DateTimeOffset now, out string? failure)
    {
        failure = null;
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signature))
        {
            failure = "missing-signature";
            return false;
        }
        if (!long.TryParse(timestamp?.Trim(), out var unix))
        {
            failure = "invalid-timestamp";
            return false;
        }
        var at = DateTimeOffset.FromUnixTimeSeconds(unix);
        if (at < now - tolerance || at > now + TimeSpan.FromMinutes(5))
        {
            failure = "stale-timestamp";
            return false;
        }
        var expected = Sign(secret, timestamp!.Trim(), eventId ?? string.Empty, payloadJson ?? "{}");
        var given = signature.Trim().ToLowerInvariant();
        var a = Encoding.ASCII.GetBytes(expected);
        var b = Encoding.ASCII.GetBytes(given);
        if (a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b))
        {
            failure = "signature-mismatch";
            return false;
        }
        return true;
    }
}
