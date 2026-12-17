// M35: OTP challenge/verify contract (SMS login building block).
// - Codes are crypto-random 6-digit, salted SHA-256 hashed at rest, single-use.
// - Resend cooldown + attempt cap enforced server-side (injectable clock).
// - Verification failure is UNIFORM (no account/challenge disclosure).
// - No session/token issuance here: binding a verified challenge to an
//   account is a separate product decision (legacy email login untouched).

using DentalLab.Application.Delivery;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using System.ComponentModel.DataAnnotations;

namespace DentalLab.Application.Identity;

public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    [Range(4, 10)]
    public int CodeLength { get; set; } = 6;
    [Range(1, 30)]
    public int TtlMinutes { get; set; } = 5;
    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 5;
    [Range(0, 600)]
    public int ResendCooldownSeconds { get; set; } = 60;
    /// <summary>Purposes the API will issue/verify challenges for.
    /// Unknown client-supplied purposes are rejected (no open-ended challenges).
    /// email-login rides the same table on the email channel.</summary>
    public List<string> AllowedPurposes { get; set; } = [OtpPurposes.Login, OtpPurposes.Link, OtpPurposes.EmailLogin, OtpPurposes.EmailChange];
    /// <summary>Server-side pepper for national-code HMAC (exact-match lookup without
    /// plaintext storage). REQUIRED: empty pepper fails startup validation. Production
    /// MUST supply it via environment/secret store, never committed.</summary>
    [MinLength(16, ErrorMessage = "NationalCodePepper must be at least 16 characters.")]
    public string NationalCodePepper { get; set; } = string.Empty;

    /// <summary>Server-side key for the HMAC-SHA256 of OTP codes at rest. REQUIRED:
    /// a low-entropy numeric code must never be stored as a plain salted fast hash —
    /// anyone reading the database could enumerate every active code offline. The
    /// pepper is a separate secret from NationalCodePepper (no key reuse).</summary>
    [MinLength(16, ErrorMessage = "CodePepper must be at least 16 characters.")]
    public string CodePepper { get; set; } = string.Empty;
}

public sealed record OtpRequestResult(Guid ChallengeId, DateTimeOffset ExpiresAtUtc);

