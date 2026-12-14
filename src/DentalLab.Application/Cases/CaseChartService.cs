// Dental chart projection over persisted case lines.
// Source of truth stays CaseLine (tooth, catalog item, shade, material, quantity, status) plus
// case-level assets. This service DERIVES a 52-tooth chart (32 permanent + 20 deciduous) from
// the canonical FDI catalog. It stores nothing and invents no clinical finding: a tooth with
// no line is "no recorded item", deliberately different from "healthy" or "no finding".
//
// Numbering: FDI is the stored identity. Universal and Palmer are computed display notations
// from ToothNumbering; the service never rewrites CaseLine.Tooth or Case.NumberingSystem.
// Assets are case-level in the domain; they are reported once at case level, never attributed
// to a tooth because no tooth-to-asset link exists.
// Permissions: cases.read. Cross-org/unknown ids are blind 404s.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Cases;

public sealed record ChartLine(
    Guid LineId, string CatalogCode, string CatalogName, string Shade,
    string? Material, int Quantity, string Status, string? ShadeSystem = null,
    string? ImplantSystem = null, string? ImplantComponentRef = null,
    Guid? ProsthesisGroupId = null, string? UnitRole = null,
    string? Notes = null, string CatalogCategory = "", bool CatalogIsActive = true);

public sealed record ChartTooth(
    string Code,
    string Dentition,
    string Arch,
    int Quadrant,
    int Position,
    string Kind,
    string Universal,
    string Palmer,
    IReadOnlyList<ChartLine> Lines)
{
    public bool HasLines => Lines.Count > 0;
}

/// <summary>Case-level file reference. Kept flat because the chart shows the honest
/// case↔file link, not a fabricated tooth↔file relationship.</summary>
public sealed record ChartAsset(
    Guid AssetId, string FileName, string ContentType, long SizeBytes,
    int Version, string? Role, DateTimeOffset CreatedAtUtc);

public sealed record CaseChart(
    Guid CaseId,
    string CaseNumber,
    string NumberingSystem,
    int PermanentToothCount,
    int DeciduousToothCount,
    IReadOnlyList<ChartTooth> Teeth,
    IReadOnlyList<ChartLine> UnmappedLines,
    int LineCount,
    int TeethWithLines,
    string CaseStatus,
    int ActiveLines,
    int CancelledLines,
    bool CanAddItems,
    IReadOnlyList<ChartAsset> Assets);

public sealed class CaseChartService(
    ICaseStore cases,
    ICaseLineStore lines,
    ICatalogStore catalog,
    ICaseAssetLinkStore assets)
{
    public const string Fdi = "FDI";

    public async Task<Result<CaseChart>> GetAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CaseChart>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseChart>.Fail(Errors.NotFound("case", caseId.ToString()));
        return await BuildAsync(ctx, kase, kase.Status == CaseStatus.Draft && ctx.Has("cases.update"), ct);
    }

    /// <summary>Audience-scoped chart for the authenticated clinic portal. The
    /// server-forced PortalClinicId is the only clinic filter; the chart is
    /// read-only and carries the same persisted lines, never inferred findings.</summary>
    public async Task<Result<CaseChart>> GetPortalAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result<CaseChart>.Fail(Errors.Forbidden("Portal access requires a clinic-scoped membership."));
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != ctx.PortalClinicId.Value)
            return Result<CaseChart>.Fail(Errors.NotFound("case", caseId.ToString()));
        return await BuildAsync(ctx, kase, canAddItems: false, ct);
    }

    private async Task<Result<CaseChart>> BuildAsync(
        MembershipContext ctx, Case kase, bool canAddItems, CancellationToken ct)
    {
        var caseLines = await lines.ListByCaseAsync(ctx.OrgId, kase.CaseId, ct);
        var itemIds = caseLines.Select(l => l.CatalogItemId).ToHashSet();
        var items = (await catalog.GetManyAsync(ctx.OrgId, itemIds, ct))
            .ToDictionary(i => i.ItemId);

        var links = await assets.ListLinksAsync(ctx.OrgId, kase.CaseId, ct);
        var attached = await assets.ListAssetsForCaseAsync(ctx.OrgId, kase.CaseId, ct);
        var roleByAsset = links
            .GroupBy(l => l.AssetId)
            .ToDictionary(g => g.Key, g => g.First().Role);
        var chartAssets = attached
            .Select(a => new ChartAsset(
                a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.Version,
                roleByAsset.TryGetValue(a.AssetId, out var role) ? role : null,
                a.CreatedAtUtc))
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToList();

        var byCode = new Dictionary<string, List<ChartLine>>(StringComparer.Ordinal);
        var unmapped = new List<ChartLine>();

        foreach (var line in caseLines)
        {
            var item = items.GetValueOrDefault(line.CatalogItemId);
            var mapped = new ChartLine(
                line.CaseLineId,
                item?.Code ?? "—",
                item?.Name ?? "—",
                line.Shade,
                line.Material,
                line.Quantity,
                line.Status.ToString(),
                line.ShadeSystem, line.ImplantSystem, line.ImplantComponentRef,
                line.ProsthesisGroupId, line.UnitRole,
                line.Notes, item?.Category ?? string.Empty, item?.IsActive ?? false);

            if (!ToothNumbering.TryParseFdi(line.Tooth, out var position))
            {
                unmapped.Add(mapped);
                continue;
            }
            if (!byCode.TryGetValue(position.Code, out var list)) byCode[position.Code] = list = [];
            list.Add(mapped);
        }

        var teeth = ToothNumbering.All.Select(position => new ChartTooth(
            position.Code,
            position.DentitionKey,
            position.ArchKey,
            position.Quadrant,
            position.Position,
            position.KindKey,
            position.Universal,
            position.Palmer,
            byCode.TryGetValue(position.Code, out var mapped) ? mapped : [])).ToList();

        return Result<CaseChart>.Ok(new CaseChart(
            kase.CaseId,
            kase.CaseNumber,
            kase.NumberingSystem,
            ToothNumbering.All.Count(t => t.Dentition == ToothDentition.Permanent),
            ToothNumbering.All.Count(t => t.Dentition == ToothDentition.Deciduous),
            teeth,
            unmapped,
            caseLines.Count,
            teeth.Count(t => t.HasLines),
            kase.Status.ToString(),
            caseLines.Count(l => l.Status == CaseLineStatus.Active),
            caseLines.Count(l => l.Status == CaseLineStatus.Cancelled),
            canAddItems,
            chartAssets));
    }
}
