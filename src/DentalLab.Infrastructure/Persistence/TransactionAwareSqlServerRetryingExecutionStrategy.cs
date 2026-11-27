// W1: SQL Server transient-failure retry (deadlocks 1205, network blips).
// EF refuses to run a retrying strategy inside a user-initiated transaction because
// replaying that block could double-post business effects. Instead of surfacing the
// provider's InvalidOperationException (and a 500), retries are suspended while an
// explicit transaction is open: those paths execute once and keep their existing
// 1205 -> 409 conflict mapping. Every other command retries up to RetryCount times;
// EF logs each retry (ExecutionStrategyRetrying) with the exception and delay.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DentalLab.Infrastructure.Persistence;

public sealed class TransactionAwareSqlServerRetryingExecutionStrategy(
    ExecutionStrategyDependencies dependencies)
    : SqlServerRetryingExecutionStrategy(dependencies, RetryCount, MaxRetryDelay, errorNumbersToAdd: null)
{
    public const int RetryCount = 3;
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(5);

    // RetriesOnFailure is evaluated by EF while its service provider is initializing
    // (e.g. building query-cache dependencies), so it must not resolve services itself:
    // re-entering DI there deadlocks concurrent first queries. The base value is enough;
    // the open-transaction guard lives in ShouldRetryOn, which runs during execution.
    // The base Execute loop retries whenever ShouldRetryOn says so, independently of
    // RetriesOnFailure. Refuse retries while an explicit transaction is open so its
    // already-written statements are never replayed (no double-post); the original
    // 1205 then keeps flowing through the existing 409 conflict mapping.
    protected override bool ShouldRetryOn(Exception exception) =>
        Dependencies.CurrentContext.Context.Database.CurrentTransaction is null
        && base.ShouldRetryOn(exception);
}
