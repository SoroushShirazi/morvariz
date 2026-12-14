// Interactive dental case presentation: read-only, audience-aware composition
// over the existing case, chart, asset, design, production, quality, inventory,
// shipment and portal services. No new tables, no writes, no clinical inference.
//
// Two explicit audiences:
//   internal - staff with cases.read; each additional section still requires its
//              own permission (assets.read, tasks.read, quality.read, ...).
//   clinic   - authenticated portal membership scoped to the case's clinic; the
//              server returns only clinic-safe fields and never internal notes,
//              production, quality or material records.
// Patient-facing/public access is intentionally NOT implemented.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Portal;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Cases;

public sealed record PresentationLine(
    string Tooth, string? CatalogCode, string? CatalogName, string? Category,
    string Shade, string? Material, int Quantity, string Status,
    string? UnitRole, string? Notes);

public sealed record PresentationAsset(
    Guid AssetId, string FileName, string ContentType, long SizeBytes,
    int? Version, string? Sha256, string? Role, DateTimeOffset CreatedAtUtc,
    string ContentPath);

public sealed record PresentationHandoff(
    Guid HandoffId, Guid AssetId, int AssetVersion, int? SourceRevisionNumber,
    string Status, string? Note, string? FileName, DateTimeOffset CreatedAtUtc);

public sealed record PresentationApproval(
    Guid ApprovalId, Guid AssetId, int AssetVersion, string Decision,
    string Reason, DateTimeOffset CreatedAtUtc);

public sealed record PresentationRevisionRequest(
    Guid RequestId, Guid AssetId, int AssetVersion, string Body, string Status,
    string? ResolutionNote, string? Tooth, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ResolvedAtUtc);

public sealed record PresentationDesign(
    PresentationHandoff? ActiveHandoff,
    IReadOnlyList<PresentationHandoff> Handoffs,
    IReadOnlyList<PresentationApproval> Approvals,
    IReadOnlyList<PresentationRevisionRequest> Revisions);

public sealed record PresentationOperation(
    Guid OperationId, string Type, string Status, string? EquipmentName,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc, string? Outcome);

public sealed record PresentationProductionTask(
    Guid TaskId, string Title, string Kind, string Status, string Priority,
    DateOnly? DueDate, DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc, string? StatusNote,
    IReadOnlyList<PresentationOperation> Operations,
    string? EquipmentName, string? WorkcellName,
    IReadOnlyList<string> BlockerCodes);

public sealed record PresentationInspection(
    Guid InspectionId, Guid? TaskId, string Verdict, string? Reason, DateTimeOffset CreatedAtUtc);

public sealed record PresentationHold(
    Guid HoldId, string ScopeKind, Guid ScopeId, string Reason, DateTimeOffset CreatedAtUtc);

public sealed record PresentationQuality(
    IReadOnlyList<PresentationInspection> Inspections,
    IReadOnlyList<PresentationHold> Holds);

public sealed record PresentationMaterial(
    Guid MovementId, string ItemName, string Sku, string? Lot, decimal Quantity,
    string Unit, string Type, DateOnly? ExpiryDate, DateTimeOffset CreatedAtUtc);

