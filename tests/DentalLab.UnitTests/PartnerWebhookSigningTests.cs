// Feature 46: HMAC webhook signing, backoff schedule, SSRF guard, retry
// classification and scope catalog invariants. Pure unit tests, no I/O.

using DentalLab.Application.Integration;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Integration;

namespace DentalLab.UnitTests;

public sealed class PartnerWebhookSigningTests
{
    [Fact]
    public void Signature_Verifies_And_Detects_Tampering()
    {
        var signer = new WebhookSigner();
        const string payload = "{\"caseNumber\":\"C-1\"}";
        var sig = signer.Sign("s3cret", "1700000000", "evt-1", payload);
        Assert.True(signer.Verify("s3cret", "1700000000", "evt-1", payload, sig,
            TimeSpan.FromMinutes(5), DateTimeOffset.FromUnixTimeSeconds(1700000000), out var ok));
        Assert.Null(ok);
        Assert.False(signer.Verify("s3cret", "1700000000", "evt-1", "{\"caseNumber\":\"C-2\"}", sig,
            TimeSpan.FromMinutes(5), DateTimeOffset.FromUnixTimeSeconds(1700000000), out var tampered));
        Assert.Equal("signature-mismatch", tampered);
        Assert.False(signer.Verify("wrong", "1700000000", "evt-1", payload, sig,
            TimeSpan.FromMinutes(5), DateTimeOffset.FromUnixTimeSeconds(1700000000), out _));
    }

    [Fact]
    public void Signature_Enforces_Timestamp_Tolerance()
    {
        var signer = new WebhookSigner();
        const string payload = "{}";
        var sig = signer.Sign("s3cret", "1699999000", "evt-1", payload);
        var now = DateTimeOffset.FromUnixTimeSeconds(1700000000);
        Assert.False(signer.Verify("s3cret", "1699999000", "evt-1", payload, sig,
            TimeSpan.FromMinutes(5), now, out var stale));
        Assert.Equal("stale-timestamp", stale);
        Assert.False(signer.Verify("s3cret", "not-a-time", "evt-1", payload, sig,
            TimeSpan.FromMinutes(5), now, out var bad));
        Assert.Equal("invalid-timestamp", bad);
        // Future timestamps beyond a small clock-skew allowance are rejected.
        Assert.False(signer.Verify("s3cret", "1800000000", "evt-1", payload,
            signer.Sign("s3cret", "1800000000", "evt-1", payload),
            TimeSpan.FromMinutes(5), now, out var future));
        Assert.Equal("stale-timestamp", future);
    }

    [Fact]
    public void Derived_Secrets_Are_Stable_Per_Subscription_And_Version()
    {
        var id = Guid.NewGuid();
        var (a, va) = WebhookSigner.NewSecret("master", id, 1);
        var (b, _) = WebhookSigner.NewSecret("master", id, 1);
        var (c, vc) = WebhookSigner.NewSecret("master", id, 2);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        Assert.Equal(1, va);
        Assert.Equal(2, vc);
        var (d, _) = WebhookSigner.NewSecret("other-master", id, 1);
        Assert.NotEqual(a, d);
        Assert.False(a.Contains('+') || a.Contains('/') || a.Contains('='));
    }

    [Fact]
    public void Backoff_Is_Exponential_Capped_And_Deterministic()
    {
        var cap = TimeSpan.FromMinutes(30);
        Assert.Equal(TimeSpan.FromSeconds(10), DeliveryBackoff.Compute(1, cap));
        Assert.Equal(TimeSpan.FromSeconds(20), DeliveryBackoff.Compute(2, cap));
        Assert.Equal(TimeSpan.FromMinutes(30), DeliveryBackoff.Compute(10, cap));
        Assert.Equal(TimeSpan.FromMinutes(30), DeliveryBackoff.Compute(100, cap));
    }

    [Fact]
    public void Retry_Classification_Matches_Policy()
    {
        Assert.True(WebhookFailureCategories.IsRetryable(WebhookFailureCategories.Timeout, null));
        Assert.True(WebhookFailureCategories.IsRetryable(WebhookFailureCategories.Http5xx, 503));
        Assert.True(WebhookFailureCategories.IsRetryable(WebhookFailureCategories.Http429, 429));
        Assert.False(WebhookFailureCategories.IsRetryable(WebhookFailureCategories.Http4xx, 404));
        Assert.False(WebhookFailureCategories.IsRetryable(WebhookFailureCategories.Http4xx, 403));
        Assert.False(WebhookFailureCategories.IsRetryable(WebhookFailureCategories.Simulated, 200));
        Assert.False(WebhookFailureCategories.IsRetryable(WebhookFailureCategories.Disabled, null));
    }

    [Fact]
    public void Ssrf_Guard_Blocks_Private_Targets_For_Live_Subscriptions()
    {
        Assert.NotNull(CallbackUrlValidator.Validate("http://169.254.169.254/hook", false));
        Assert.NotNull(CallbackUrlValidator.Validate("http://localhost:9999/hook", false));
        Assert.NotNull(CallbackUrlValidator.Validate("http://192.168.1.10/hook", false));
        Assert.NotNull(CallbackUrlValidator.Validate("http://example.com:8080/hook", false));
        Assert.NotNull(CallbackUrlValidator.Validate("http://hooks.example.com/hook", false));
        Assert.NotNull(CallbackUrlValidator.Validate("ftp://hooks.example.com/hook", false));
        Assert.Null(CallbackUrlValidator.Validate("https://hooks.example.com/hook", false));
        // Test-only subscriptions may use loopback for isolated verification.
        Assert.Null(CallbackUrlValidator.Validate("http://localhost:9/hook", true));
        Assert.Null(CallbackUrlValidator.Validate("http://127.0.0.1:9999/hook", true));
    }

    [Fact]
    public void Orders_Scopes_Remain_Reserved_Without_Endpoints()
    {
        Assert.Contains("partner.orders.submit", PartnerScopes.All, StringComparer.Ordinal);
        Assert.Contains("partner.orders.read", PartnerScopes.All, StringComparer.Ordinal);
    }
}
