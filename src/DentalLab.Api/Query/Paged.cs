// Shared pagination clamp: every list endpoint fails closed on page/pageSize.
// page <= 0 → 1, pageSize outside 1..max → default. Call at the top of each
// list handler: var (page, pageSize) = Paged.Of(page, pageSize);
//
// The same normalisation must reach the client. A list response that returns
// only { items, total } cannot tell a caller that page=0 became 1 or that
// pageSize=5000 became 50 — the client then renders wrong page numbers and
// keeps asking for a size the server will never honour. `Paged.Of<T>` builds
// the uniform envelope { items, total, page, pageSize, max } from the values
// this handler actually applied, so metadata can never disagree with the rows.
//
// `max` is part of the contract on purpose: it is the ceiling the server
// enforces, so a client can stop guessing and disable "rows per page" options
// above it. Handlers with a custom profile must pass the same max they passed
// to `Paged.Of(int, int, ...)`.
namespace DentalLab.Api.Query;

public static class Paged
{
    public const int DefaultPage = 1;
    public const int DefaultSize = 50;
    public const int DefaultMax = 200;

    public static (int Page, int PageSize) Of(int page, int pageSize, int max = DefaultMax, int @default = DefaultSize)
        => (page <= 0 ? DefaultPage : page, pageSize is < 1 || pageSize > max ? @default : pageSize);

    public static int Cap(int? limit, int @default = DefaultSize, int max = 500)
        => limit is null or <= 0 ? @default : Math.Min(limit.Value, max);

    /// <summary>A paged list response carrying the paging this handler applied.
    /// Named Envelope rather than Page because a record member cannot repeat the
    /// enclosing type name, and the wire member must stay <c>page</c>.</summary>
    public sealed record Envelope<T>(
        IReadOnlyList<T> Items,
        int Total,
        int Page,
        int PageSize,
        int Max);

    /// <summary>Builds the wire envelope. <paramref name="page"/> and
    /// <paramref name="pageSize"/> must be the effective values, never the raw
    /// query parameters. The sequence is materialised once, so callers may pass
    /// a lazy projection without paying for a second enumeration.</summary>
    public static Envelope<T> Of<T>(IEnumerable<T> items, int total, int page, int pageSize, int max = DefaultMax)
        => new(items as IReadOnlyList<T> ?? items.ToArray(), total, page, pageSize, max);
}
