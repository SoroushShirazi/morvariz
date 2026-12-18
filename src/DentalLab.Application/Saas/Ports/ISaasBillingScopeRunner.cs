// Port for re-entering SaaS billing webhook processing in a FRESH DI scope.
// The claim transaction is Serializable: a contention loser must retry on a new
// DbContext/unit of work so it observes the winner's committed row; and after a
// dispatch failure the Failed marker is written on a clean tracker because the
// claim transaction rolled back. Scope creation belongs to the composition root,
// so the runner lives in Infrastructure behind this port.

using DentalLab.Domain.Common;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas.Ports;

public interface ISaasBillingScopeRunner
{
    /// <summary>Retries the webhook in a fresh scope with the remaining contention budget.</summary>
    Task<Result> RetryWebhookInFreshScopeAsync(
        string rawBody, string? signature, int contentionBudget, CancellationToken ct = default);

    /// <summary>Persists the Failed inbox marker in a fresh scope (best-effort).</summary>
    Task PersistFailureInFreshScopeAsync(
        BillingWebhookEvent incoming, string rawBody, string? failureMessage, CancellationToken ct = default);
}
