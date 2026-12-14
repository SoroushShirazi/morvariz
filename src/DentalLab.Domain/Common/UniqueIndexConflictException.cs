// M04: unique-index conflict carries the violated index name + SQL number so
// Application can distinguish a number race (retry with a fresh candidate)
// from a live-per-case race (immediate conflict) without referencing EF or
// SqlClient. Derives from ConcurrencyConflictException so existing catch sites
// keep working.

namespace DentalLab.Domain.Common;

public sealed class UniqueIndexConflictException : ConcurrencyConflictException
{
    public string? IndexName { get; }
    public int SqlNumber { get; }

    public UniqueIndexConflictException(string? indexName, int sqlNumber, string message)
        : base(message)
    {
        IndexName = indexName;
        SqlNumber = sqlNumber;
    }
}
