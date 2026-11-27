// Webhook retry policy: exponential backoff with "equal jitter".
//
// The base curve (5s * 2^attempt, capped at 30 minutes) is identical to the
// historic DeliveryBackoff schedule so adopting this policy never changes the
// worst-case retry budget — it only spreads synchronized retries after a mass
// outage (thundering herd) by randomizing each delay into [delay/2, delay].
// Randomness is injectable so the schedule stays unit-testable.
//
// Adoption note: DeliveryService (Application layer, owned outside this
// workstream) still calls DeliveryBackoff.Compute when it sets NextAttemptUtc.
// Switching its FailAsync/MarkFailedAsync call sites to
// WebhookRetryPolicy.ComputeNextAttempt is a one-line-per-site change and is
// tracked as a handoff in docs/engineering/webhook-delivery.md.

namespace DentalLab.Infrastructure.Integration.Dispatch;

public static class WebhookRetryPolicy
{
    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(30);

    private const double BaseSeconds = 5;

    /// <summary>Delay before the next attempt. Attempt is the 1-based count
    /// AFTER incrementing (matches DeliveryService.FailAsync semantics).</summary>
    public static TimeSpan ComputeDelay(int attempt, TimeSpan maxDelay, Random? rng = null)
    {
        var ceiling = Math.Min(
            BaseSeconds * Math.Pow(2, Math.Max(0, attempt)),
            maxDelay.TotalSeconds);
        // Equal jitter: half deterministic (preserves backoff growth), half
        // uniform (decorrelates retries that failed at the same instant).
        var half = ceiling / 2;
        var jitter = (rng ?? Random.Shared).NextDouble() * half;
        return TimeSpan.FromSeconds(half + jitter);
    }

    public static TimeSpan ComputeDelay(int attempt, Random? rng = null) =>
        ComputeDelay(attempt, MaxDelay, rng);

    public static DateTimeOffset ComputeNextAttempt(
        int attempt, DateTimeOffset now, TimeSpan maxDelay, Random? rng = null) =>
        now.Add(ComputeDelay(attempt, maxDelay, rng));

    public static DateTimeOffset ComputeNextAttempt(
        int attempt, DateTimeOffset now, Random? rng = null) =>
        ComputeNextAttempt(attempt, now, MaxDelay, rng);
}
