// Concurrency contract (single source of truth). EF maps every `RowVersion`
// property as a SQL Server `rowversion` (b.IsRowVersion() in
// Persistence/Configurations) — a store-generated 8-byte value, not a manually
// bumped column. Read models expose it as `rowVersion`; update requests accept it
// as `expectedRowVersion`. This class is the only place that defines the wire
// encoding:
//
//   token = standard base64 (RFC 4648, padded) of the raw 8 rowversion bytes,
//           identical to .NET Convert.ToBase64String(bytes) and to the token
//           DesignEndpoints has always emitted.
//
// Semantics every service must keep:
//   * absent/blank expectedRowVersion  => no advisory check (last write wins);
//   * malformed or stale token         => mismatch (409 conflict), never ignored;
//   * token present                    => bytes must equal the current rowversion.
// EF's own concurrency check (WHERE RowVersion = @original) still runs on save and
// is translated to ConcurrencyConflictException by EfUnitOfWork, so a racing write
// between the read and the save is still rejected even with `Matches`.

namespace DentalLab.Application.Common;

public static class RowVersionCodec
{
    /// <summary>Encodes raw rowversion bytes for the API. Null/empty (an entity that
    /// has never been persisted) yields null rather than an empty token.</summary>
    public static string? ToToken(byte[]? rowVersion) =>
        rowVersion is { Length: > 0 } ? Convert.ToBase64String(rowVersion) : null;

    /// <summary>Decodes a client-supplied token. Missing, blank, empty-payload and
    /// malformed tokens are all false; the caller decides whether that is a 409
    /// (stale) or a 400 (token required).</summary>
    public static bool TryDecode(string? token, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrWhiteSpace(token)) return false;
        try
        {
            var decoded = Convert.FromBase64String(token.Trim());
            if (decoded.Length == 0) return false;
            bytes = decoded;
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>True when the caller supplied no token (advisory check skipped) or the
    /// supplied token decodes to exactly the current rowversion bytes. A malformed
    /// token, or a token for a version the row no longer has, is false.</summary>
    public static bool Matches(string? expectedToken, byte[]? currentRowVersion)
    {
        if (string.IsNullOrWhiteSpace(expectedToken)) return true;
        if (!TryDecode(expectedToken, out var expected)) return false;
        return currentRowVersion is { Length: > 0 } current
               && expected.AsSpan().SequenceEqual(current);
    }
}
