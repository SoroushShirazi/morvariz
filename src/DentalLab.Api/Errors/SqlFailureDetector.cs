// Database failures at the REQUEST BOUNDARY. The global EF retry strategy is
// deliberately off (commit a225ee7: EF refuses user-initiated transactions under
// a retrying strategy, and org/role writes need them), so a transient SQL Server
// failure must be recognised and mapped here instead of surfacing as an
// unhandled 500. Evidence: SqlException 1205 (deadlock victim) -> 500 with no
// actionable body.
//
// The detector unwraps the whole exception graph — DbUpdateException, DbException
// and SqlException — including AggregateException branches (parallel queries),
// which a plain InnerException walk misses. Only the SQL Server error NUMBER is
// used; message text (which can carry SQL, table names and server names) is
// NEVER echoed to the client.

using Microsoft.Data.SqlClient;

namespace DentalLab.Api.Errors;

public enum SqlFailureCategory
{
    /// <summary>Deadlock victim (1205) / lock request timeout (1222): nothing was saved, retry is safe.</summary>
    RetryableConflict,
    /// <summary>Unique key / constraint violation: the data conflicts, blind retry will fail again.</summary>
    DataConflict,
    /// <summary>Genuine connectivity/resource outage: retry shortly.</summary>
    TemporaryUnavailable
}

public readonly record struct SqlFailure(SqlFailureCategory Category, int Number);

public static class SqlFailureDetector
{
    // 1205 = deadlock victim, 1222 = lock request time-out.
    private static readonly HashSet<int> RetryableConflicts = [1205, 1222];

    // Unique key / primary key / FK violations — a data conflict, not an outage.
    private static readonly HashSet<int> DataConflicts = [2601, 2627, 547];

    // Transient connectivity/resource failures (SQL Server / Azure SQL).
    private static readonly HashSet<int> TemporaryUnavailable =
    [
        -2,     // timeout
        233,    // connection init failure
        4060,   // cannot open database
        10053,  // connection aborted
        10054,  // connection reset by peer
        40197,  // service error / failover
        40501,  // service busy
        40613,  // database currently unavailable
        49918,  // not enough resources
        49919,
        49920
    ];

    /// <summary>Pure number mapping (testable without a live connection).</summary>
    public static bool TryMap(int number, out SqlFailure failure)
    {
        if (RetryableConflicts.Contains(number))
        {
            failure = new SqlFailure(SqlFailureCategory.RetryableConflict, number);
            return true;
        }
        if (DataConflicts.Contains(number))
        {
            failure = new SqlFailure(SqlFailureCategory.DataConflict, number);
            return true;
        }
        if (TemporaryUnavailable.Contains(number))
        {
            failure = new SqlFailure(SqlFailureCategory.TemporaryUnavailable, number);
            return true;
        }
        failure = default;
        return false;
    }

    /// <summary>
    /// Finds the first mapped SQL Server failure anywhere in the exception graph.
    /// Cancellation is handled by the caller (client aborts are not outages).
    /// </summary>
    public static bool TryDetect(Exception? exception, out SqlFailure failure)
    {
        foreach (var current in Flatten(exception))
        {
            if (current is not SqlException sql) continue;
            if (TryMap(sql.Number, out failure)) return true;
        }
        failure = default;
        return false;
    }

    private static IEnumerable<Exception> Flatten(Exception? exception)
    {
        if (exception is null) yield break;
        var seen = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<Exception>();
        pending.Push(exception);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (!seen.Add(current)) continue;
            yield return current;
            if (current is AggregateException aggregate)
                foreach (var inner in aggregate.InnerExceptions) pending.Push(inner);
            if (current.InnerException is not null) pending.Push(current.InnerException);
        }
    }
}
