// Batch87: product genealogy — read-only composition over persisted rows.
// Every node cites an existing record; missing relationships surface as
// explicit gaps (never guessed, never name-matched). No new truth is
// created here; writes stay in the owning services.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Integration.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Studio.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Studio;

namespace DentalLab.Application.Quality;

public sealed record GenealogyLine(Guid LineId, string Tooth, string Shade, string CatalogName, string? Material, string Status);
public sealed record GenealogyRevision(int Number, string Reason, DateTimeOffset At);
public sealed record GenealogyAsset(Guid AssetId, string FileName, int Version, string Sha256, long SizeBytes);
public sealed record GenealogyMeasurement(Guid Id, string Label, string? Tooth, double DistanceModelUnits, bool ScaleIsMillimetres, DateTimeOffset At);
public sealed record GenealogyHandoff(Guid HandoffId, int AssetVersion, Guid? TaskId, string Status, int? SourceRevision, DateTimeOffset At);
public sealed record GenealogyOperation(Guid OperationId, string Type, string Status, Guid? EquipmentId, string? EquipmentName, Guid? OperatorId, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, string? Outcome);
public sealed record GenealogyTask(Guid TaskId, string Title, string Kind, string Status, Guid? SourceInspectionId, IReadOnlyList<GenealogyOperation> Operations);
public sealed record GenealogyMovement(Guid MovementId, string ItemSku, string? Lot, decimal Quantity, string Unit, string Type, Guid? TaskId, DateTimeOffset At);
public sealed record GenealogyObservation(Guid ObservationId, string Item, string ObservedValue, string? Unit, string? Result);
public sealed record GenealogyNcr(Guid NcrId, string Title, string Status, string Category, Guid? ReworkTaskId, bool HasInvestigation);
public sealed record GenealogyInspection(Guid InspectionId, string Verdict, string? Reason, Guid? TemplateId, int? TemplateRevision, DateTimeOffset At, IReadOnlyList<GenealogyObservation> Observations, IReadOnlyList<GenealogyNcr> Nonconformances);
public sealed record GenealogyShipment(Guid ShipmentId, string ShipmentNumber, string Status, DateTimeOffset CreatedAt);
public sealed record GenealogyPackage(Guid PackageId, string Direction, int AssetVersion, string Sha256, DateTimeOffset At);
public sealed record GenealogyHold(Guid HoldId, string ScopeKind, string Reason, string Status, DateTimeOffset At);
public sealed record CaseGenealogy(
    Guid CaseId, string CaseNumber, string Status, string ClinicName, string? DentistName,
    string PatientRef, int RevisionCount,
    IReadOnlyList<GenealogyLine> Lines,
    IReadOnlyList<GenealogyRevision> Revisions,
    IReadOnlyList<GenealogyAsset> Assets,
    IReadOnlyList<GenealogyMeasurement> Measurements,
    IReadOnlyList<GenealogyHandoff> Handoffs,
    IReadOnlyList<GenealogyTask> Tasks,
    IReadOnlyList<GenealogyMovement> Movements,
    IReadOnlyList<GenealogyInspection> Inspections,
    IReadOnlyList<GenealogyShipment> Shipments,
    IReadOnlyList<GenealogyPackage> Packages,
    IReadOnlyList<GenealogyHold> Holds,
    IReadOnlyList<string> Gaps);

public sealed record LotImpactMovement(Guid MovementId, string Type, decimal Quantity, string Unit, Guid? CaseId, string? CaseNumber, Guid? TaskId, DateTimeOffset At);
public sealed record LotImpact(
    Guid ItemId, string ItemLabel, string Lot,
    IReadOnlyList<LotImpactMovement> Movements,
    IReadOnlyList<string> CaseNumbers,
    IReadOnlyList<Guid> InspectionIds,
    IReadOnlyList<Guid> NcrIds,
    IReadOnlyList<string> ShipmentNumbers,
    IReadOnlyList<string> Notes);

public sealed record EquipmentImpactOperation(Guid OperationId, string Type, string Status, Guid? TaskId, Guid? CaseId, string? CaseNumber, DateTimeOffset At);
public sealed record EquipmentImpact(
    Guid EquipmentId, string EquipmentLabel,
    IReadOnlyList<EquipmentImpactOperation> Operations,
    IReadOnlyList<string> Notes);

