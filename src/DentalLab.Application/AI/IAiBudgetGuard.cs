// MP21: AI budget-guard port (ADR-0020 cost-blowout mitigation). Enforcement
// lives behind this abstraction so CopilotService stays testable; the
// implementation counts audit metadata (never prompts or payloads) per org.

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
}
