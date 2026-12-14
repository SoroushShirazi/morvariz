// Feature 46: partner webhook delivery options. The monitor interval doubles as
// the worst-case scheduling latency for due deliveries; the worker never
// invents its own retry cadence (per-delivery NextAttemptUtc governs).

namespace DentalLab.Application.Integration;

public sealed class PartnerWebhookOptions
{
    /// <summary>Background delivery worker. Disabled by default so test hosts
    /// and single-purpose deployments never move deliveries implicitly; the
    /// manual process endpoint and replay remain available.</summary>
    public bool WorkerEnabled { get; set; }

    public int IntervalSeconds { get; set; } = 300;

    /// <summary>Per-attempt HTTP timeout for live deliveries.</summary>
    public int HttpTimeoutSeconds { get; set; } = 10;

    /// <summary>Maximum outbound payload bytes (payloads are bounded at fan-out).</summary>
    public int MaxPayloadBytes { get; set; } = 65536;

    /// <summary>Platform HMAC master secret for derived per-subscription signing
    /// keys. Empty means live webhook delivery is unavailable (fail-closed);
    /// test-only subscriptions still simulate. Configure from a secret store.</summary>
    public string HmacMasterSecret { get; set; } = string.Empty;

    public string? MasterSecret() => string.IsNullOrWhiteSpace(HmacMasterSecret) ? null : HmacMasterSecret;

    /// <summary>Maximum accepted signature age for inbound verification guidance
    /// and stale-event rejection.</summary>
    public int TimestampToleranceSeconds { get; set; } = 300;

    /// <summary>Integration activity retention applied by the worker pass.</summary>
    public int ActivityRetentionDays { get; set; } = 90;
}
