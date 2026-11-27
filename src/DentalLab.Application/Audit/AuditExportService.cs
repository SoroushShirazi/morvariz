// G45 (fazes 441-450): server-side full-history audit export.
// The scoped audit list (QueryAsync) plus the client-side current-page CSV
// already exist; this closes the "server-side full-history export
// (audit.export unused)" gap. Reads the same IAuditReader port the list uses
// (no new tables, no new infra), pages through the full filtered history up
// to a hard cap, and renders CSV with the formula-injection guard shared by
// every other export (finance/import/audit-page): cells starting with
// = + - @ are single-quote prefixed, quotes doubled.
// Reads need audit.export (previously defined but unused); owners bypass via
// MembershipContext.Has. Cross-org/unknown callers never reach the service:
// the endpoint rejects path orgIds that disagree with the caller's org.

using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Audit;

public sealed record AuditExport(string Csv, int Total, int RowCount, bool Truncated);

public sealed class AuditExportService(IAuditReader reader)
{
    public const int PageSize = 200;
    public const int MaxPages = 10;
    public static int MaxRows => PageSize * MaxPages;

    public async Task<Result<AuditExport>> ExportAsync(
        MembershipContext ctx, string? action, DateTimeOffset? from, DateTimeOffset? to,
        CancellationToken ct = default, string? actor = null, string? resourceKind = null, string? resourceId = null)
    {
        if (!ctx.Has("audit.export")) return Result<AuditExport>.Fail(Errors.Forbidden());

        var rows = new List<AuditEntry>();
        var total = 0;
        for (var page = 1; page <= MaxPages; page++)
        {
            ct.ThrowIfCancellationRequested();
            var result = await reader.QueryAsync(ctx.OrgId, action, from, to, page, PageSize, ct,
                actor: actor, resourceKind: resourceKind, resourceId: resourceId);
            if (page == 1) total = result.Total;
            rows.AddRange(result.Items);
            if (result.Items.Count < PageSize) break;
        }
        var truncated = total > rows.Count;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("time,action,actorKind,actorId,resourceKind,resourceId,outcome,detail,reason,correlationId");
        foreach (var e in rows)
        {
            sb.AppendLine(string.Join(',', new[]
            {
                Cell(e.OccurredAtUtc.ToString("O")), Cell(e.Action),
                Cell(e.ActorKind), Cell(e.ActorId),
                Cell(e.ResourceKind), Cell(e.ResourceId),
                Cell(e.Outcome), Cell(e.Detail), Cell(e.Reason),
                Cell(e.CorrelationId.ToString()),
            }));
        }
        return Result<AuditExport>.Ok(new AuditExport(sb.ToString(), total, rows.Count, truncated));
    }

    internal static string Cell(string? value)
    {
        var s = value ?? string.Empty;
        var t = s.AsSpan().TrimStart();
        if (t.Length > 0 && t[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n') s = "'" + s;
        return s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r')
            ? '"' + s.Replace("\"", "\"\"") + '"'
            : s;
    }
}
