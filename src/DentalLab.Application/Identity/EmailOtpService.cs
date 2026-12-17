// M37: email OTP challenge service (passwordless email login building block).
// Security model mirrors OtpService exactly — only the address channel differs:
// - Codes are crypto-random 6-digit (configurable), salted SHA-256 hashed at rest,
//   single-use, time-boxed, attempt-capped, cooldown-gated, row-versioned for
//   atomic consumption (concurrent verifies: exactly one wins, loser fails closed).
// - Verification failure is UNIFORM (no account/challenge disclosure) so the
//   endpoint can stay anti-enumeration.
// - No session/token issuance here: binding a verified challenge to an account
//   is AuthService's decision (existing users only — email OTP never creates
//   accounts, unlike registration).

using DentalLab.Application.Delivery;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DentalLab.Application.Identity;

public sealed record EmailOtpRequestResult(DateTimeOffset ExpiresAtUtc);

public sealed class EmailOtpService(
    IOtpChallengeStore challenges,
    IUnitOfWork uow,
    IDeliveryQueue deliveries,
    IDeliveryGate gate,
    IDeliveryThrottle throttle,
    IClock clock,
    OtpOptions options)
{
    public async Task<Result<EmailOtpRequestResult>> RequestAsync(
        string emailInput, string purpose, CancellationToken ct = default)
    {
        if (!PurposeAllowed(purpose))
            return Result<EmailOtpRequestResult>.Fail(Errors.Validation("Purpose is not allowed."));
        var email = IdentityBinding.NormalizeEmail(emailInput);
        if (email is null)
            return Result<EmailOtpRequestResult>.Fail(Errors.Validation("Email address is invalid."));
        var now = clock.UtcNow;
        var latest = await challenges.FindLatestByEmailAsync(email, purpose, ct);
        if (latest is not null && latest.ConsumedAtUtc is null && latest.ExpiresAtUtc > now
            && (now - latest.LastSentAtUtc).TotalSeconds < options.ResendCooldownSeconds)
            return Result<EmailOtpRequestResult>.Fail(Errors.Conflict("A code was sent recently; wait before requesting another."));

        // Fail-closed BEFORE any row is written: without a provider the
        // endpoint surfaces 503 (never a fake 200), exactly as before.
        if (!gate.CanDeliver(DeliveryChannel.Email, out _))
            throw new InvalidOperationException("Email provider is not configured (Smtp:Provider). Email OTP cannot be delivered.");
        var throttleOutcome = await throttle.CheckAsync(
            DeliveryChannel.Email, DeliveryRecipient.Hash(DeliveryChannel.Email, email), ct);
        if (throttleOutcome.IsFailure) return Result<EmailOtpRequestResult>.Fail(throttleOutcome.Error!);

        var code = GenerateCode(options.CodeLength);
        var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var challenge = new OtpChallenge
        {
            Id = Guid.NewGuid(),
            MobileE164 = string.Empty,
            Email = email,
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
        var messageId = Guid.NewGuid();
        var queued = await deliveries.EnqueueAsync(new DeliveryRequest(
            messageId,
            DeliveryChannel.Email,
            DeliveryPriority.Critical,
            DeliveryTemplate.OtpEmail,
            "fa",
            email,
            JsonSerializer.Serialize(new { to = email, code }),
            challenge.ExpiresAtUtc), Guid.Empty, messageId.ToString("N"), ct);
        if (queued.IsFailure) return Result<EmailOtpRequestResult>.Fail(queued.Error!);
        await uow.SaveChangesAsync(ct);
        return Result<EmailOtpRequestResult>.Ok(new EmailOtpRequestResult(challenge.ExpiresAtUtc));
    }

    public async Task<Result> VerifyAsync(
        string emailInput, string purpose, string codeInput, CancellationToken ct = default)
    {
        var email = IdentityBinding.NormalizeEmail(emailInput);
        if (email is null || !PurposeAllowed(purpose))
            return Result.Fail(Errors.Validation("Code is invalid or expired."));
        var now = clock.UtcNow;
        var latest = await challenges.FindLatestByEmailAsync(email, purpose, ct);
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

    /// <summary>Allowed purposes are the configured named purposes plus the
    /// per-user bound email-change purpose (`email-change:{userId}`) so a change
    /// code requested by one account can never be redeemed by another.</summary>
    private bool PurposeAllowed(string purpose)
    {
        if (string.IsNullOrWhiteSpace(purpose)) return false;
        if (options.AllowedPurposes.Contains(purpose)) return true;
        return purpose.StartsWith(OtpPurposes.EmailChange + ":", StringComparison.Ordinal)
            && Guid.TryParseExact(purpose[(OtpPurposes.EmailChange.Length + 1)..], "N", out _);
    }

    private string Hash(string salt, string code) => OtpService.HashCode(options.CodePepper, "email-otp", salt, code);

    private static bool FixedTimeEquals(string a, string b)
    {
        var ab = Encoding.UTF8.GetBytes(a);
        var bb = Encoding.UTF8.GetBytes(b);
        return ab.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ab, bb);
    }
}
