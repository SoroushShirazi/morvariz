// Delivery lifecycle pure contracts: signature/replay protection, failure
// classification, canonical recipient hashing and receipt status semantics.
// No database, no clock, no provider.

using System.Text;
using DentalLab.Application.Delivery;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Options;

namespace DentalLab.UnitTests;

public sealed class DeliveryLifecycleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-23T10:00:00Z");

    [Fact]
    public void Signature_accepts_exact_body_and_rejects_tampering_or_stale_timestamp()
    {
        const string secret = "test-secret-0123456789abcdef";
        const string body = "{\"eventId\":\"evt-1\",\"status\":\"delivered\"}";
        var unix = Now.ToUnixTimeSeconds().ToString();
        var signature = DeliveryWebhookSignature.Compute(secret, unix, body);

        Assert.True(DeliveryWebhookSignature.Verify(
            secret, unix, signature, body, Now, 300, out var error), error);
        Assert.False(DeliveryWebhookSignature.Verify(
            secret, unix, signature, body + " ", Now, 300, out error));
        Assert.Contains("Signature", error);
        Assert.False(DeliveryWebhookSignature.Verify(
            secret, (Now.AddMinutes(-6)).ToUnixTimeSeconds().ToString(), signature, body,
            Now, 300, out error));
        Assert.Contains("window", error);
    }

    [Fact]
    public void Signature_accepts_sha256_prefix_case_insensitively_and_rejects_missing_parts()
    {
        const string secret = "test-secret-0123456789abcdef";
        const string body = "{}";
        var unix = Now.ToUnixTimeSeconds().ToString();
        var signature = DeliveryWebhookSignature.Compute(secret, unix, body).ToUpperInvariant();

        Assert.True(DeliveryWebhookSignature.Verify(secret, unix, signature, body, Now, 300, out _));
        Assert.False(DeliveryWebhookSignature.Verify(secret, null, signature, body, Now, 300, out _));
        Assert.False(DeliveryWebhookSignature.Verify(secret, unix, null, body, Now, 300, out _));
    }

    [Fact]
    public void Failure_classifier_returns_stable_pii_free_codes()
    {
        Assert.Equal(DeliveryFailureClassifier.Timeout,
            DeliveryFailureClassifier.Classify(new TaskCanceledException()));
        Assert.Equal(DeliveryFailureClassifier.InvalidPayload,
            DeliveryFailureClassifier.Classify(new System.Text.Json.JsonException("bad")));
        Assert.Equal(DeliveryFailureClassifier.Unavailable,
            DeliveryFailureClassifier.Classify(new HttpRequestException("down")));
        Assert.Equal(DeliveryFailureClassifier.Throttled,
            DeliveryFailureClassifier.Classify(new InvalidOperationException("rate-limited by provider")));
        Assert.Equal(DeliveryFailureClassifier.Unknown,
            DeliveryFailureClassifier.Classify(new InvalidOperationException("something else")));
        Assert.DoesNotContain("something else",
            DeliveryFailureClassifier.Classify(new InvalidOperationException("something else")));
    }

    [Fact]
    public void Recipient_hash_normalizes_email_but_not_sms()
    {
        var a = DeliveryRecipient.HashNormalized(DeliveryChannel.Email, "User@Example.COM");
        var b = DeliveryRecipient.HashNormalized(DeliveryChannel.Email, " user@example.com ");
        Assert.Equal(a, b);
        Assert.Equal(64, a.Length);

        var sms1 = DeliveryRecipient.HashNormalized(DeliveryChannel.Sms, "+989120000001");
        var sms2 = DeliveryRecipient.HashNormalized(DeliveryChannel.Sms, "+989120000002");
        Assert.NotEqual(sms1, sms2);
        Assert.NotEqual(sms1, DeliveryRecipient.HashNormalized(DeliveryChannel.Email, "+989120000001"));
    }

    [Fact]
    public void Only_bounce_and_complaint_suppress_by_default()
    {
        Assert.True(DeliveryReceiptStatuses.IsSuppressing(DeliveryReceiptStatus.Bounced));
        Assert.True(DeliveryReceiptStatuses.IsSuppressing(DeliveryReceiptStatus.Complained));
        Assert.False(DeliveryReceiptStatuses.IsSuppressing(DeliveryReceiptStatus.Delivered));
        Assert.False(DeliveryReceiptStatuses.IsSuppressing(DeliveryReceiptStatus.Failed));

        Assert.True(DeliveryReceiptStatuses.TryParse("DELIVERED", out var delivered));
        Assert.Equal(DeliveryReceiptStatus.Delivered, delivered);
        Assert.False(DeliveryReceiptStatuses.TryParse("made-up", out _));
    }

    [Fact]
    public async Task Webhook_fails_closed_when_no_secret_is_configured()
    {
        var service = new DeliveryWebhookService(
            null!, null!, null!, Options.Create(new DeliveryWebhookOptions()), new Clock());
        var result = await service.HandleAsync("file", "{}", null, null);
        Assert.True(result.IsFailure);
        Assert.Equal("dependency-unavailable", result.Error!.Code);
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => Now;
    }
}
