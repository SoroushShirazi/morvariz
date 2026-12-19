// Module 10: bidirectional traceability and controlled batch recall/withdrawal.
// Trace results are derived from the inventory ledger, material issues/dispositions,
// lot genealogy and existing dispatch references. Missing historical links are
// reported explicitly; no completeness is invented.

using System.Data;
using System.Text;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;
using static DentalLab.Application.Inventory.AdvancedInventorySupport;

namespace DentalLab.Application.Inventory;

public sealed class TraceabilityRecallService(
    IAdvancedInventoryStore store,
    BatchQuarantineService batches,
    IInventoryItemStore items,
    IStockLocationStore locations,
    IInventoryLotStore lots,
    IStockMovementStore movements,
    IReservationStore reservations,
    IInventoryDisposalStore disposals,
    IQualityHoldStore holds,
    ICaseStore cases,
    IOrganizationStore orgs,
    NotificationService notifications,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<BatchTraceView>> TraceBatchAsync(MembershipContext ctx, Guid lotId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.traceability.read")) return Result<BatchTraceView>.Fail(Errors.Forbidden());
        var lot = await lots.GetAsync(lotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId) return Result<BatchTraceView>.Fail(Errors.NotFound("lot", lotId.ToString()));
        return Result<BatchTraceView>.Ok(await BuildBatchTraceAsync(ctx, lot, ct));
    }

    private async Task<BatchTraceView> BuildBatchTraceAsync(MembershipContext ctx, InventoryLot lot, CancellationToken ct)
    {
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var lotView = await batches.BuildLotViewAsync(ctx, lot, settings, ct);
        var movementRows = await store.ListTraceMovementsAsync(ctx.OrgId, lot.LotId, null, null, null, 1000, ct);
        var issueRows = await store.ListTraceIssuesAsync(ctx.OrgId, lot.LotId, null, null, null, 500, ct);
        var issueIds = issueRows.Select(i => i.IssueId).ToList();
        var txRows = await store.ListIssueTransactionsAsync(ctx.OrgId, issueIds, ct);
        var item = await items.GetAsync(lot.ItemId, ct);
        var issueViews = new List<TraceIssueView>();
        foreach (var issue in issueRows) issueViews.Add(await ToIssueViewAsync(ctx, issue, item, ct));
        var txViews = new List<TraceConsumptionView>();
        foreach (var tx in txRows)
        {
            string? destName = null;
            if (tx.DestinationLocationId.HasValue)
            {
                var d = await locations.GetAsync(tx.DestinationLocationId.Value, ct);
                if (d is not null && d.OrgId == ctx.OrgId) destName = d.Name;
            }
            txViews.Add(new TraceConsumptionView(tx.TransactionId, tx.IssueId, tx.Kind.ToString(), tx.Quantity,
                tx.Unit, tx.Reason, tx.MovementId, tx.DestinationLocationId, destName, tx.CreatedAtUtc));
        }
        // Case confidence: confirmed only when consumption/waste disposition exists; otherwise potential.
        var confirmed = new HashSet<Guid>();
        var potential = new HashSet<Guid>();
        foreach (var issue in issueRows)
        {
            if (!issue.CaseId.HasValue) continue;
            var consumed = txRows.Where(t => t.IssueId == issue.IssueId
                && t.Kind is MaterialIssueTransactionKind.Consumption or MaterialIssueTransactionKind.Waste).Sum(t => t.Quantity);
            if (consumed > 0) confirmed.Add(issue.CaseId.Value); else potential.Add(issue.CaseId.Value);
        }
        foreach (var m in movementRows)
        {
            if (!m.CaseId.HasValue) continue;
            if (m.Type is StockMovementType.Consume or StockMovementType.Waste) confirmed.Add(m.CaseId.Value);
            else if (m.Type is StockMovementType.Issue or StockMovementType.Reserve) potential.Add(m.CaseId.Value);
        }
        foreach (var caseId in confirmed) potential.Remove(caseId);
        var allCaseIds = confirmed.Concat(potential).Distinct().ToList();
        var dispatchRows = await store.ListDispatchTraceAsync(ctx.OrgId, allCaseIds, ct);
        var caseViews = new List<RecallTraceCaseView>();
        foreach (var caseId in allCaseIds)
        {
            var kase = await cases.GetAsync(caseId, ct);
            if (kase is null || kase.OrgId != ctx.OrgId) continue;
            var isConfirmed = confirmed.Contains(caseId);
            var dispatches = dispatchRows.Where(d => d.CaseId == caseId).ToList();
            caseViews.Add(new RecallTraceCaseView(caseId, kase.CaseNumber, kase.Status.ToString(),
                isConfirmed ? "Confirmed" : "Potential",
                isConfirmed ? "Material consumed/wasted against this case" : "Material issued or reserved only; no consumption confirmed",
                dispatches));
        }
        var gaps = new List<string>();
        if (lot.ReceiptMovementId is null) gaps.Add("Lot has no linked receipt movement (legacy/missing source reference).");
        else
        {
            var receiptMovement = await movements.GetAsync(lot.ReceiptMovementId.Value, ct);
            if (receiptMovement is null) gaps.Add("Linked receipt movement could not be found in the ledger.");
        }
        if (string.IsNullOrWhiteSpace(lot.ManufacturerLot)) gaps.Add("Manufacturer lot number was not recorded.");
        if (string.IsNullOrWhiteSpace(lot.SupplierLot)) gaps.Add("Supplier lot reference was not recorded.");
        var missingCaseLinks = issueRows.Count(i => !i.CaseId.HasValue && i.Status == MaterialIssueStatus.Issued);
        if (missingCaseLinks > 0) gaps.Add($"{missingCaseLinks} issue record(s) have no case/task reference.");
        var traceStatus = gaps.Any(g => g.Contains("receipt", StringComparison.OrdinalIgnoreCase) && g.Contains("no linked", StringComparison.OrdinalIgnoreCase))
            ? "MissingSourceReference"
            : gaps.Count > 0 || lotView.TraceabilityStatus != "Complete" ? "PartiallyTraceable" : "Complete";
        var notes = new List<string>
        {
            "Confirmed = consumption/waste disposition or a consuming ledger movement links the batch to the case. Potential = issued or reserved only.",
            "Dispatch references come from existing Shipment records; no clinic/patient notification is sent by traceability or recall.",
            "Absence of a downstream link means unknown, never proof that material was unused."
        };
        var genealogy = await store.ListGenealogyAsync(ctx.OrgId, lot.LotId, null, ct);
        var childLinks = await store.ListGenealogyAsync(ctx.OrgId, null, lot.LotId, ct);
        var genealogyViews = genealogy.Concat(childLinks).GroupBy(g => g.GenealogyId).Select(g => g.First())
            .Select(g => new GenealogyLinkView(g.GenealogyId, g.RelationType, g.ParentLotId, g.ChildLotId,
                g.Quantity, g.Unit, g.Note, g.CreatedAtUtc)).ToList();
        return new BatchTraceView(lotView, traceStatus, movementRows.Select(m => MapMovement(m, null)).ToList(),
            issueViews, txViews, caseViews, movementRows.Where(m => m.TaskId.HasValue).Select(m => m.TaskId!.Value)
                .Concat(issueRows.Where(i => i.TaskId.HasValue).Select(i => i.TaskId!.Value)).Distinct().ToList(),
            genealogyViews, gaps, notes, clock.UtcNow);
    }

    public async Task<Result<CaseTraceView>> TraceCaseAsync(MembershipContext ctx, Guid caseId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.traceability.read")) return Result<CaseTraceView>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId) return Result<CaseTraceView>.Fail(Errors.NotFound("case", caseId.ToString()));
        var issueRows = await store.ListTraceIssuesAsync(ctx.OrgId, null, null, caseId, null, 500, ct);
        var issueIds = issueRows.Select(i => i.IssueId).ToList();
        var txRows = await store.ListIssueTransactionsAsync(ctx.OrgId, issueIds, ct);
        var movementRows = await store.ListTraceMovementsAsync(ctx.OrgId, null, null, caseId, null, 1000, ct);
        var issueViews = new List<TraceIssueView>();
        var materialViews = new List<CaseTraceMaterialView>();
        var gaps = new List<string>();
        var representedMovementIds = new HashSet<Guid>();
        foreach (var issue in issueRows)
        {
            var item = await items.GetAsync(issue.ItemId, ct);
            issueViews.Add(await ToIssueViewAsync(ctx, issue, item, ct));
            var lot = issue.LotId.HasValue ? await lots.GetAsync(issue.LotId.Value, ct) : null;
            GoodsReceiptLine? receiptLine = null; GoodsReceipt? receipt = null;
            if (lot?.SourceReceiptLineId is { } lineId)
            {
                receiptLine = await store.GetReceiptLineAsync(ctx.OrgId, lineId, ct);
                if (receiptLine is not null) receipt = await store.GetReceiptAsync(receiptLine.ReceiptId, ct);
            }
            var txForIssue = txRows.Where(t => t.IssueId == issue.IssueId).ToList();
            var consumed = txForIssue.Where(t => t.Kind == MaterialIssueTransactionKind.Consumption).Sum(t => t.Quantity);
            var returned = txForIssue.Where(t => t.Kind is MaterialIssueTransactionKind.ReturnToStock or MaterialIssueTransactionKind.ReturnToQuarantine).Sum(t => t.Quantity);
            var wasted = txForIssue.Where(t => t.Kind == MaterialIssueTransactionKind.Waste).Sum(t => t.Quantity);
            var materialGaps = new List<string>();
            string traceStatus;
            var legacy = issue.LotId is null && item?.TrackingMode == InventoryTrackingMode.Lot;
            if (issue.LotId is null) { materialGaps.Add("Issue has no lot/batch reference (legacy untracked consumption)."); traceStatus = "LegacyData"; }
            else if (lot is null) { materialGaps.Add("Linked lot record could not be found."); traceStatus = "MissingSourceReference"; }
            else
            {
                if (lot.ReceiptMovementId is null) materialGaps.Add("Lot has no receipt movement reference.");
                if (string.IsNullOrWhiteSpace(lot.ManufacturerLot)) materialGaps.Add("Manufacturer lot missing.");
                if (string.IsNullOrWhiteSpace(lot.SupplierLot)) materialGaps.Add("Supplier lot missing.");
                if (receiptLine is null && lot.SourceReceiptLineId is not null) materialGaps.Add("Receipt line referenced by lot was not found.");
                traceStatus = lot.ReceiptMovementId is null ? "MissingSourceReference"
                    : materialGaps.Count > 0 ? "PartiallyTraceable" : "Complete";
            }
            var activeHolds = lot is not null ? await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct) : [];
            if (lot is not null && activeHolds.Count > 0) materialGaps.Add("Lot has an active quality hold.");
            var qualityState = lot is null ? "Unknown" : activeHolds.Count > 0 ? "QualityHold" : lot.Status.ToString();
            materialViews.Add(new CaseTraceMaterialView(issue.ItemId, item?.Sku ?? "?", item?.Name ?? "?", issue.LotId,
                lot?.LotNumber, lot?.ManufacturerLot, lot?.SupplierLot, lot?.SourceReceiptLineId, receipt?.ReceiptId,
                receipt?.Reference, lot?.ExpiryDate, lot?.UsableUntilDate, lot?.Status.ToString(), issue.Quantity,
                consumed, returned, wasted, Math.Max(0m, issue.Quantity - consumed - returned - wasted), issue.Reference, qualityState, traceStatus,
                legacy, materialGaps));
            gaps.AddRange(materialGaps.Select(g => $"{item?.Sku ?? "?"}: {g}"));
            if (lot is not null)
                foreach (var m in await store.ListTraceMovementsAsync(ctx.OrgId, lot.LotId, null, caseId, null, 200, ct))
                    representedMovementIds.Add(m.MovementId);
        }
        // Legacy direct consumption/waste movements not represented by an issue record.
        foreach (var m in movementRows.Where(m => m.Type is StockMovementType.Consume or StockMovementType.Waste))
        {
            if (representedMovementIds.Contains(m.MovementId)) continue;
            var item = await items.GetAsync(m.ItemId, ct);
            var lot = m.LotId.HasValue ? await lots.GetAsync(m.LotId.Value, ct) : null;
            var legacy = m.LotId is null && item?.TrackingMode == InventoryTrackingMode.Lot;
            var g = m.LotId is null ? ["Legacy direct consumption has no lot reference."] : new List<string>();
            if (m.LotId is not null && lot is null) g.Add("Movement lot reference could not be found.");
            var status = legacy ? "LegacyData" : lot is null || m.LotId is null ? "MissingSourceReference" : g.Count > 0 ? "PartiallyTraceable" : "Complete";
            materialViews.Add(new CaseTraceMaterialView(m.ItemId, item?.Sku ?? "?", item?.Name ?? "?", m.LotId,
                lot?.LotNumber, lot?.ManufacturerLot, lot?.SupplierLot, lot?.SourceReceiptLineId, null, m.Reference,
                lot?.ExpiryDate, lot?.UsableUntilDate, lot?.Status.ToString(), 0m, Math.Abs(m.Quantity),
                0m, m.Type == StockMovementType.Waste ? Math.Abs(m.Quantity) : 0m, 0m, m.Reference,
                lot?.Status.ToString() ?? "Unknown", status, legacy, g));
            gaps.AddRange(g.Select(x => $"{item?.Sku ?? "?"}: {x}"));
        }
        if (materialViews.Count == 0)
            gaps.Add("No material issue or consumption records exist for this case; material traceability cannot be confirmed.");
        var movementViews = new List<TraceMovementView>();
        foreach (var m in movementRows) movementViews.Add(await ToTraceMovementAsync(ctx, m, ct));
        var dispatchRows = await store.ListDispatchTraceAsync(ctx.OrgId, [caseId], ct);
        var statusAll = materialViews.Count == 0 ? "PartiallyTraceable"
            : materialViews.Any(m => m.TraceabilityStatus == "LegacyData") ? "LegacyData"
            : materialViews.Any(m => m.TraceabilityStatus == "MissingSourceReference") ? "MissingSourceReference"
            : materialViews.Any(m => m.TraceabilityStatus == "PartiallyTraceable") || gaps.Count > 0 ? "PartiallyTraceable"
            : "Complete";
        var notes = new List<string>
        {
            "Backward trace lists material issues, consumption dispositions and legacy direct consumption movements recorded against this case.",
            "Receipt/supplier references come from lot provenance data recorded at receiving; missing references are disclosed as gaps.",
            "Quality state is a current snapshot from the lot record; historical disposition decisions remain in Quality records."
        };
        return Result<CaseTraceView>.Ok(new CaseTraceView(caseId, kase.CaseNumber, kase.Status.ToString(), kase.ClinicId,
            issueViews, materialViews, movementViews, dispatchRows.ToList(), statusAll, gaps.Distinct().ToList(), notes, clock.UtcNow));
    }

    public async Task<Result<ManufacturerLotTraceView>> TraceManufacturerLotAsync(MembershipContext ctx,
        string manufacturerLot, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.traceability.read")) return Result<ManufacturerLotTraceView>.Fail(Errors.Forbidden());
        var number = (manufacturerLot ?? string.Empty).Trim();
        if (number.Length is < 1 or > 50) return Result<ManufacturerLotTraceView>.Fail(Errors.Validation("Manufacturer lot number is required (1-50 characters)."));
        var lotRows = await store.ListLotsByManufacturerLotAsync(ctx.OrgId, number, ct);
        if (lotRows.Count == 0) return Result<ManufacturerLotTraceView>.Fail(Errors.NotFound("manufacturer-lot", number));
        var batchViews = new List<AdvancedLotView>();
        var allIssues = new List<TraceIssueView>();
        var caseMap = new Dictionary<Guid, RecallTraceCaseView>();
        var gaps = new List<string>();
        var anyLegacy = false;
        foreach (var lot in lotRows)
        {
            var trace = await BuildBatchTraceAsync(ctx, lot, ct);
            batchViews.Add(trace.Lot);
            allIssues.AddRange(trace.Issues);
            gaps.AddRange(trace.Gaps.Select(g => $"{lot.LotNumber}: {g}"));
            if (trace.TraceabilityStatus is "LegacyData" or "MissingSourceReference") anyLegacy = true;
            foreach (var c in trace.Cases)
            {
                if (!caseMap.TryGetValue(c.CaseId, out var existing) || (existing.Confidence != "Confirmed" && c.Confidence == "Confirmed"))
                    caseMap[c.CaseId] = c;
            }
        }
        var status = anyLegacy ? "MissingSourceReference" : gaps.Count > 0 ? "PartiallyTraceable" : "Complete";
        return Result<ManufacturerLotTraceView>.Ok(new ManufacturerLotTraceView(number, batchViews,
            caseMap.Values.OrderBy(c => c.CaseNumber).ToList(), allIssues, status, gaps.Distinct().ToList(),
            ["Manufacturer-lot trace includes all internal lots recorded with that exact manufacturer lot number; no fuzzy identity matching is inferred."],
            clock.UtcNow));
    }

    public async Task<Result<ReceiptTraceView>> TraceReceiptAsync(MembershipContext ctx, Guid receiptId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.traceability.read")) return Result<ReceiptTraceView>.Fail(Errors.Forbidden());
        var receipt = await store.GetReceiptAsync(receiptId, ct);
        if (receipt is null || receipt.OrgId != ctx.OrgId) return Result<ReceiptTraceView>.Fail(Errors.NotFound("goods-receipt", receiptId.ToString()));
        var lines = await store.ListReceiptLinesAsync(ctx.OrgId, receiptId, ct);
        var batchViews = new List<BatchTraceView>();
        var gaps = new List<string>();
        var anyLegacy = false;
        foreach (var line in lines.Where(l => l.LotId.HasValue))
        {
            var lot = await lots.GetAsync(line.LotId!.Value, ct);
            if (lot is null) { gaps.Add($"Line {line.LineNumber}: linked lot not found."); continue; }
            var trace = await BuildBatchTraceAsync(ctx, lot, ct);
            batchViews.Add(trace); gaps.AddRange(trace.Gaps.Select(g => $"{lot.LotNumber}: {g}"));
            if (trace.TraceabilityStatus is "LegacyData" or "MissingSourceReference") anyLegacy = true;
        }
        if (lines.Any(l => !l.LotId.HasValue)) gaps.Add("One or more receipt lines have no lot identity (non-lot tracked or legacy).");
        var status = anyLegacy ? "MissingSourceReference" : gaps.Count > 0 ? "PartiallyTraceable" : "Complete";
        return Result<ReceiptTraceView>.Ok(new ReceiptTraceView(receipt.ReceiptId, receipt.Reference, receipt.Status.ToString(),
            receipt.SourceType, receipt.SourceReference, receipt.SupplierReference, receipt.ReceivedAtUtc, batchViews,
            status, gaps.Distinct().ToList(), ["Receipt trace expands every lot introduced by the receipt and its downstream ledger links."],
            clock.UtcNow));
    }

    public async Task<Result<string>> ExportBatchTraceCsvAsync(MembershipContext ctx, Guid lotId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.traceability.read") || !ctx.Has("inventory.export"))
            return Result<string>.Fail(Errors.Forbidden());
        var trace = await BuildBatchTraceAsync(ctx, (await lots.GetAsync(lotId, ct)) ?? throw new InvalidOperationException(), ct);
        var sb = new StringBuilder();
        sb.AppendLine("RecordType,Reference,Type,CaseNumber,LotNumber,Quantity,Unit,Date,Detail");
        string Q(string? s) => $"\"{(s ?? string.Empty).Replace("\"", "\"\"")}\"";
        sb.AppendLine(string.Join(",", "LOT", Q(trace.Lot.LotNumber), Q(trace.Lot.Status), "", Q(trace.Lot.LotNumber),
            trace.Lot.OnHand.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture), Q(trace.Lot.ItemUnit),
            trace.Lot.ReceivedAtUtc.ToString("O"), Q($"{trace.TraceabilityStatus}; {string.Join("; ", trace.Gaps)}")));
        foreach (var m in trace.Movements)
            sb.AppendLine(string.Join(",", "MOVEMENT", Q(m.MovementId.ToString()), Q(m.Type), Q(m.CaseNumber), Q(m.LotNumber),
                m.Quantity.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture), Q(m.Unit),
                m.CreatedAtUtc.ToString("O"), Q(m.Reference ?? m.Reason)));
        foreach (var i in trace.Issues)
            sb.AppendLine(string.Join(",", "ISSUE", Q(i.IssueId.ToString()), Q(i.Status), Q(i.CaseNumber), Q(i.LotNumber),
                i.Quantity.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture), Q(i.Unit),
                i.IssuedAtUtc.ToString("O"), Q($"consumed={i.ConsumedQuantity};returned={i.ReturnedQuantity};wasted={i.WastedQuantity};remaining={i.RemainingQuantity}")));
        foreach (var c in trace.Cases)
            sb.AppendLine(string.Join(",", "CASE", Q(c.CaseId.ToString()), Q(c.Confidence), Q(c.CaseNumber), Q(trace.Lot.LotNumber),
                "", "", "", Q(string.Join("; ", c.Dispatches.Select(d => $"{d.ShipmentNumber}:{d.Status}")))));
        return Result<string>.Ok(sb.ToString());
    }

    private async Task<TraceIssueView> ToIssueViewAsync(MembershipContext ctx, MaterialIssue issue,
        InventoryItem? item, CancellationToken ct)
    {
        var lot = issue.LotId.HasValue ? await lots.GetAsync(issue.LotId.Value, ct) : null;
        var loc = await locations.GetAsync(issue.LocationId, ct);
        var kase = issue.CaseId.HasValue ? await cases.GetAsync(issue.CaseId.Value, ct) : null;
        var tx = await store.ListIssueTransactionsAsync(ctx.OrgId, [issue.IssueId], ct);
        var consumed = tx.Where(t => t.Kind == MaterialIssueTransactionKind.Consumption).Sum(t => t.Quantity);
        var returned = tx.Where(t => t.Kind is MaterialIssueTransactionKind.ReturnToStock or MaterialIssueTransactionKind.ReturnToQuarantine).Sum(t => t.Quantity);
        var wasted = tx.Where(t => t.Kind == MaterialIssueTransactionKind.Waste).Sum(t => t.Quantity);
        return new TraceIssueView(issue.IssueId, issue.ItemId, item?.Sku ?? "?", item?.Name ?? "?", issue.LotId,
            lot?.LotNumber, issue.LocationId, loc?.Name ?? "?", issue.CaseId, kase?.CaseNumber, issue.TaskId,
            issue.Quantity, issue.Unit, consumed, returned, wasted,
            Math.Max(0m, issue.Quantity - consumed - returned - wasted), issue.Status.ToString(),
            issue.IssuedAtUtc, issue.Reference, issue.Notes);
    }

    private static TraceMovementView MapMovement(StockMovement m, string? locationName) => new(
        m.MovementId, m.Type.ToString(), m.Quantity, m.Unit, m.LocationId, locationName, m.LotId, m.Lot,
        m.CaseId, null, m.TaskId, m.ReservationId, m.UnitCost, m.Currency, m.Reference, m.Reason, m.CreatedAtUtc);

    private async Task<TraceMovementView> ToTraceMovementAsync(MembershipContext ctx, StockMovement m, CancellationToken ct)
    {
        string? locName = null;
        if (m.LocationId.HasValue)
        {
            var l = await locations.GetAsync(m.LocationId.Value, ct);
            if (l is not null && l.OrgId == ctx.OrgId) locName = l.Name;
        }
        string? caseNo = null;
        if (m.CaseId.HasValue)
        {
            var c = await cases.GetAsync(m.CaseId.Value, ct);
            if (c is not null && c.OrgId == ctx.OrgId) caseNo = c.CaseNumber;
        }
        return new TraceMovementView(m.MovementId, m.Type.ToString(), m.Quantity, m.Unit, m.LocationId, locName,
            m.LotId, m.Lot, m.CaseId, caseNo, m.TaskId, m.ReservationId, m.UnitCost, m.Currency, m.Reference,
            m.Reason, m.CreatedAtUtc);
    }

    // ---- recalls ----
    public async Task<Result<(IReadOnlyList<BatchRecallView> Items, int Total)>> ListRecallsAsync(MembershipContext ctx,
        string? status, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<(IReadOnlyList<BatchRecallView>, int)>.Fail(Errors.Forbidden());
        if (!string.IsNullOrWhiteSpace(status) && !Enum.TryParse<RecallStatus>(status, true, out _))
            return Result<(IReadOnlyList<BatchRecallView>, int)>.Fail(Errors.Validation("Unknown recall status."));
        var p = page <= 0 ? 1 : page;
        var size = pageSize is < 1 or > 100 ? 25 : pageSize;
        var result = await store.ListRecallsAsync(ctx.OrgId, status, p, size, ct);
        var output = new List<BatchRecallView>();
        foreach (var r in result.Items) output.Add(await ToRecallViewAsync(ctx, r, ct));
        return Result<(IReadOnlyList<BatchRecallView>, int)>.Ok((output, result.Total));
    }

    public async Task<Result<BatchRecallView>> GetRecallAsync(MembershipContext ctx, Guid recallId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<BatchRecallView>.Fail(Errors.Forbidden());
        var row = await store.GetRecallAsync(recallId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<BatchRecallView>.Fail(Errors.NotFound("batch-recall", recallId.ToString()));
        return Result<BatchRecallView>.Ok(await ToRecallViewAsync(ctx, row, ct));
    }

    public async Task<Result<BatchRecallView>> CreateRecallAsync(MembershipContext ctx, CreateRecallInput input,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.recall.manage")) return Result<BatchRecallView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BatchRecallView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.RecallEnabled) return Result<BatchRecallView>.Fail(Errors.Conflict("Batch recall capability is disabled for this organization."));
        var lot = await lots.GetAsync(input.LotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId) return Result<BatchRecallView>.Fail(Errors.NotFound("lot", input.LotId.ToString()));
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000) return Result<BatchRecallView>.Fail(Errors.Validation("A recall reason of 3-1000 characters is required."));
        var sourceType = Blank(input.SourceType) ?? "Manual";
        if (sourceType.Length is < 2 or > 40) return Result<BatchRecallView>.Fail(Errors.Validation("Source type must be 2-40 characters."));
        var actionType = Blank(input.ActionType) ?? "Recall";
        if (actionType is not ("Recall" or "Withdrawal")) return Result<BatchRecallView>.Fail(Errors.Validation("Action type must be Recall or Withdrawal."));
        var severity = Blank(input.Severity) ?? "High";
        if (severity is not ("Low" or "Medium" or "High" or "Critical")) return Result<BatchRecallView>.Fail(Errors.Validation("Severity must be Low, Medium, High or Critical."));
        var sourceRef = Blank(input.SourceReference);
        if (sourceRef is { Length: > 120 }) return Result<BatchRecallView>.Fail(Errors.Validation("Source reference is limited to 120 characters."));
        var required = Blank(input.RequiredContainment);
        if (required is { Length: > 1000 }) return Result<BatchRecallView>.Fail(Errors.Validation("Required containment is limited to 1000 characters."));
        var reference = Blank(input.Reference);
        if (reference is { Length: > 60 }) return Result<BatchRecallView>.Fail(Errors.Validation("Recall reference is limited to 60 characters."));
        if (reference is not null && await store.RecallReferenceExistsAsync(ctx.OrgId, reference, ct))
            return Result<BatchRecallView>.Fail(Errors.Conflict($"Recall reference '{reference}' already exists."));
        reference ??= $"{(actionType == "Withdrawal" ? "WD" : "RCL")}-{clock.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var now = clock.UtcNow;
        var row = new BatchRecall
        {
            RecallId = Guid.NewGuid(), OrgId = ctx.OrgId, Reference = reference, ActionType = actionType,
            LotId = lot.LotId, ItemId = lot.ItemId, ManufacturerLotLabel = lot.ManufacturerLot, SourceType = sourceType,
            SourceReference = sourceRef, Reason = reason, Severity = severity, Status = RecallStatus.Open,
            RequiredContainment = required, LinkedCapaActionId = input.LinkedCapaActionId,
            LinkedNonconformanceId = input.LinkedNonconformanceId, InitiatedByMembershipId = ctx.MembershipId,
            InitiatedAtUtc = now
        };
        await store.AddRecallAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        var impact = await ComputeImpactAsync(ctx, row, lot, ct);
        row.ImpactJson = Serialize(impact);
        row.ImpactGeneratedAtUtc = clock.UtcNow;
        await store.UpdateRecallAsync(row, ct);
        if (input.ContainImmediately == true)
        {
            await ContainCoreAsync(ctx, row, lot, "Containment performed at recall initiation", ct);
            await uow.SaveChangesAsync(ct);
            var refreshed = await ComputeImpactAsync(ctx, row, lot, ct);
            row.ImpactJson = Serialize(refreshed); row.ImpactGeneratedAtUtc = clock.UtcNow;
            await store.UpdateRecallAsync(row, ct);
            await uow.SaveChangesAsync(ct);
        }
        else
        {
            await uow.SaveChangesAsync(ct);
        }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.recall.created", "batch-recall", row.RecallId,
            $"{reference};{actionType};{lot.LotNumber};{severity}", reason, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.recalled", null, "batch-recall", row.RecallId, reference, ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.recall.manage",
            NotificationEvents.InventoryBatchRecalled, "batch-recall", row.RecallId, null, ctx.MembershipId,
            row.RecallId.ToString("N"), ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.recall.manage",
            NotificationEvents.InventoryRecallImpactUpdated, "batch-recall", row.RecallId, null, ctx.MembershipId,
            $"{row.RecallId:N}:initial", ct);
        return Result<BatchRecallView>.Ok(await ToRecallViewAsync(ctx, row, ct));
    }

    public async Task<Result<BatchRecallView>> ContainRecallAsync(MembershipContext ctx, Guid recallId,
        RecallDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.recall.manage")) return Result<BatchRecallView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BatchRecallView>.Fail(writable.Error);
        var row = await store.GetRecallAsync(recallId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<BatchRecallView>.Fail(Errors.NotFound("batch-recall", recallId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<BatchRecallView>.Fail(Errors.Conflict("Recall changed concurrently; refresh and retry."));
        if (row.Status is not (RecallStatus.Open or RecallStatus.Contained))
            return Result<BatchRecallView>.Fail(Errors.Conflict($"Recall is {row.Status} and cannot be contained again."));
        var lot = await lots.GetAsync(row.LotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId) return Result<BatchRecallView>.Fail(Errors.NotFound("lot", row.LotId.ToString()));
        await using (var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            try
            {
                await ContainCoreAsync(ctx, row, lot, Blank(input.Note) ?? "Containment performed", ct);
                await uow.SaveChangesAsync(ct);
                var refreshed = await ComputeImpactAsync(ctx, row, lot, ct);
                row.ImpactJson = Serialize(refreshed); row.ImpactGeneratedAtUtc = clock.UtcNow;
                await store.UpdateRecallAsync(row, ct);
                await uow.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                /* transaction rolls back on dispose */
                return Result<BatchRecallView>.Fail(Errors.Conflict("Recall or stock changed concurrently; refresh and retry."));
            }
        }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.recall.contained", "batch-recall", recallId,
            $"{row.Reference};lot={lot.LotNumber}", input.Note, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.recall.contained", null, "batch-recall", recallId, row.Reference, ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.recall.manage",
            NotificationEvents.InventoryRecallImpactUpdated, "batch-recall", recallId, null, ctx.MembershipId,
            $"{recallId:N}:contained", ct);
        return Result<BatchRecallView>.Ok(await ToRecallViewAsync(ctx, row, ct));
    }

    private async Task ContainCoreAsync(MembershipContext ctx, BatchRecall row, InventoryLot lot, string note, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var quarantined = 0m;
        var positions = (await movements.LotQuantitiesAsync(ctx.OrgId, lot.ItemId, lot.LotId, ct)).Where(q => q.Quantity > 0).ToList();
        foreach (var pos in positions)
        {
            var already = await store.QuarantinedQuantityAsync(ctx.OrgId, lot.ItemId, pos.LocationId, lot.LotId, ct);
            var qty = Math.Max(0m, pos.Quantity - already);
            if (qty <= 0) continue;
            var q = new StockQuarantine
            {
                QuarantineId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = lot.ItemId, LotId = lot.LotId,
                LocationId = pos.LocationId, Quantity = qty, BaseQuantity = qty, Unit = "unit",
                ReasonCategory = "Recall", Reason = $"{row.ActionType} {row.Reference}: {row.Reason}",
                SourceEventType = "BatchRecall", SourceReference = row.RecallId.ToString("N"),
                Status = QuarantineStatus.Open, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
            };
            var itemForUnit = await items.GetAsync(lot.ItemId, ct);
            if (itemForUnit is not null) q.Unit = itemForUnit.Unit;
            await store.AddQuarantineAsync(q, ct);
            await movements.AddAsync(new StockMovement
            {
                MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = lot.ItemId, LocationId = pos.LocationId,
                Type = StockMovementType.Quarantine, Quantity = qty, Unit = q.Unit, Lot = lot.LotNumber,
                LotId = lot.LotId, Reference = $"RECALL:{row.Reference}", Reason = q.Reason,
                ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
            }, ct);
            quarantined += qty;
        }
        var releasedCount = 0;
        var activeReservations = await reservations.ListActiveForLotAsync(ctx.OrgId, lot.LotId, 500, ct);
        var item = await items.GetAsync(lot.ItemId, ct);
        foreach (var r in activeReservations)
        {
            var res = await reservations.GetAsync(r.ReservationId, ct);
            if (res is null || res.Status != ReservationStatus.Active) continue;
            var remaining = res.RemainingQty;
            res.RemainingQty = 0m; res.Status = ReservationStatus.Released;
            res.ReleaseReason = $"Recall {row.Reference}: {row.Reason}"; res.ClosedAtUtc = now;
            await reservations.UpdateAsync(res, ct);
            if (remaining > 0)
            {
                await movements.AddAsync(new StockMovement
                {
                    MovementId = Guid.NewGuid(), OrgId = ctx.OrgId, ItemId = lot.ItemId, LocationId = res.LocationId,
                    Type = StockMovementType.Release, Quantity = remaining, Unit = item?.Unit ?? "pc",
                    CaseId = res.CaseId, TaskId = res.TaskId, ReservationId = res.ReservationId,
                    Lot = lot.LotNumber, LotId = lot.LotId, Reference = $"RECALL:{row.Reference}",
                    Reason = res.ReleaseReason, OpKey = $"recall-release:{row.RecallId:N}:{res.ReservationId:N}",
                    ActorMembershipId = ctx.MembershipId, CreatedAtUtc = now
                }, ct);
            }
            releasedCount++;
        }
        lot.Status = InventoryLotStatus.Recalled;
        lot.Notes = AppendNote(lot.Notes, $"{row.ActionType} {row.Reference}: {row.Reason}");
        await lots.UpdateAsync(lot, ct);
        await store.AddRecallActionAsync(new BatchRecallAction
        {
            ActionId = Guid.NewGuid(), OrgId = ctx.OrgId, RecallId = row.RecallId, ActionType = "MarkLotRecalled",
            Status = "Performed", TargetReference = lot.LotId.ToString(), DetailsJson = Serialize(new { lot = lot.LotNumber }),
            PerformedByMembershipId = ctx.MembershipId, PerformedAtUtc = now
        }, ct);
        await store.AddRecallActionAsync(new BatchRecallAction
        {
            ActionId = Guid.NewGuid(), OrgId = ctx.OrgId, RecallId = row.RecallId, ActionType = "QuarantineRemainingStock",
            Status = "Performed", TargetReference = null,
            DetailsJson = Serialize(new { quarantinedBaseQuantity = quarantined, locations = positions.Select(p => p.LocationId).ToList() }),
            PerformedByMembershipId = ctx.MembershipId, PerformedAtUtc = now
        }, ct);
        await store.AddRecallActionAsync(new BatchRecallAction
        {
            ActionId = Guid.NewGuid(), OrgId = ctx.OrgId, RecallId = row.RecallId, ActionType = "ReleaseActiveReservations",
            Status = "Performed", TargetReference = null, DetailsJson = Serialize(new { releasedCount }),
            PerformedByMembershipId = ctx.MembershipId, PerformedAtUtc = now
        }, ct);
        var impact = await ComputeImpactAsync(ctx, row, lot, ct);
        row.ImpactJson = Serialize(impact); row.ImpactGeneratedAtUtc = now;
        row.Status = RecallStatus.Contained;
        if (note.Length > 0) row.RequiredContainment = AppendNote(row.RequiredContainment, $"Containment note: {note}", 1000);
        await store.UpdateRecallAsync(row, ct);
    }

    public async Task<Result<BatchRecallView>> ReviewRecallAsync(MembershipContext ctx, Guid recallId,
        RecallDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.recall.manage")) return Result<BatchRecallView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BatchRecallView>.Fail(writable.Error);
        var row = await store.GetRecallAsync(recallId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<BatchRecallView>.Fail(Errors.NotFound("batch-recall", recallId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<BatchRecallView>.Fail(Errors.Conflict("Recall changed concurrently; refresh and retry."));
        if (row.Status is not (RecallStatus.Open or RecallStatus.Contained))
            return Result<BatchRecallView>.Fail(Errors.Conflict($"Recall is {row.Status} and cannot be reviewed."));
        var note = Blank(input.Note);
        if (note is null || note.Length < 3) return Result<BatchRecallView>.Fail(Errors.Validation("A review note of 3-1000 characters is required."));
        if (note.Length > 1000) return Result<BatchRecallView>.Fail(Errors.Validation("Review note is limited to 1000 characters."));
        var lot = await lots.GetAsync(row.LotId, ct);
        if (lot is null) return Result<BatchRecallView>.Fail(Errors.NotFound("lot", row.LotId.ToString()));
        if (row.Status == RecallStatus.Open)
            return Result<BatchRecallView>.Fail(Errors.Conflict("Perform containment before final review."));
        var impact = await ComputeImpactAsync(ctx, row, lot, ct);
        row.ImpactJson = Serialize(impact); row.ImpactGeneratedAtUtc = clock.UtcNow;
        row.Status = RecallStatus.Reviewed; row.ReviewedByMembershipId = ctx.MembershipId;
        row.ReviewedAtUtc = clock.UtcNow; row.ReviewedNote = note;
        await store.UpdateRecallAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<BatchRecallView>.Fail(Errors.Conflict("Recall changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.recall.reviewed", "batch-recall", recallId, row.Reference, note, ct);
        await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.recall.close",
            NotificationEvents.InventoryRecallImpactUpdated, "batch-recall", recallId, null, ctx.MembershipId,
            $"{recallId:N}:reviewed", ct);
        return Result<BatchRecallView>.Ok(await ToRecallViewAsync(ctx, row, ct));
    }

    public async Task<Result<BatchRecallView>> CloseRecallAsync(MembershipContext ctx, Guid recallId,
        RecallDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.recall.close")) return Result<BatchRecallView>.Fail(Errors.Forbidden());
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BatchRecallView>.Fail(writable.Error);
        var row = await store.GetRecallAsync(recallId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<BatchRecallView>.Fail(Errors.NotFound("batch-recall", recallId.ToString()));
        if (input.ExpectedRowVersion is not null && !RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<BatchRecallView>.Fail(Errors.Conflict("Recall changed concurrently; refresh and retry."));
        if (row.Status != RecallStatus.Reviewed)
            return Result<BatchRecallView>.Fail(Errors.Conflict("Recall must complete containment and documented review before closure."));
        var note = Blank(input.Note);
        if (note is null || note.Length < 3) return Result<BatchRecallView>.Fail(Errors.Validation("A closure note of 3-1000 characters is required."));
        if (note.Length > 1000) return Result<BatchRecallView>.Fail(Errors.Validation("Closure note is limited to 1000 characters."));
        var lot = await lots.GetAsync(row.LotId, ct);
        if (lot is null) return Result<BatchRecallView>.Fail(Errors.NotFound("lot", row.LotId.ToString()));
        if (lot.Status != InventoryLotStatus.Recalled)
            return Result<BatchRecallView>.Fail(Errors.Conflict("Lot must remain marked Recalled while the recall is active."));
        var impact = await ComputeImpactAsync(ctx, row, lot, ct);
        row.ImpactJson = Serialize(impact); row.ImpactGeneratedAtUtc = clock.UtcNow;
        row.Status = RecallStatus.Closed; row.ClosedByMembershipId = ctx.MembershipId;
        row.ClosedAtUtc = clock.UtcNow; row.ClosureNote = note;
        await store.UpdateRecallAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<BatchRecallView>.Fail(Errors.Conflict("Recall changed concurrently; refresh and retry.")); }
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.recall.closed", "batch-recall", recallId, row.Reference, note, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.recall.closed", null, "batch-recall", recallId, row.Reference, ct);
        return Result<BatchRecallView>.Ok(await ToRecallViewAsync(ctx, row, ct));
    }

    public async Task<Result<RecallImpactView>> GetRecallImpactAsync(MembershipContext ctx, Guid recallId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.traceability.read")) return Result<RecallImpactView>.Fail(Errors.Forbidden());
        var row = await store.GetRecallAsync(recallId, ct);
        if (row is null || row.OrgId != ctx.OrgId) return Result<RecallImpactView>.Fail(Errors.NotFound("batch-recall", recallId.ToString()));
        var lot = await lots.GetAsync(row.LotId, ct);
        if (lot is null || lot.OrgId != ctx.OrgId) return Result<RecallImpactView>.Fail(Errors.NotFound("lot", row.LotId.ToString()));
        return Result<RecallImpactView>.Ok(await ComputeImpactAsync(ctx, row, lot, ct));
    }

    private async Task<RecallImpactView> ComputeImpactAsync(MembershipContext ctx, BatchRecall row, InventoryLot lot, CancellationToken ct)
    {
        var trace = await BuildBatchTraceAsync(ctx, lot, ct);
        var issueRows = await store.ListTraceIssuesAsync(ctx.OrgId, lot.LotId, null, null, null, 500, ct);
        var issueIds = issueRows.Select(i => i.IssueId).ToList();
        var txRows = await store.ListIssueTransactionsAsync(ctx.OrgId, issueIds, ct);
        var disposalRows = await disposals.ListByLotAsync(ctx.OrgId, lot.LotId, 200, ct);
        var activeReservations = await reservations.ListActiveForLotAsync(ctx.OrgId, lot.LotId, 500, ct);
        var item = await items.GetAsync(lot.ItemId, ct);
        var issueViews = new List<RecallImpactIssueRow>();
        foreach (var i in issueRows)
        {
            var itemTx = txRows.Where(t => t.IssueId == i.IssueId).ToList();
            var consumed = itemTx.Where(t => t.Kind == MaterialIssueTransactionKind.Consumption).Sum(t => t.Quantity);
            var returned = itemTx.Where(t => t.Kind is MaterialIssueTransactionKind.ReturnToStock or MaterialIssueTransactionKind.ReturnToQuarantine).Sum(t => t.Quantity);
            var wasted = itemTx.Where(t => t.Kind == MaterialIssueTransactionKind.Waste).Sum(t => t.Quantity);
            var kase = i.CaseId.HasValue ? await cases.GetAsync(i.CaseId.Value, ct) : null;
            issueViews.Add(new RecallImpactIssueRow(i.IssueId, i.CaseId ?? Guid.Empty, kase?.CaseNumber, i.TaskId,
                lot.LotNumber, i.Quantity, consumed, returned, wasted,
                Math.Max(0m, i.Quantity - consumed - returned - wasted), i.Status.ToString(), i.IssuedAtUtc, i.Reference));
        }
        var confirmed = new List<RecallTraceCaseView>();
        var potential = new List<RecallTraceCaseView>();
        var confirmedIds = new HashSet<Guid>();
        var potentialIds = new HashSet<Guid>();
        foreach (var issue in issueRows)
        {
            if (!issue.CaseId.HasValue) continue;
            var itemTx = txRows.Where(t => t.IssueId == issue.IssueId && t.Kind is MaterialIssueTransactionKind.Consumption or MaterialIssueTransactionKind.Waste).Sum(t => t.Quantity);
            if (itemTx > 0) confirmedIds.Add(issue.CaseId.Value);
            else potentialIds.Add(issue.CaseId.Value);
        }
        foreach (var m in trace.Movements)
        {
            if (!m.CaseId.HasValue) continue;
            if (m.Type is "Consume" or "Waste") confirmedIds.Add(m.CaseId.Value);
            else if (m.Type is "Issue" or "Reserve") potentialIds.Add(m.CaseId.Value);
        }
        foreach (var r in activeReservations.Where(r => r.CaseId.HasValue)) potentialIds.Add(r.CaseId!.Value);
        foreach (var id in confirmedIds) potentialIds.Remove(id);
        var dispatchRows = await store.ListDispatchTraceAsync(ctx.OrgId, confirmedIds.Concat(potentialIds).Distinct().ToList(), ct);
        foreach (var id in confirmedIds)
        {
            var kase = await cases.GetAsync(id, ct);
            if (kase is null || kase.OrgId != ctx.OrgId) continue;
            confirmed.Add(new RecallTraceCaseView(id, kase.CaseNumber, kase.Status.ToString(), "Confirmed",
                "Consumption/waste recorded against this case", dispatchRows.Where(d => d.CaseId == id).ToList()));
        }
        foreach (var id in potentialIds)
        {
            var kase = await cases.GetAsync(id, ct);
            if (kase is null || kase.OrgId != ctx.OrgId) continue;
            potential.Add(new RecallTraceCaseView(id, kase.CaseNumber, kase.Status.ToString(), "Potential",
                "Reservation or issue exists without confirmed consumption", dispatchRows.Where(d => d.CaseId == id).ToList()));
        }
        var gaps = new List<string>(trace.Gaps);
        if (lot.ReceiptMovementId is null) gaps.Add("Batch has no receipt movement; backward provenance is incomplete.");
        if (issueRows.Any(i => !i.CaseId.HasValue)) gaps.Add("One or more issues have no case/task reference; affected cases may be unresolved.");
        if (issueRows.Any(i => i.LotId is null)) gaps.Add("Legacy untracked issues exist for the item; batch linkage is not guaranteed.");
        var onHand = trace.Lot.OnHand; var reserved = trace.Lot.Reserved; var quarantined = trace.Lot.Quarantined; var available = trace.Lot.Available;
        var issuedOutstanding = issueViews.Sum(i => i.RemainingQuantity);
        var consumedTotal = issueViews.Sum(i => i.ConsumedQuantity) + trace.Movements.Where(m => m.Type == "Consume").Sum(m => Math.Abs(m.Quantity));
        var returnedTotal = issueViews.Sum(i => i.ReturnedQuantity) + trace.Movements.Where(m => m.Type == "Return").Sum(m => m.Quantity);
        var wastedTotal = issueViews.Sum(i => i.WastedQuantity) + trace.Movements.Where(m => m.Type == "Waste").Sum(m => Math.Abs(m.Quantity));
        var disposedTotal = disposalRows.Sum(d => d.Quantity);
        var stock = trace.Lot.Locations.Select(l => new RecallImpactStockRow(l.LocationId, l.LocationName, l.OnHand, l.Reserved, l.Available)).ToList();
        var notes = new List<string>
        {
            "Confirmed affected cases have recorded consumption or waste of the recalled batch; potential cases have only issued/reserved links.",
            "Dispatch references are the existing Shipment records for confirmed/potential cases; recall does not send clinic/patient notifications.",
            "Impact is bounded to linked inventory/production/case records; unresolved traceability gaps are listed and are not treated as unaffected.",
            "Quality dispositions and CAPA investigations remain in Modules 07/08; linked references are preserved."
        };
        return new RecallImpactView(row.RecallId, row.Reference, lot.LotId, lot.LotNumber, lot.ManufacturerLot, lot.ItemId,
            item?.Sku ?? "?", item?.Name ?? "?", item?.Unit ?? "pc", trace.TraceabilityStatus, onHand, reserved,
            quarantined, available, issuedOutstanding, consumedTotal, returnedTotal, wastedTotal, disposedTotal,
            stock, issueViews, confirmed, potential, activeReservations.Select(r => r.ReservationId).ToList(),
            gaps.Distinct().ToList(), notes, clock.UtcNow);
    }

    private async Task<BatchRecallView> ToRecallViewAsync(MembershipContext ctx, BatchRecall r, CancellationToken ct)
    {
        var item = await items.GetAsync(r.ItemId, ct);
        var lot = await lots.GetAsync(r.LotId, ct);
        var actions = await store.ListRecallActionsAsync(ctx.OrgId, r.RecallId, ct);
        var actionViews = new List<RecallActionView>();
        foreach (var a in actions)
            actionViews.Add(new RecallActionView(a.ActionId, a.ActionType, a.Status, a.TargetReference, a.DetailsJson,
                a.PerformedAtUtc, await store.GetMemberNameAsync(ctx.OrgId, a.PerformedByMembershipId, ct)));
        return new BatchRecallView(r.RecallId, r.Reference, r.ActionType, r.LotId, lot?.LotNumber ?? "?", r.ManufacturerLotLabel,
            r.ItemId, item?.Sku ?? "?", item?.Name ?? "?", r.SourceType, r.SourceReference, r.Reason, r.Severity,
            r.Status.ToString(), r.RequiredContainment, r.LinkedCapaActionId, r.LinkedNonconformanceId, r.ImpactJson,
            r.ImpactGeneratedAtUtc, r.InitiatedAtUtc, await store.GetMemberNameAsync(ctx.OrgId, r.InitiatedByMembershipId, ct),
            r.ReviewedAtUtc, r.ReviewedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, r.ReviewedByMembershipId.Value, ct) : null,
            r.ReviewedNote, r.ClosedAtUtc, r.ClosedByMembershipId.HasValue ? await store.GetMemberNameAsync(ctx.OrgId, r.ClosedByMembershipId.Value, ct) : null,
            r.ClosureNote, actionViews, RowVersionCodec.ToToken(r.RowVersion));
    }
}