public sealed class OtpService(
    IOtpChallengeStore challenges,
    IUnitOfWork uow,
    IDeliveryQueue deliveries,
    IDeliveryGate gate,
    IDeliveryThrottle throttle,
    IClock clock,
    OtpOptions options)
{
    public async Task<Result<OtpRequestResult>> RequestAsync(
        string mobileInput, string purpose, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(purpose) || !options.AllowedPurposes.Contains(purpose))
            return Result<OtpRequestResult>.Fail(Errors.Validation("Purpose is not allowed."));
        if (!IranianMobile.TryNormalize(mobileInput, out var mobile))
            return Result<OtpRequestResult>.Fail(Errors.Validation("Mobile number is invalid."));
        var now = clock.UtcNow;
        var latest = await challenges.FindLatestAsync(mobile, purpose, ct);
        if (latest is not null && latest.ConsumedAtUtc is null && latest.ExpiresAtUtc > now
            && (now - latest.LastSentAtUtc).TotalSeconds < options.ResendCooldownSeconds)
            return Result<OtpRequestResult>.Fail(Errors.Conflict("A code was sent recently; wait before requesting another."));

        // Fail-closed BEFORE any row is written: without a provider the
        // endpoint surfaces 503 (never a fake 200), exactly as before.
        if (!gate.CanDeliver(DeliveryChannel.Sms, out _))
            throw new InvalidOperationException("SMS provider is not configured (Sms:Provider). OTP cannot be delivered.");
        var throttleOutcome = await throttle.CheckAsync(
            DeliveryChannel.Sms, DeliveryRecipient.Hash(DeliveryChannel.Sms, mobile), ct);
        if (throttleOutcome.IsFailure) return Result<OtpRequestResult>.Fail(throttleOutcome.Error!);

        var code = GenerateCode(options.CodeLength);
        var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var challenge = new OtpChallenge
        {
            Id = Guid.NewGuid(),
            MobileE164 = mobile,
            Purpose = purpose,
            CodeSalt = salt,
            CodeHash = Hash(salt, code),
            ExpiresAtUtc = now.AddMinutes(options.TtlMinutes),
            AttemptCount = 0,
            MaxAttempts = options.MaxAttempts,
            LastSentAtUtc = now,
            CreatedAtUtc = now,
        };
        await challenges.AddAsync(challenge, ct);
        // Transactional outbox: challenge row + delivery job commit together.
        // A crash can never leave "challenge without SMS" or "SMS without
        // challenge". The code lives in the queue row only until redaction.
        var messageId = Guid.NewGuid();
        var queued = await deliveries.EnqueueAsync(new DeliveryRequest(
            messageId,
            DeliveryChannel.Sms,
            DeliveryPriority.Critical,
            DeliveryTemplate.OtpSms,
            "fa",
            mobile,
            JsonSerializer.Serialize(new { to = mobile, code }),
            challenge.ExpiresAtUtc), Guid.Empty, messageId.ToString("N"), ct);
        if (queued.IsFailure) return Result<OtpRequestResult>.Fail(queued.Error!);
        await uow.SaveChangesAsync(ct);
        return Result<OtpRequestResult>.Ok(new OtpRequestResult(challenge.Id, challenge.ExpiresAtUtc));
    }

    public async Task<Result> VerifyAsync(
        string mobileInput, string purpose, string codeInput, CancellationToken ct = default)
    {
        if (!IranianMobile.TryNormalize(mobileInput, out var mobile))
            return Result.Fail(Errors.Validation("Code is invalid or expired."));
        if (string.IsNullOrWhiteSpace(purpose) || !options.AllowedPurposes.Contains(purpose))
            return Result.Fail(Errors.Validation("Code is invalid or expired."));
        var now = clock.UtcNow;
        var latest = await challenges.FindLatestAsync(mobile, purpose, ct);
        if (latest is null || latest.ConsumedAtUtc is not null || latest.ExpiresAtUtc <= now
            || latest.AttemptCount >= latest.MaxAttempts)
            return Result.Fail(Errors.Validation("Code is invalid or expired."));
        var code = (codeInput ?? string.Empty).Trim();
        if (!FixedTimeEquals(Hash(latest.CodeSalt, code), latest.CodeHash))
        {
            latest.AttemptCount++;
            await challenges.UpdateAsync(latest, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException) { /* lost a race: fail closed, uniform message */ }
            return Result.Fail(Errors.Validation("Code is invalid or expired."));
        }
        latest.ConsumedAtUtc = now;
        await challenges.UpdateAsync(latest, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            // Another request consumed the challenge first: single-use holds, fail closed.
            return Result.Fail(Errors.Validation("Code is invalid or expired."));
        }
        return Result.Ok();
    }

    private static string GenerateCode(int length)
    {
        var sb = new StringBuilder(length);
        for (var i = 0; i < length; i++) sb.Append(RandomNumberGenerator.GetInt32(0, 10));
        return sb.ToString();
    }

    /// <summary>Keyed hash of an OTP code: HMAC-SHA256 under the server-held pepper.
    /// The salt is stored beside the hash, so a plain SHA-256 would let a database
    /// reader brute-force the 6-digit code space instantly; without the pepper the
    /// stored digest is useless.</summary>
    private string Hash(string salt, string code) => HashCode(options.CodePepper, "otp", salt, code);

    internal static string HashCode(string pepper, string channel, string salt, string code)
    {
        if (string.IsNullOrEmpty(pepper))
            throw new InvalidOperationException("Otp:CodePepper is not configured.");
        var key = Encoding.UTF8.GetBytes(pepper);
        var payload = Encoding.UTF8.GetBytes($"{channel}:{salt}:{code}");
        return Convert.ToHexString(HMACSHA256.HashData(key, payload));
    }
    private static bool FixedTimeEquals(string a, string b)
    {
        var ab = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ab.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ab, bb);
    }
}
