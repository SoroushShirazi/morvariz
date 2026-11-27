// MP21: AI budget-guard port (ADR-0020 cost-blowout mitigation). Enforcement
// lives behind this abstraction so CopilotService stays testable; the
// implementation counts audit metadata (never prompts or payloads) per org.
//
// Concurrency contract: CheckAsync is an advisory pre-flight read — two
// concurrent callers can both observe "allowed" and both proceed (audit-backed
// counting has no row to lock). Callers that must NOT overspend the cap under
// concurrency use TryReserveAsync + ReleaseAsync, which EfAiBudgetGuard
// implements atomically (per-org serialization + short-lived in-memory
// reservation ledger). The default methods below preserve source AND binary
// compatibility for existing fakes: they degrade to CheckAsync/no-op.

namespace DentalLab.Application.AI;

public sealed record AiBudgetDecision(
    bool Allowed,
    string? Reason,
    int DailyUsed,
    int DailyCap,
    long MonthlyInputChars,
    long MonthlyBudget);

public interface IAiBudgetGuard
{
    /// <summary>Pre-flight check. Reason is "disabled", "daily-cap" or
    /// "monthly-budget" when denied.</summary>
    Task<AiBudgetDecision> CheckAsync(
        Guid orgId, int estimatedInputChars, CancellationToken ct = default);

    /// <summary>Atomic check-and-hold: returns allowed=false when the cap is
    /// exhausted, otherwise records a short-lived hold for the estimate so a
    /// racing caller observes the pressure. The hold MUST be released with
    /// ReleaseAsync once the real usage row is persisted (or when the call
    /// never reaches a provider). Holds expire on their own to prevent leaks.</summary>
    Task<AiBudgetDecision> TryReserveAsync(
        Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
        CheckAsync(orgId, estimatedInputChars, ct);

    /// <summary>Releases a hold previously taken by TryReserveAsync.
    /// Default: no-op (guards without a ledger, and all test fakes).</summary>
    Task ReleaseAsync(
        Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
        Task.CompletedTask;
}
