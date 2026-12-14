// MP21: digital asset, inventory and equipment tools. Metadata only; file
// bytes are never opened and stock/equipment conclusions are never invented.

using System.Globalization;
using DentalLab.Application.Cases;
using DentalLab.Application.Equipment;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;

namespace DentalLab.Application.AI;

public sealed class CopilotAssetsTool(
    DigitalAssetService files,
    CaseService cases) : ICopilotTool
{
    public string Intent => CopilotIntent.Assets;
    public string Permission => "assets.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.assets").Forbidden(Permission);

        var draft = new CopilotDraft(Intent, request.Lang, "title.assets").Base();
        var term = request.CaseId is null
            ? CopilotIntent.ExtractSearchTerm(request.Question)
            : null;

        if (request.CaseId is not null)
        {
            var check = await cases.GetAsync(ctx, request.CaseId.Value, ct);
            if (check.IsFailure)
            {
                if (check.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                if (check.Error.Code == "not-found")
                    return draft.Build(CopilotText.P(request.Lang, "answer.caseNotFound"), notFound: true);
            }
        }

        var search = await files.SearchAsync(
            ctx, request.CaseId, term, null, null, null, "createdAtUtc", true, 1, 8, ct);
        if (search.IsFailure)
        {
            if (search.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
        }
        if (search.Value.Items.Count == 0)
            return draft.Build(request.CaseId is null
                ? CopilotText.P(request.Lang, "answer.noData")
                : CopilotText.P(request.Lang, "answer.assetsNone"));

        foreach (var item in search.Value.Items)
        {
            var a = item.Asset;
            draft.Facts.Add(new CopilotFact(a.AssetId.ToString(),
                AiRedaction.Truncate(a.FileName, 80),
                $"v{a.Version} · {a.ContentType} · {a.SizeBytes.ToString(CultureInfo.InvariantCulture)} B",
                "verified"));
            var linkedCase = item.CaseIds.FirstOrDefault();
            var route = linkedCase == Guid.Empty
                ? CopilotRoutes.Assets(ctx.OrgId)
                : CopilotRoutes.Studio(ctx.OrgId, linkedCase, a.AssetId);
            draft.Sources.Add(new CopilotSource("asset", a.AssetId.ToString(),
                $"{AiRedaction.Truncate(a.FileName, 80)} v{a.Version}",
                route, a.CreatedAtUtc));
        }

        if (request.CaseId is not null)
        {
            draft.Context = new CopilotContext("case", request.CaseId.Value.ToString(),
                $"Case {request.CaseId.Value.ToString()[..8]}",
                CopilotRoutes.Case(ctx.OrgId, request.CaseId.Value));
            draft.Sources.Add(new CopilotSource("case", request.CaseId.Value.ToString(),
                $"Case {request.CaseId.Value.ToString()[..8]}",
                CopilotRoutes.PresentationSection(ctx.OrgId, request.CaseId.Value, "models")));
        }
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.materials"),
            CopilotText.P(request.Lang, "sug.materials")));
        return draft.Build(CopilotText.F(request.Lang, "answer.assetsCase", search.Value.Total));
    }
}