public sealed class ProductGenealogyService(
    ICaseStore cases,
    ICaseLineStore lines,
    ICaseHistoryStore history,
    ICatalogStore catalog,
    IClinicStore clinics,
    IDentistStore dentists,
    ICaseAssetLinkStore caseAssets,
    IAssetStore assets,
    IMeasurementStore measurements,
    IDesignHandoffStore handoffs,
    IProductionTaskStore tasks,
    IProductionOperationStore operations,
    IQualityInspectionStore inspections,
    IInspectionObservationStore observations,
    INonconformanceStore ncrs,
    IQualityInvestigationStore investigations,
    IShipmentStore shipments,
    IEquipmentStore equipment,
    IStockMovementStore movements,
    IInventoryItemStore items,
    IQualityHoldStore holds,
    IExchangePackageStore packages)
{
    public async Task<Result<CaseGenealogy>> GetCaseGenealogyAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<CaseGenealogy>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseGenealogy>.Fail(Errors.NotFound("case", caseId.ToString()));
        var gaps = new List<string>();

        var clinic = await clinics.GetAsync(kase.ClinicId, ct);
        string? dentistName = null;
        if (kase.DentistId.HasValue)
        {
            var dentist = await dentists.GetAsync(kase.DentistId.Value, ct);
            if (dentist is not null && dentist.OrgId == ctx.OrgId) dentistName = dentist.FullName;
        }

        var caseLines = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var lineOut = new List<GenealogyLine>();
        foreach (var l in caseLines)
        {
            var item = await catalog.GetAsync(l.CatalogItemId, ct);
            lineOut.Add(new GenealogyLine(l.CaseLineId, l.Tooth, l.Shade,
                item is not null && item.OrgId == ctx.OrgId ? item.Name : "?",
                l.Material, l.Status.ToString()));
        }
        if (lineOut.Count == 0) gaps.Add("No restoration units recorded for this case.");

        var revs = await history.ListRevisionsAsync(ctx.OrgId, caseId, ct);
        if (revs.Count == 0) gaps.Add("No prescription revisions recorded (intake history starts at the current revision).");

        var linkedAssets = await caseAssets.ListAssetsForCaseAsync(ctx.OrgId, caseId, ct);
        if (linkedAssets.Count == 0) gaps.Add("No source scans or design files linked to this case.");

        var measures = (await measurements.ListAsync(ctx.OrgId, caseId, null, ct))
            .Where(m => m.Type == MeasurementTypes.Distance && m.ArchivedAtUtc is null).ToList();
        var handoffRows = await handoffs.ListForCaseAsync(ctx.OrgId, caseId, ct);
        if (handoffRows.Count == 0) gaps.Add("No design handoff recorded; production has no pinned design version.");

        var taskPage = await tasks.SearchAsync(ctx.OrgId, caseId, null, false, null, null, false, default, null, null, 1, 200, ct);
        var taskOut = new List<GenealogyTask>();
        foreach (var t in taskPage.Items)
        {
            var ops = await operations.ListForTaskAsync(ctx.OrgId, t.TaskId, ct);
            var opOut = new List<GenealogyOperation>();
            foreach (var o in ops)
            {
                string? eqName = null;
                if (o.EquipmentId.HasValue)
                {
                    var eq = await equipment.GetAsync(o.EquipmentId.Value, ct);
                    if (eq is not null && eq.OrgId == ctx.OrgId) eqName = eq.Name;
                }
                opOut.Add(new GenealogyOperation(o.OperationId, o.Type, o.Status.ToString(),
                    o.EquipmentId, eqName, o.OperatorMembershipId, o.StartedAtUtc, o.CompletedAtUtc, o.Outcome));
            }
            taskOut.Add(new GenealogyTask(t.TaskId, t.Title, t.Kind.ToString(), t.Status.ToString(),
                t.SourceInspectionId, opOut));
        }
        if (taskOut.Count == 0) gaps.Add("No production jobs recorded for this case.");

        var moveRows = await movements.ListAsync(ctx.OrgId, null, null, caseId, null, null, 1, 200, ct);
        if (moveRows.Count == 0) gaps.Add("No material consumption recorded against this case.");

        var inspectionRows = await inspections.ListForCaseAsync(ctx.OrgId, caseId, ct);
        var inspectionOut = new List<GenealogyInspection>();
        foreach (var i in inspectionRows)
        {
            var obs = await observations.ListForInspectionAsync(ctx.OrgId, i.InspectionId, ct);
            var ncrRows = await ncrs.ListForInspectionAsync(ctx.OrgId, i.InspectionId, ct);
            var ncrOut = new List<GenealogyNcr>();
            foreach (var n in ncrRows)
            {
                var inv = await investigations.GetByNcrAsync(ctx.OrgId, n.NcrId, ct);
                ncrOut.Add(new GenealogyNcr(n.NcrId, n.Title, n.Status.ToString(), n.Category, n.ReworkTaskId, inv is not null));
            }
            inspectionOut.Add(new GenealogyInspection(i.InspectionId, i.Verdict.ToString(), i.Reason,
                i.TemplateId, i.TemplateRevisionNumber, i.CreatedAtUtc,
                obs.Select(o => new GenealogyObservation(o.ObservationId, o.Item, o.ObservedValue, o.Unit, o.Result)).ToList(),
                ncrOut));
        }
        if (inspectionOut.Count == 0) gaps.Add("No inspections recorded for this case.");

        var shipRows = await shipments.ListByCaseAsync(ctx.OrgId, caseId, ct);
        if (shipRows.Count == 0) gaps.Add("No shipment recorded (product not shipped or shipment elsewhere).");

        var packageRows = await packages.ListForCaseAsync(ctx.OrgId, caseId, 50, ct);
        var holdRows = (await holds.ListRecentAsync(ctx.OrgId, 50, ct))
            .Where(h => h.ScopeKind == Domain.Quality.HoldScopeKind.Case && h.ScopeId == caseId).ToList();

        return Result<CaseGenealogy>.Ok(new CaseGenealogy(
            kase.CaseId, kase.CaseNumber, kase.Status.ToString(),
            clinic?.Name ?? "?", dentistName, kase.PatientRef, revs.Count,
            lineOut,
            revs.Select(r => new GenealogyRevision(r.RevisionNumber, r.Reason, r.CreatedAtUtc)).ToList(),
            linkedAssets.Select(a => new GenealogyAsset(a.AssetId, a.FileName, a.Version, a.Sha256, a.SizeBytes)).ToList(),
            measures.Select(m => new GenealogyMeasurement(m.CaseMeasurementId, m.Label, m.Tooth, m.DistanceModelUnits, m.ScaleIsMillimetres, m.CreatedAtUtc)).ToList(),
            handoffRows.Select(h => new GenealogyHandoff(h.HandoffId, h.AssetVersion, h.TaskId, h.Status.ToString(), h.SourceRevisionNumber, h.CreatedAtUtc)).ToList(),
            taskOut,
            (await ToMovementDetailsAsync(ctx, moveRows, ct)),
            inspectionOut,
            shipRows.Select(s => new GenealogyShipment(s.ShipmentId, s.ShipmentNumber, s.Status.ToString(), s.CreatedAtUtc)).ToList(),
            packageRows.Select(p => new GenealogyPackage(p.PackageId, p.Direction.ToString(), p.AssetVersion, p.Sha256, p.CreatedAtUtc)).ToList(),
            holdRows.Select(h => new GenealogyHold(h.HoldId, h.ScopeKind.ToString(), h.Reason, h.Status.ToString(), h.CreatedAtUtc)).ToList(),
            gaps));
    }

    public async Task<Result<LotImpact>> LotImpactAsync(
        MembershipContext ctx, Guid itemId, string lot, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<LotImpact>.Fail(Errors.Forbidden());
        var item = await items.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<LotImpact>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        lot = (lot ?? string.Empty).Trim();
        if (lot.Length is < 1 or > 50)
            return Result<LotImpact>.Fail(Errors.Validation("Lot is required (1-50 characters)."));
        var rows = (await movements.ListAsync(ctx.OrgId, itemId, null, null, null, null, 1, 200, ct))
            .Where(m => string.Equals(m.Lot, lot, StringComparison.Ordinal)).ToList();
        var notes = new List<string>
        {
            "Proven links only: movements that recorded this lot. Absence of a link is not proof of absence of use.",
            "A batch link is not proof of a defect; consequential actions require the authorized human workflow."
        };
        if (rows.Count == 0)
        {
            notes.Insert(0, "No recorded consumption or receipt carries this lot for this item.");
            return Result<LotImpact>.Ok(new LotImpact(itemId, $"{item.Sku} · {item.Name}", lot, [], [], [], [], [], notes));
        }
        var moveOut = new List<LotImpactMovement>();
        var caseIds = new HashSet<Guid>();
        foreach (var m in rows)
        {
            string? caseNumber = null;
            if (m.CaseId.HasValue)
            {
                var kase = await cases.GetAsync(m.CaseId.Value, ct);
                if (kase is not null && kase.OrgId == ctx.OrgId)
                {
                    caseNumber = kase.CaseNumber;
                    caseIds.Add(kase.CaseId);
                }
            }
            moveOut.Add(new LotImpactMovement(m.MovementId, m.Type.ToString(), m.Quantity, m.Unit,
                m.CaseId, caseNumber, m.TaskId, m.CreatedAtUtc));
        }
        var inspectionIds = new List<Guid>();
        var ncrIds = new List<Guid>();
        var shipmentNumbers = new List<string>();
        foreach (var caseId in caseIds)
        {
            foreach (var i in await inspections.ListForCaseAsync(ctx.OrgId, caseId, ct))
            {
                inspectionIds.Add(i.InspectionId);
                foreach (var n in await ncrs.ListForInspectionAsync(ctx.OrgId, i.InspectionId, ct))
                    ncrIds.Add(n.NcrId);
            }
            foreach (var s in await shipments.ListByCaseAsync(ctx.OrgId, caseId, ct))
                shipmentNumbers.Add(s.ShipmentNumber);
        }
        return Result<LotImpact>.Ok(new LotImpact(itemId, $"{item.Sku} · {item.Name}", lot, moveOut,
            (await CaseNumbersAsync(ctx, caseIds, ct)), inspectionIds, ncrIds, shipmentNumbers, notes));
    }

    public async Task<Result<EquipmentImpact>> EquipmentImpactAsync(
        MembershipContext ctx, Guid equipmentId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<EquipmentImpact>.Fail(Errors.Forbidden());
        var eq = await equipment.GetAsync(equipmentId, ct);
        if (eq is null || eq.OrgId != ctx.OrgId)
            return Result<EquipmentImpact>.Fail(Errors.NotFound("equipment", equipmentId.ToString()));
        var ops = (await operations.ListForEquipmentAsync(ctx.OrgId, equipmentId, from, 100, ct))
            .Where(o => !to.HasValue || o.CreatedAtUtc <= to.Value).ToList();
        var notes = new List<string>
        {
            "Only operations with an explicit equipment reference are shown; jobs without one are unknown, not unaffected.",
            "A shared time window alone never attributes an issue — the operation link is the evidence."
        };
        if (ops.Count == 0)
        {
            notes.Insert(0, "No recorded operations reference this equipment in the selected window.");
            return Result<EquipmentImpact>.Ok(new EquipmentImpact(equipmentId, $"{eq.Name} · {eq.Serial}", [], notes));
        }
        var out_ = new List<EquipmentImpactOperation>();
        foreach (var o in ops)
        {
            Guid? caseId = null;
            string? caseNumber = null;
            var task = await tasks.GetAsync(o.TaskId, ct);
            if (task is not null && task.OrgId == ctx.OrgId)
            {
                var kase = await cases.GetAsync(task.CaseId, ct);
                if (kase is not null && kase.OrgId == ctx.OrgId)
                {
                    caseId = kase.CaseId;
                    caseNumber = kase.CaseNumber;
                }
            }
            out_.Add(new EquipmentImpactOperation(o.OperationId, o.Type, o.Status.ToString(),
                o.TaskId == Guid.Empty ? null : o.TaskId, caseId, caseNumber, o.CreatedAtUtc));
        }
        return Result<EquipmentImpact>.Ok(new EquipmentImpact(equipmentId, $"{eq.Name} · {eq.Serial}", out_, notes));
    }

    private async Task<List<string>> CaseNumbersAsync(MembershipContext ctx, IEnumerable<Guid> caseIds, CancellationToken ct)
    {
        var numbers = new List<string>();
        foreach (var id in caseIds)
        {
            var kase = await cases.GetAsync(id, ct);
            if (kase is not null && kase.OrgId == ctx.OrgId) numbers.Add(kase.CaseNumber);
        }
        numbers.Sort(StringComparer.Ordinal);
        return numbers;
    }

    private async Task<List<GenealogyMovement>> ToMovementDetailsAsync(
        MembershipContext ctx, IReadOnlyList<StockMovement> rows, CancellationToken ct)
    {
        var out_ = new List<GenealogyMovement>();
        foreach (var m in rows)
        {
            var item = await items.GetAsync(m.ItemId, ct);
            out_.Add(new GenealogyMovement(m.MovementId,
                item is not null && item.OrgId == ctx.OrgId ? item.Sku : "?",
                m.Lot, m.Quantity, m.Unit, m.Type.ToString(), m.TaskId, m.CreatedAtUtc));
        }
        return out_;
    }
}
