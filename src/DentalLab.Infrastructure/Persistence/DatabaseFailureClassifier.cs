// M03/M06: database failure classification (AUD-007 follow-up, 503 incident 2026-10-20).
// The distinction that matters:
//   * client aborts / cancellations are NOT outages — they must never become 503;
//   * unique/FK/deadlock conflicts are data conflicts (409), not dependency outages;
//   * only genuine connectivity/timeout/resource failures are dependency-unavailable (503).
// Lives in Infrastructure (the only layer allowed to know SqlClient) so the API stays
// free of EF/SqlClient policy and the rules stay unit-testable without a database.

using Microsoft.Data.SqlClient;

namespace DentalLab.Infrastructure.Persistence;

public enum DatabaseFailureKind
{
    /// <summary>Caller went away (browser navigation/reload/double-submit). No response is possible.</summary>
    ClientCancelled,
    /// <summary>Unique key, FK, or deadlock: the request conflicts with existing/parallel state.</summary>
    Conflict,
    /// <summary>Real connectivity/timeout/resource failure.</summary>
    DependencyUnavailable,
    /// <summary>Anything else (bugs must stay 500, never be hidden as 503).</summary>
    Unknown
}

public static class DatabaseFailureClassifier
{
    // SQL Server error numbers that genuinely mean "the database is unavailable right now".
    // Note: 1205 (deadlock victim) lives only in Conflicts below — it is transient
    // contention retried as a conflict, never an outage.
    private static readonly HashSet<int> Unavailable = new()
    {
        -1,     // connection-level failure
        -2,     // timeout (but see cancellation check first)
        53,     // network path not found
        64,     // connection reset
        233,    // connection init failure
        4060,   // cannot open database
        40197,  // service error (failover)
        40501,  // service busy
        40613,  // database currently unavailable
        49918,  // not enough resources
        49919,
        49920
    };

    private static readonly HashSet<int> Conflicts = new() { 2601, 2627, 547, 1205 };

    /// <summary>Pure mapping for SQL Server error numbers (testable without a live connection).</summary>
    public static DatabaseFailureKind ClassifySqlNumber(int number)
    {
        if (Conflicts.Contains(number)) return DatabaseFailureKind.Conflict;
        if (Unavailable.Contains(number)) return DatabaseFailureKind.DependencyUnavailable;
        return DatabaseFailureKind.Unknown;
    }

    /// <summary>True when the exception chain represents cancellation rather than failure.</summary>
    public static bool IsCancellation(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is OperationCanceledException) return true;
            if (current is TaskCanceledException) return true;
            if (current is SqlException sql && IsCancellationSql(sql)) return true;
        }
        return false;
    }

    /// <summary>
    /// Classifies the failure. <paramref name="requestAborted"/> wins: once the caller is gone,
    /// no error classification can be delivered and surfacing 503 would be a lie.
    /// </summary>
    public static DatabaseFailureKind Classify(Exception? exception, bool requestAborted)
    {
        if (requestAborted || IsCancellation(exception)) return DatabaseFailureKind.ClientCancelled;
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is TimeoutException) return DatabaseFailureKind.DependencyUnavailable;
            if (current is not SqlException sql) continue;
            var mapped = ClassifySqlNumber(sql.Number);
            if (mapped != DatabaseFailureKind.Unknown) return mapped;
        }
        return DatabaseFailureKind.Unknown;
    }

    private static bool IsCancellationSql(SqlException sql)
    {
        // "Operation cancelled by user", "batch is aborted ... abort signal sent from client",
        // and the generic timeout that carries a canceled token rather than a dead server.
        if (sql.Number == -2 && sql.Message.Contains("cancel", StringComparison.OrdinalIgnoreCase))
            return true;
        return sql.Message.Contains("Operation cancelled by user", StringComparison.OrdinalIgnoreCase)
            || sql.Message.Contains("batch is aborted", StringComparison.OrdinalIgnoreCase)
            || sql.Message.Contains("abort signal sent from client", StringComparison.OrdinalIgnoreCase);
    }
}