public sealed record PresentationShipment(
    Guid ShipmentId, string Number, string Status, string? TrackingRef,
    DateTimeOffset? HandedOverAtUtc, DateTimeOffset? DeliveredAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record PresentationTimeline(
    string Action, string? Detail, DateTimeOffset AtUtc, string Category);

public sealed record PresentationMessage(
    Guid NoteId, string Body, bool IsMine, Guid? ReplyToNoteId, DateTimeOffset CreatedAtUtc);

public sealed record PresentationPermissions(
    bool CanDownloadAssets, bool CanOpenStudio, bool CanComment, bool CanUse3D);

public sealed record CasePresentation(
    Guid CaseId, string CaseNumber, string Status, string Priority,
    DateOnly? DueDate, DateTimeOffset CreatedAtUtc, DateTimeOffset GeneratedAtUtc,
    string Audience, bool IsLive,
    string ClinicName, string? DentistName, string PatientRef, string? Objective,
    string? RestorationSummary,
    CaseChart Chart,
    IReadOnlyList<PresentationLine> Lines,
    IReadOnlyList<PresentationAsset> Assets,
    PresentationDesign? Design,
    IReadOnlyList<PresentationProductionTask>? Production,
    PresentationQuality? Quality,
    IReadOnlyList<PresentationMaterial>? Materials,
    IReadOnlyList<PresentationShipment> Shipments,
    IReadOnlyList<PresentationTimeline> Timeline,
    IReadOnlyList<PresentationMessage>? Messages,
    PresentationPermissions Permissions,
    IReadOnlyList<string> Unavailable);

public sealed class CasePresentationService(
    CaseService caseService,
    CaseChartService chartService,
    DigitalAssetService files,
    PortalService portal,
    DesignHandoffService handoffs,
    DesignApprovalService approvals,
    DesignRevisionService revisions,
    ProductionService production,
    ProductionVisualizationService visualization,
    InventoryService inventory,
    IInventoryItemStore inventoryItems,
    ShipmentService shipments,
    IQualityHoldStore holds,
    ICaseStore cases,
    IDesignHandoffStore handoffStore,
    IClock clock)
{
    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IReadOnlyList<PresentationLine> FlattenLines(
        CaseChart chart, bool includeNotes)
    {
        var rows = new List<PresentationLine>();
        foreach (var tooth in chart.Teeth)
        {
            foreach (var line in tooth.Lines)
            {
                rows.Add(new PresentationLine(
                    tooth.Code, BlankToNull(line.CatalogCode), BlankToNull(line.CatalogName),
                    BlankToNull(line.CatalogCategory), line.Shade, line.Material,
                    line.Quantity, line.Status, line.UnitRole,
                    includeNotes ? line.Notes : null));
            }
        }
        foreach (var line in chart.UnmappedLines)
        {
            rows.Add(new PresentationLine(
                string.Empty, BlankToNull(line.CatalogCode), BlankToNull(line.CatalogName),
                BlankToNull(line.CatalogCategory), line.Shade, line.Material,
                line.Quantity, line.Status, line.UnitRole,
                includeNotes ? line.Notes : null));
        }
        return rows;
    }

    private static string? RestorationSummary(IReadOnlyList<PresentationLine> lines)
    {
        var names = lines.Select(l => l.CatalogName)
            .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
        return names.Count == 0 ? null : string.Join(", ", names);
    }

    private static IReadOnlyList<PresentationTimeline> InternalTimeline(
        IReadOnlyList<CaseEventDetails> events,
        IReadOnlyList<PresentationHold>? holds,
        IReadOnlyList<PresentationMaterial>? materials)
    {
        var rows = events.Select(e => new PresentationTimeline(
            e.Action, e.Detail ?? e.Reason, e.CreatedAtUtc, "case")).ToList();
        if (holds is not null)
            rows.AddRange(holds.Select(h => new PresentationTimeline(
                "quality.hold-active", h.Reason, h.CreatedAtUtc, "quality")));
        if (materials is not null)
            rows.AddRange(materials.Select(m => new PresentationTimeline(
                m.Type, $"{m.ItemName} {m.Quantity} {m.Unit}"
                    + (string.IsNullOrWhiteSpace(m.Lot) ? "" : $" / {m.Lot}"),
                m.CreatedAtUtc, "material")));
        return rows.OrderByDescending(r => r.AtUtc).Take(200).ToList();
    }

    private static IReadOnlyList<PresentationTimeline> ClinicTimeline(Case kase)
    {
        var rows = new List<PresentationTimeline>
        {
            new("case.created", null, kase.CreatedAtUtc, "case")
        };
        if (kase.SubmittedAtUtc.HasValue)
            rows.Add(new("case.submitted", null, kase.SubmittedAtUtc.Value, "case"));
        if (kase.DecidedAtUtc.HasValue)
        {
            var action = kase.Status switch
            {
                CaseStatus.Accepted => "case.accepted",
                CaseStatus.Rejected => "case.rejected",
                CaseStatus.Completed => "case.completed",
                CaseStatus.Cancelled => "case.cancelled",
                _ => "case.decided"
            };
            rows.Add(new(action, null, kase.DecidedAtUtc.Value, "case"));
        }
        return rows.OrderByDescending(r => r.AtUtc).ToList();
    }

    public async Task<Result<CasePresentation>> GetInternalAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CasePresentation>.Fail(Errors.Forbidden());
        var detail = await caseService.GetAsync(ctx, caseId, ct);
        if (detail.IsFailure) return Result<CasePresentation>.Fail(detail.Error!);

        var chart = await chartService.GetAsync(ctx, caseId, ct);
        if (chart.IsFailure) return Result<CasePresentation>.Fail(chart.Error!);

        var unavailable = new List<string>();
        var lines = FlattenLines(chart.Value, includeNotes: true);

        var assets = new List<PresentationAsset>();
        if (ctx.Has("assets.read"))
        {
            var rows = await files.ListForCaseAsync(ctx, caseId, ct);
            if (rows.IsSuccess)
                assets = rows.Value.Select(a => new PresentationAsset(
                    a.AssetId, a.FileName, a.ContentType, a.SizeBytes, a.Version,
                    a.Sha256, a.Role, a.CreatedAtUtc, $"/files/{a.AssetId}/content")).ToList();
            else unavailable.Add("assets");
        }
        else unavailable.Add("assets");

        PresentationDesign? design = null;
        if (ctx.Has("cases.read"))
        {
            var approvalRows = await approvals.ListAsync(ctx, caseId, ct);
            var revisionRows = await revisions.ListAsync(ctx, caseId, ct);
            var handoffRows = ctx.Has("tasks.read")
                ? await handoffs.ListAsync(ctx, caseId, null, ct)
                : null;
            if (!ctx.Has("tasks.read")) unavailable.Add("designHandoffs");
            if (approvalRows.IsSuccess && revisionRows.IsSuccess)
            {
                var assetName = assets.ToDictionary(a => a.AssetId, a => a.FileName);
                var mappedHandoffs = (handoffRows?.Value ?? [])
                    .Select(h => new PresentationHandoff(
                        h.HandoffId, h.AssetId, h.AssetVersion, h.SourceRevisionNumber,
                        h.Status, h.Note,
                        assetName.GetValueOrDefault(h.AssetId), h.CreatedAtUtc))
                    .ToList();
                design = new PresentationDesign(
                    mappedHandoffs.FirstOrDefault(h => h.Status == "Active")
                        ?? mappedHandoffs.FirstOrDefault(),
                    mappedHandoffs,
                    approvalRows.Value.Items.Select(a => new PresentationApproval(
                        a.ApprovalId, a.AssetId, a.AssetVersion, a.Decision,
                        a.Reason, a.CreatedAtUtc)).ToList(),
                    revisionRows.Value.Select(r => new PresentationRevisionRequest(
                        r.RequestId, r.AssetId, r.AssetVersion, r.Body, r.Status,
                        r.ResolutionNote, r.Tooth, r.CreatedAtUtc, r.ResolvedAtUtc)).ToList());
            }
            else unavailable.Add("design");
        }

        IReadOnlyList<PresentationProductionTask>? productionRows = null;
        if (ctx.Has("tasks.read"))
        {
            var taskPage = await production.SearchTasksAsync(
                ctx, caseId, null, null, null, false, null, null, 1, 200, ct);
            if (taskPage.IsSuccess)
            {
                var mapped = new List<PresentationProductionTask>();
                foreach (var task in taskPage.Value.Items)
                {
                    var job = await visualization.GetAsync(ctx, ctx.OrgId, task.TaskId, ct);
                    if (!job.IsSuccess) continue;
                    var d = job.Value;
                    mapped.Add(new PresentationProductionTask(
                        task.TaskId, task.Title, task.Kind.ToString(), task.Status.ToString(),
                        task.Priority.ToString(),
                        task.DueDate, task.CreatedAtUtc, task.StartedAtUtc, task.CompletedAtUtc,
                        task.StatusNote,
                        d.Operations.Select(o => new PresentationOperation(
                            o.OperationId, o.Type, o.Status, o.EquipmentName,
                            o.StartedAtUtc, o.CompletedAtUtc, o.Outcome)).ToList(),
                        d.Summary.EquipmentName, d.Summary.WorkcellName,
                        d.Summary.Blockers.Select(b => b.Code).ToList()));
                }
                productionRows = mapped;
            }
            else unavailable.Add("production");
        }
        else unavailable.Add("production");

        PresentationQuality? quality = null;
        IReadOnlyList<PresentationHold>? holdRows = null;
        if (ctx.Has("quality.read"))
        {
            var inspectionRows = await production.ListInspectionsAsync(ctx, caseId, ct);
            if (inspectionRows.IsSuccess)
            {
                var caseHolds = await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.Case, caseId, ct);
                var taskIds = productionRows?.Select(t => t.TaskId).ToList() ?? [];
                var taskHolds = new List<QualityHold>();
                foreach (var taskId in taskIds)
                    taskHolds.AddRange(await holds.ListActiveForScopeAsync(
                        ctx.OrgId, HoldScopeKind.Task, taskId, ct));
                holdRows = caseHolds.Concat(taskHolds)
                    .Select(h => new PresentationHold(
                        h.HoldId, h.ScopeKind.ToString(), h.ScopeId, h.Reason, h.CreatedAtUtc))
                    .ToList();
                quality = new PresentationQuality(
                    inspectionRows.Value.Select(i => new PresentationInspection(
                        i.InspectionId, i.TaskId, i.Verdict, i.Reason, i.CreatedAtUtc)).ToList(),
                    holdRows);
            }
            else unavailable.Add("quality");
        }
        else unavailable.Add("quality");

        IReadOnlyList<PresentationMaterial>? materials = null;
        if (ctx.Has("inventory.read"))
        {
            var movementRows = await inventory.ListMovementsAsync(
                ctx, null, null, caseId, null, null, 1, 100, ct);
            if (movementRows.IsSuccess)
            {
                var names = new Dictionary<Guid, string>();
                foreach (var itemId in movementRows.Value.Items.Select(m => m.ItemId).Distinct())
                {
                    var item = await inventoryItems.GetAsync(itemId, ct);
                    if (item is not null && item.OrgId == ctx.OrgId) names[itemId] = item.Name;
                }
                materials = movementRows.Value.Items.Select(m => new PresentationMaterial(
                    m.MovementId, names.GetValueOrDefault(m.ItemId, m.ItemSku), m.ItemSku,
                    m.Lot, m.Quantity, m.Unit, m.Type, m.ExpiryDate, m.CreatedAtUtc)).ToList();
            }
            else unavailable.Add("materials");
        }
        else unavailable.Add("materials");

        var shipmentRows = new List<PresentationShipment>();
        if (ctx.Has("shipping.read"))
        {
            var rows = await shipments.ListByCaseAsync(ctx, caseId, ct);
            if (rows.IsSuccess)
                shipmentRows = rows.Value.Select(s => new PresentationShipment(
                    s.ShipmentId, s.ShipmentNumber, s.Status, s.TrackingRef,
                    null, null, s.CreatedAtUtc)).ToList();
            else unavailable.Add("shipments");
        }
        else unavailable.Add("shipments");

        var eventRows = await caseService.ListEventsAsync(ctx, caseId, ct);
        var timeline = eventRows.IsSuccess
            ? InternalTimeline(eventRows.Value, holdRows, materials)
            : [];

        return Result<CasePresentation>.Ok(new CasePresentation(
            detail.Value.CaseId, detail.Value.CaseNumber, detail.Value.Status,
            detail.Value.Priority, detail.Value.DueDate, detail.Value.CreatedAtUtc,
            clock.UtcNow, "internal", true,
            detail.Value.ClinicName, detail.Value.DentistName, detail.Value.PatientRef,
            detail.Value.Notes, RestorationSummary(lines), chart.Value, lines, assets,
            design, productionRows, quality, materials, shipmentRows, timeline, null,
            new PresentationPermissions(
                CanDownloadAssets: ctx.Has("assets.download"),
                CanOpenStudio: true,
                CanComment: false,
                CanUse3D: ctx.Has("assets.download")),
            unavailable.Distinct().ToList()));
    }

    public async Task<Result<CasePresentation>> GetClinicAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
            return Result<CasePresentation>.Fail(Errors.Forbidden(
                "Portal access requires a clinic-scoped membership."));

        var portalCase = await portal.GetMyCaseAsync(ctx, caseId, ct);
        if (portalCase.IsFailure) return Result<CasePresentation>.Fail(portalCase.Error!);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId || kase.ClinicId != ctx.PortalClinicId.Value)
            return Result<CasePresentation>.Fail(Errors.NotFound("case", caseId.ToString()));

        var chart = await chartService.GetPortalAsync(ctx, caseId, ct);
        if (chart.IsFailure) return Result<CasePresentation>.Fail(chart.Error!);
        var clinicChart = chart.Value with { Assets = [] };
        var lines = FlattenLines(clinicChart, includeNotes: false);

        var unavailable = new List<string> { "production", "quality", "materials", "designApprovals", "internalNotes" };
        var assets = new List<PresentationAsset>();
        var filesResult = await portal.ListMyFilesAsync(ctx, caseId, ct);
        if (filesResult.IsSuccess)
            assets = filesResult.Value.Select(a => new PresentationAsset(
                a.AssetId, a.FileName, a.ContentType, a.SizeBytes, null, null, null,
                a.CreatedAtUtc, $"/portal/cases/{caseId}/files/{a.AssetId}/content")).ToList();
        else unavailable.Add("assets");

        var assetNames = assets.ToDictionary(a => a.AssetId, a => a.FileName);
        var handoffRows = await handoffStore.ListForCaseAsync(ctx.OrgId, caseId, ct);
        var activeHandoffs = handoffRows
            .Where(h => h.Status == DesignHandoffStatus.Active)
            .OrderByDescending(h => h.CreatedAtUtc)
            .Select(h => new PresentationHandoff(
                h.HandoffId, h.AssetId, h.AssetVersion, h.SourceRevisionNumber,
                h.Status.ToString(), null, assetNames.GetValueOrDefault(h.AssetId),
                h.CreatedAtUtc)).ToList();
        var design = activeHandoffs.Count == 0
            ? null
            : new PresentationDesign(activeHandoffs[0], activeHandoffs, [], []);

        var shipmentRows = new List<PresentationShipment>();
        var shipmentResult = await portal.ListMyShipmentsAsync(ctx, caseId, ct);
        if (shipmentResult.IsSuccess)
            shipmentRows = shipmentResult.Value.Select(s => new PresentationShipment(
                s.ShipmentId, s.ShipmentNumber, s.Status, s.TrackingRef,
                s.HandedOverAtUtc, s.DeliveredAtUtc, s.CreatedAtUtc)).ToList();

        var messages = new List<PresentationMessage>();
        var notesResult = await portal.ListMyNotesAsync(ctx, caseId, ct);
        if (notesResult.IsSuccess)
            messages = notesResult.Value.Select(n => new PresentationMessage(
                n.NoteId, n.Body, n.IsMine, n.ReplyToNoteId, n.CreatedAtUtc)).ToList();

        return Result<CasePresentation>.Ok(new CasePresentation(
            portalCase.Value.CaseId, portalCase.Value.CaseNumber, portalCase.Value.Status,
            portalCase.Value.Priority, portalCase.Value.DueDate, portalCase.Value.CreatedAtUtc,
            clock.UtcNow, "clinic", true,
            portalCase.Value.ClinicName, portalCase.Value.DentistName,
            portalCase.Value.PatientRef, null, RestorationSummary(lines),
            clinicChart, lines, assets, design, null, null, null,
            shipmentRows, ClinicTimeline(kase), messages,
            new PresentationPermissions(
                CanDownloadAssets: true,
                CanOpenStudio: false,
                CanComment: ctx.Has("portal.read"),
                CanUse3D: true),
            unavailable));
    }
}