public sealed class CopilotMaterialsTool(
    InventoryService inventory,
    IInventoryItemStore items,
    CaseService cases) : ICopilotTool
{
    public string Intent => CopilotIntent.Materials;
    public string Permission => "inventory.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.materials").Forbidden(Permission);

        var draft = new CopilotDraft(Intent, request.Lang, "title.materials").Base();
        if (request.CaseId is not null)
        {
            var check = await cases.GetAsync(ctx, request.CaseId.Value, ct);
            if (check.IsFailure)
            {
                if (check.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                if (check.Error.Code == "not-found")
                    return draft.Build(CopilotText.P(request.Lang, "answer.caseNotFound"), notFound: true);
            }
        }

        var outcome = await inventory.ListMovementsAsync(
            ctx, null, null, request.CaseId, null, null, 1, 10, ct);
        if (outcome.IsFailure)
        {
            if (outcome.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
        }

        var rows = outcome.Value.Items;
        if (rows.Count == 0)
            return draft.Build(request.CaseId is null
                ? CopilotText.P(request.Lang, "answer.noData")
                : CopilotText.P(request.Lang, "answer.materialsNone"));

        var names = new Dictionary<Guid, string>();
        foreach (var itemId in rows.Select(r => r.ItemId).Distinct())
        {
            var item = await items.GetAsync(itemId, ct);
            if (item is not null && item.OrgId == ctx.OrgId) names[itemId] = item.Name;
        }

        foreach (var m in rows.Take(10))
        {
            var name = names.GetValueOrDefault(m.ItemId, m.ItemSku);
            var value = $"{m.Quantity.ToString("0.###", CultureInfo.InvariantCulture)} {m.Unit} · {m.Type}"
                + (string.IsNullOrWhiteSpace(m.Lot) ? "" : $" · {m.Lot}")
                + (m.ExpiryDate is null ? "" : $" · {m.ExpiryDate:yyyy-MM-dd}");
            draft.Facts.Add(new CopilotFact(m.MovementId.ToString(),
                AiRedaction.Truncate(name, 80), value, "verified"));
            draft.Sources.Add(new CopilotSource("stock-movement", m.MovementId.ToString(),
                $"{AiRedaction.Truncate(name, 60)} · {m.Type}",
                CopilotRoutes.Inventory(ctx.OrgId), m.CreatedAtUtc));
        }
        if (request.CaseId is not null)
            draft.Context = new CopilotContext("case", request.CaseId.Value.ToString(),
                $"Case {request.CaseId.Value.ToString()[..8]}",
                CopilotRoutes.Case(ctx.OrgId, request.CaseId.Value));
        draft.Sources.Add(new CopilotSource("inventory", ctx.OrgId.ToString(),
            CopilotText.P(request.Lang, "title.materials"), CopilotRoutes.Inventory(ctx.OrgId)));
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.navigation"),
            CopilotText.P(request.Lang, "sug.navigation")));
        return draft.Build(CopilotText.F(request.Lang, "answer.materials", rows.Count));
    }
}

public sealed class CopilotEquipmentTool(EquipmentService equipment) : ICopilotTool
{
    public string Intent => CopilotIntent.Equipment;
    public string Permission => "equipment.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.equipment").Forbidden(Permission);

        var q = request.Question.ToLowerInvariant();
        var status = q.Contains("out of service", StringComparison.Ordinal)
            || q.Contains("خارج از سرویس", StringComparison.Ordinal)
            || q.Contains("außer betrieb", StringComparison.Ordinal)
            ? "OutOfService"
            : q.Contains("retired", StringComparison.Ordinal)
                || q.Contains("بازنشسته", StringComparison.Ordinal)
                ? "Retired" : null;

        var outcome = await equipment.SearchAsync(ctx, null, status, null, ct);
        var draft = new CopilotDraft(Intent, request.Lang, "title.equipment")
            .Base(registry: true);
        if (outcome.IsFailure)
        {
            if (outcome.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.P(request.Lang, "answer.retrievalFailed"));
        }
        if (outcome.Value.Count == 0)
            return draft.Build(CopilotText.P(request.Lang, "answer.equipmentNone"));

        foreach (var e in outcome.Value.Take(8))
        {
            var value = CopilotText.StatusValue(request.Lang, e.Status)
                + (string.IsNullOrWhiteSpace(e.Location) ? "" : $" · {e.Location}")
                + (e.CalibrationDueAt is null ? "" : $" · {e.CalibrationDueAt:yyyy-MM-dd}");
            draft.Facts.Add(new CopilotFact(e.EquipmentId.ToString(),
                AiRedaction.Truncate(e.Name, 80), value,
                e.Status == "Active" ? "verified" : "blocked"));
            draft.Sources.Add(new CopilotSource("equipment", e.EquipmentId.ToString(),
                AiRedaction.Truncate(e.Name, 80), CopilotRoutes.Equipment(ctx.OrgId), e.CreatedAtUtc));
        }
        draft.Sources.Add(new CopilotSource("equipment-list", ctx.OrgId.ToString(),
            CopilotText.P(request.Lang, "title.equipment"), CopilotRoutes.Equipment(ctx.OrgId)));
        return draft.Build(CopilotText.F(request.Lang, "answer.equipment", outcome.Value.Count));
    }
}
