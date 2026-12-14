// Batch85: deterministic knowledge guidance. No model calls, no invented
// facts: every statement cites persisted rows (doc id/title/revision).
// Unknown stays unknown — the advisor reports gaps instead of filling them.

using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Knowledge.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Knowledge;

namespace DentalLab.Application.Knowledge;

public sealed record KnowledgeSourceRef(string Kind, string Id, string Label);

public sealed record LinkedDocSummary(
    Guid DocId, string Title, string Type, string Status,
    int? CurrentRevisionNumber, string? CurrentVerification,
    IReadOnlyList<KnowledgeSourceRef> Sources);

public sealed record KnowledgeContext(
    string TargetKind, Guid TargetId, string TargetLabel,
    IReadOnlyList<LinkedDocSummary> LinkedDocs,
    IReadOnlyList<string> Notes,
    IReadOnlyList<KnowledgeSourceRef> Sources);

public sealed record KnowledgeSearchResults(
    IReadOnlyList<ManufacturerDetails> Manufacturers,
    IReadOnlyList<KnowledgeProductDetails> Products,
    IReadOnlyList<TechDocDetails> Documents);

public sealed class KnowledgeAdvisor(
    ITechDocStore docs,
    ITechDocRevisionStore revisions,
    ITechDocLinkStore links,
    IManufacturerStore manufacturers,
    IKnowledgeProductStore productStore,
    IInventoryItemStore items,
    IEquipmentStore equipment,
    ICatalogStore catalog)
{
    public async Task<Result<KnowledgeSearchResults>> SearchAsync(
        MembershipContext ctx, string query, string kind, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<KnowledgeSearchResults>.Fail(Errors.Forbidden());
        query = (query ?? string.Empty).Trim();
        if (query.Length is < 1 or > 100)
            return Result<KnowledgeSearchResults>.Fail(Errors.Validation("Search is required (1-100 characters)."));
        var wantM = kind is "all" or "manufacturer";
        var wantP = kind is "all" or "product";
        var wantD = kind is "all" or "document";
        if (!wantM && !wantP && !wantD)
            return Result<KnowledgeSearchResults>.Fail(Errors.Validation("Kind must be all, manufacturer, product, or document."));
        var ms = wantM
            ? (await manufacturers.SearchAsync(ctx.OrgId, query, true, 25, ct)).Select(m => new ManufacturerDetails(
                m.ManufacturerId, m.Name, m.TradingName, m.Country, m.Website, m.SupportChannel,
                m.ExternalId, m.IsActive, m.CreatedByMembershipId, m.CreatedAtUtc)).ToList()
            : [];
        var ps = new List<KnowledgeProductDetails>();
        if (wantP)
        {
            var rows = await productStore.SearchAsync(ctx.OrgId, query, null, 25, ct);
            foreach (var r in rows)
            {
                var m = await manufacturers.GetAsync(r.ManufacturerId, ct);
                ps.Add(new KnowledgeProductDetails(
                    r.ProductId, r.ManufacturerId, m is not null && m.OrgId == ctx.OrgId ? m.Name : "?",
                    r.Name, r.Family, r.ProductCode, r.CatalogNumber, r.Category, r.Description,
                    r.DeclaredForm, r.DeclaredDimensions, r.InternalItemId, r.IsActive,
                    r.CreatedByMembershipId, r.CreatedAtUtc));
            }
        }
        var ds = new List<TechDocDetails>();
        if (wantD)
        {
            var rows = await docs.SearchAsync(ctx.OrgId, query, null, null, null, 50, ct);
            var visible = rows.Where(d => (d.Access != TechDocAccess.Restricted || CanSeeRestricted(ctx)) && (CanSeeRestricted(ctx) || d.Status == TechDocStatus.Released)).ToList();
            var byId = visible.ToDictionary(d => d.DocId);
            foreach (var d in visible.OrderBy(d => d.Title).ThenBy(d => d.CreatedAtUtc))
            {
                var revs = await revisions.ListForDocAsync(ctx.OrgId, d.DocId, ct);
                var cur = revs.FirstOrDefault(r => r.RevisionId == d.CurrentRevisionId);
                ds.Add(new TechDocDetails(
                    d.DocId, d.Title, d.Type.ToString(), d.Access.ToString(), d.Status.ToString(),
                    d.CurrentRevisionId, cur?.RevisionNumber, cur?.Verification.ToString(),
                    d.SupersedesDocId, d.ReviewerMembershipId,
                    d.CreatedByMembershipId, d.CreatedAtUtc));
                _ = byId;
            }
        }
        return Result<KnowledgeSearchResults>.Ok(new KnowledgeSearchResults(ms, ps, ds));
    }

    public async Task<Result<KnowledgeContext>> GetContextAsync(
        MembershipContext ctx, string targetKind, Guid targetId, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<KnowledgeContext>.Fail(Errors.Forbidden());
        if (!Enum.TryParse<DocTargetKind>(targetKind, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
            return Result<KnowledgeContext>.Fail(Errors.Validation("Unknown link target kind."));
        var label = await TargetLabelAsync(ctx, kind, targetId, ct);
        if (label is null)
            return Result<KnowledgeContext>.Fail(Errors.NotFound("link-target", targetId.ToString()));
        var lrows = await links.ListForTargetAsync(ctx.OrgId, kind, targetId, ct);
        var summaries = new List<LinkedDocSummary>();
        var sources = new List<KnowledgeSourceRef>
        {
            new("link-target", targetId.ToString(), $"{kind}: {label}")
        };
        foreach (var l in lrows)
        {
            var d = await docs.GetAsync(l.DocId, ct);
            if (d is null || d.OrgId != ctx.OrgId) continue;
            if (d.Access == TechDocAccess.Restricted && !CanSeeRestricted(ctx)) continue;
            if (!CanSeeRestricted(ctx) && d.Status != TechDocStatus.Released) continue;
            var revs = await revisions.ListForDocAsync(ctx.OrgId, d.DocId, ct);
            var cur = revs.FirstOrDefault(r => r.RevisionId == d.CurrentRevisionId);
            var docSources = new List<KnowledgeSourceRef>
            {
                new("knowledge-doc", d.DocId.ToString(), $"{d.Title} ({d.Status})")
            };
            if (cur is not null)
                docSources.Add(new("knowledge-revision", cur.RevisionId.ToString(),
                    $"r{cur.RevisionNumber} ({cur.Verification})"));
            summaries.Add(new LinkedDocSummary(
                d.DocId, d.Title, d.Type.ToString(), d.Status.ToString(),
                cur?.RevisionNumber, cur?.Verification.ToString(), docSources));
            sources.Add(new("knowledge-doc", d.DocId.ToString(), d.Title));
        }
        summaries = summaries
            .OrderBy(s => s.Status == "Released" ? 0 : 1)
            .ThenBy(s => s.CurrentVerification == "Verified" ? 0 : 1)
            .ThenBy(s => s.Title, StringComparer.Ordinal)
            .ToList();
        var notes = new List<string>();
        if (summaries.Count == 0)
            notes.Add("No knowledge documents are linked to this record.");
        else
        {
            var verified = summaries.Count(s => s.CurrentVerification == "Verified");
            notes.Add($"{summaries.Count} linked document(s); {verified} with a verified current revision.");
            if (verified == 0)
                notes.Add("No linked document has a verified current revision — treat all guidance as unverified.");
            var released = summaries.Count(s => s.Status == "Released");
            if (released == 0)
                notes.Add("No linked document is released — released revisions are the only stable reference.");
        }
        return Result<KnowledgeContext>.Ok(new KnowledgeContext(
            kind.ToString(), targetId, label, summaries, notes, sources));
    }

    private static bool CanSeeRestricted(MembershipContext ctx) =>
        ctx.Has("knowledge.manage") || ctx.Has("knowledge.verify") || ctx.Has("knowledge.approve");

    private async Task<string?> TargetLabelAsync(
        MembershipContext ctx, DocTargetKind kind, Guid targetId, CancellationToken ct) => kind switch
    {
        DocTargetKind.InventoryItem => await items.GetAsync(targetId, ct) is { } i && i.OrgId == ctx.OrgId
            ? $"{i.Sku} · {i.Name}" : null,
        DocTargetKind.Equipment => await equipment.GetAsync(targetId, ct) is { } e && e.OrgId == ctx.OrgId
            ? $"{e.Name} · {e.Serial}" : null,
        DocTargetKind.CatalogItem => await catalog.GetAsync(targetId, ct) is { } c && c.OrgId == ctx.OrgId
            ? $"{c.Code} · {c.Name}" : null,
        DocTargetKind.ProcedureDoc => await docs.GetAsync(targetId, ct) is { } d && d.OrgId == ctx.OrgId
            ? d.Title : null,
        _ => null
    };
}
