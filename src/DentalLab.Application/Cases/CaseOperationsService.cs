// Batch83: read-only operational composition for one case. No writes, no
// state transitions, no new tables. Every section reuses an existing
// service (permissions, tenant scope, and domain rules inherited); a denied
// section is reported as unavailable, never bypassed. Derived values
// (stage, blockers, next actions) are computed from authoritative rows and
// documented in case-operational-state-contract.md — they are presentation,
// never a second source of truth.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Files;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Cases;

public sealed record OpsAssetVersion(Guid AssetId, string FileName, int Version, DateTimeOffset CreatedAtUtc);
public sealed record OpsAssets(int Total, int LatestVersion, IReadOnlyList<OpsAssetVersion> Versions);
public sealed record OpsHandoffItem(Guid HandoffId, int AssetVersion, Guid? TaskId, string Status, DateTimeOffset CreatedAtUtc);
public sealed record OpsHandoffs(int Total, int Active, bool HasIncoming, IReadOnlyList<OpsHandoffItem> Items);
public sealed record OpsTaskItem(Guid TaskId, string Title, string Kind, string Status, Guid? Assignee, DateTimeOffset CreatedAtUtc, DateTimeOffset? CompletedAtUtc);
public sealed record OpsProduction(int Open, IReadOnlyList<OpsTaskItem> OpenItems, IReadOnlyList<OpsTaskItem> RecentCompleted);
public sealed record OpsInspectionItem(Guid InspectionId, string Verdict, Guid? TaskId, string? Reason, DateTimeOffset CreatedAtUtc);
public sealed record OpsQuality(IReadOnlyList<OpsInspectionItem> Latest, IReadOnlyList<OpsInspectionItem> FailsWithoutRework);
public sealed record OpsReviews(int Open, string? LatestApproval);
public sealed record OpsTicketItem(Guid TicketId, string Title, string Status);
public sealed record OpsTickets(int Open, IReadOnlyList<OpsTicketItem> Items);
public sealed record OpsShipmentItem(Guid ShipmentId, string Number, string Status, string? TrackingRef);
public sealed record OpsShipments(int Total, IReadOnlyList<OpsShipmentItem> Items);
public sealed record OpsInvoiceItem(Guid InvoiceId, string Number, string Status, string Currency, decimal Balance);
public sealed record OpsFinance(int Total, IReadOnlyDictionary<string, decimal> OutstandingByCurrency, IReadOnlyList<OpsInvoiceItem> Items);
public sealed record OpsInventory(int Movements, int ActiveReservations);
public sealed record OpsBlocker(string Code, string Severity, string Message, string? RecordKind, Guid? RecordId, string RequiredPermission, bool ResolvableByMe, string Href,
    string? Subject = null, string? Detail = null, int? Count = null);
public sealed record OpsAction(string Key, string Label, bool Allowed, string? Reason, string RequiredPermission, string Href, string? Subject = null);
public sealed record CaseOperationsOverview(
    Guid CaseId, string CaseNumber, string Status, string Priority,
    Guid ClinicId, Guid? AssignedMembershipId, DateOnly? DueDate, DateTimeOffset CreatedAtUtc,
    string Stage, bool WritesBlocked,
    OpsAssets? Assets, OpsHandoffs? Handoffs, OpsProduction? Production, OpsQuality? Quality,
    OpsReviews? Reviews, OpsTickets? Tickets, OpsShipments? Shipments, OpsFinance? Finance, OpsInventory? Inventory,
    IReadOnlyList<OpsBlocker> Blockers, IReadOnlyList<OpsAction> NextActions,
    IReadOnlyList<string> Unavailable);
public sealed record OperationsMetrics(
    IReadOnlyDictionary<string, int>? CasesByStatus,
    IReadOnlyDictionary<string, int>? TasksByStatus,
    int? ReworkActive,
    IReadOnlyDictionary<string, int>? HandoffsByStatus,
    int? PendingQc,
    IReadOnlyDictionary<string, int>? InvoicesByStatus,
    IReadOnlyList<string> Unavailable);

public sealed class CaseOperationsService(
    CaseService cases,
    ProductionService tasks,
    DesignHandoffService handoffs,
    DesignApprovalService approvals,
    DesignRevisionService reviews,
    SupportDeskService desk,
    ShipmentService shipments,
    FinanceService finance,
    Inventory.InventoryService inventory,
    ICaseAssetLinkStore caseAssets,
    IDesignHandoffStore handoffStore,
    IOrganizationStore orgs)
{
    private const int ListCap = 25;

    public async Task<Result<CaseOperationsOverview>> GetOverviewAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CaseOperationsOverview>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(ctx, caseId, ct);
        if (kase.IsFailure) return Result<CaseOperationsOverview>.Fail(kase.Error!);
        var k = kase.Value;
        var unavailable = new List<string>();
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        var writesBlocked = org is null || org.Status != OrgStatus.Active;

        T? Take<T>(Result<T> r, string section) where T : class
        {
            if (r.IsSuccess) return r.Value;
            if (r.Error!.Code == "forbidden") unavailable.Add(section);
            return null;
        }

        OpsAssets? assetSection = null;
        IReadOnlyList<DigitalAsset> linked = [];
        if (ctx.Has("assets.read"))
        {
            var rows = await caseAssets.ListAssetsForCaseAsync(ctx.OrgId, caseId, ct);
            var versions = new List<OpsAssetVersion>();
            foreach (var a in rows.OrderByDescending(a => a.Version).Take(ListCap))
                versions.Add(new OpsAssetVersion(a.AssetId, a.FileName, a.Version, a.CreatedAtUtc));
            linked = rows;
            assetSection = new OpsAssets(rows.Count,
                rows.Count == 0 ? 0 : rows.Max(a => a.Version), versions);
        }
        else unavailable.Add("assets");

        var handoffRows = Take(await handoffs.ListAsync(ctx, caseId, null, ct), "handoffs");
        OpsHandoffs? handoffSection = handoffRows is null ? null : new OpsHandoffs(
            handoffRows.Count, handoffRows.Count(h => h.Status == "Active"),
            handoffRows.Any(h => h.Status == "Active" && h.TaskId is null),
            handoffRows.Take(10).Select(h => new OpsHandoffItem(
                h.HandoffId, h.AssetVersion, h.TaskId, h.Status, h.CreatedAtUtc)).ToList());

        OpsProduction? prodSection = null;
        IReadOnlyList<ProductionTask> openTasks = [];
        IReadOnlyList<ProductionTask> reworkTasks = [];
        if (ctx.Has("tasks.read"))
        {
            var open = await tasks.SearchTasksAsync(ctx, caseId, null, null, null, false, null, null, 1, ListCap, ct);
            var done = await tasks.SearchTasksAsync(ctx, caseId, null, "Completed", null, false, null, null, 1, 5, ct);
            var rework = await tasks.SearchTasksAsync(ctx, caseId, null, null, "Rework", false, null, null, 1, ListCap, ct);
            if (open.IsSuccess && done.IsSuccess && rework.IsSuccess)
            {
                openTasks = open.Value.Items
                    .Where(t => t.Status is ProductionTaskStatus.Open
                        or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked).ToList();
                reworkTasks = rework.Value.Items;
                prodSection = new OpsProduction(
                    openTasks.Count,
                    openTasks.Select(t => new OpsTaskItem(t.TaskId, t.Title, t.Kind.ToString(), t.Status.ToString(),
                        t.AssignedMembershipId, t.CreatedAtUtc, t.CompletedAtUtc)).ToList(),
                    done.Value.Items.Select(t => new OpsTaskItem(t.TaskId, t.Title, t.Kind.ToString(), t.Status.ToString(),
                        t.AssignedMembershipId, t.CreatedAtUtc, t.CompletedAtUtc)).ToList());
            }
            else unavailable.Add("production");
        }
        else unavailable.Add("production");

        OpsQuality? qualitySection = null;
        IReadOnlyList<InspectionDetails> inspections = [];
        if (ctx.Has("quality.read"))
        {
            var list = await tasks.ListInspectionsAsync(ctx, caseId, ct);
            if (list.IsSuccess)
            {
                inspections = list.Value;
                var reworkFor = new HashSet<Guid>(reworkTasks
                    .Select(t => t.SourceInspectionId).OfType<Guid>());
                var fails = inspections.Where(i => i.Verdict == "Fail"
                    && !reworkFor.Contains(i.InspectionId)).ToList();
                qualitySection = new OpsQuality(
                    inspections.OrderByDescending(i => i.CreatedAtUtc).Take(3)
                        .Select(i => new OpsInspectionItem(i.InspectionId, i.Verdict, i.TaskId, i.Reason, i.CreatedAtUtc)).ToList(),
                    fails.Select(i => new OpsInspectionItem(i.InspectionId, i.Verdict, i.TaskId, i.Reason, i.CreatedAtUtc)).ToList());
            }
            else unavailable.Add("quality");
        }
        else unavailable.Add("quality");

        OpsReviews? reviewSection = null;
        int openReviews = 0;
        if (ctx.Has("cases.read"))
        {
            var ap = await approvals.ListAsync(ctx, caseId, ct);
            var rv = await reviews.ListAsync(ctx, caseId, ct);
            if (ap.IsSuccess && rv.IsSuccess)
            {
                openReviews = rv.Value.Count(r => r.Status == "Open");
                var latest = ap.Value.Items.OrderByDescending(a => a.CreatedAtUtc).FirstOrDefault();
                reviewSection = new OpsReviews(openReviews,
                    latest is null ? null : $"{latest.Decision} v{latest.AssetVersion}");
            }
            else unavailable.Add("reviews");
        }

        OpsTickets? ticketSection = null;
        if (ctx.Has("support.manage"))
        {
            var tk = await desk.SearchAsync(ctx, caseId, null, null, null, null, null, false, 1, ListCap, ct);
            if (tk.IsSuccess)
                ticketSection = new OpsTickets(
                    tk.Value.Items.Count(t => t.Status is SupportTicketStatus.Open
                        or SupportTicketStatus.InProgress or SupportTicketStatus.WaitingOnClinic),
                    tk.Value.Items.Take(10).Select(t => new OpsTicketItem(t.TicketId, t.Title, t.Status.ToString())).ToList());
            else unavailable.Add("tickets");
        }
        else unavailable.Add("tickets");

        OpsShipments? shipmentSection = null;
        if (ctx.Has("cases.read"))
        {
            var sh = await shipments.ListByCaseAsync(ctx, caseId, ct);
            if (sh.IsSuccess)
                shipmentSection = new OpsShipments(sh.Value.Count,
                    sh.Value.Take(10).Select(s => new OpsShipmentItem(
                        s.ShipmentId, s.ShipmentNumber, s.Status, s.TrackingRef)).ToList());
            else unavailable.Add("shipments");
        }

        OpsFinance? financeSection = null;
        if (ctx.Has("finance.read"))
        {
            var inv = await finance.SearchAsync(ctx, caseId, null, null, 1, ListCap, ct);
            if (inv.IsSuccess)
            {
                var byCcy = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                foreach (var i in inv.Value.Items.Where(i => i.Balance > 0))
                    byCcy[i.Currency] = byCcy.GetValueOrDefault(i.Currency) + i.Balance;
                financeSection = new OpsFinance(inv.Value.Total, byCcy,
                    inv.Value.Items.Take(10).Select(i => new OpsInvoiceItem(
                        i.InvoiceId, i.InvoiceNumber, i.Status, i.Currency, i.Balance)).ToList());
            }
            else unavailable.Add("finance");
        }
        else unavailable.Add("finance");

        OpsInventory? inventorySection = null;
        if (ctx.Has("inventory.read"))
        {
            var mv = await inventory.ListMovementsAsync(ctx, null, null, caseId, null, null, 1, 1, ct);
            var rv = await inventory.SearchReservationsAsync(ctx, null, caseId, null, "Active", 1, 1, ct);
            if (mv.IsSuccess && rv.IsSuccess)
                inventorySection = new OpsInventory(mv.Value.Total, rv.Value.Total);
            else unavailable.Add("inventory");
        }
        else unavailable.Add("inventory");

        var blockers = BuildBlockers(ctx, caseId, k.Status, assetSection, handoffSection,
            openTasks, qualitySection, openReviews, ticketSection, shipmentSection, writesBlocked);
        var actions = BuildActions(ctx, caseId, k.Status, assetSection, openTasks,
            qualitySection, handoffSection, writesBlocked);
        var stage = DeriveStage(k.Status, openTasks, qualitySection, handoffSection, shipmentSection);

        return Result<CaseOperationsOverview>.Ok(new CaseOperationsOverview(
            k.CaseId, k.CaseNumber, k.Status, k.Priority, k.ClinicId, k.AssignedMembershipId,
            k.DueDate, k.CreatedAtUtc, stage, writesBlocked,
            assetSection, handoffSection, prodSection, qualitySection, reviewSection,
            ticketSection, shipmentSection, financeSection, inventorySection,
            blockers, actions, unavailable.Distinct().ToList()));
    }

    private static string DeriveStage(string caseStatus,
        IReadOnlyList<ProductionTask> openTasks, OpsQuality? quality,
        OpsHandoffs? handoffs, OpsShipments? shipments)
    {
        // Derived presentation label only; every subsystem keeps its own state.
        if (caseStatus is "Draft" or "Submitted") return "Intake";
        if (caseStatus is "Cancelled" or "Rejected") return "Closed";
        if (caseStatus == "Completed") return "Done";
        if (openTasks.Any(t => t.Kind == ProductionTaskKind.Rework)) return "Rework";
        if (quality is not null && quality.FailsWithoutRework.Count > 0) return "QualityAttention";
        if (openTasks.Count > 0) return "Production";
        if (handoffs is not null && handoffs.Active > 0) return "ReadyForProduction";
        if (shipments is not null && shipments.Items.Any(s => s.Status is "Ready" or "HandedOver")) return "Logistics";
        return "Design";
    }

    private static List<OpsBlocker> BuildBlockers(MembershipContext ctx, Guid caseId,
        string caseStatus, OpsAssets? assets, OpsHandoffs? handoffs,
        IReadOnlyList<ProductionTask> openTasks, OpsQuality? quality, int openReviews,
        OpsTickets? tickets, OpsShipments? shipments, bool writesBlocked)
    {
        var list = new List<OpsBlocker>();
        var caseHref = $"/org/{ctx.OrgId}/cases/{caseId}";
        foreach (var t in openTasks.Where(t => t.Status == ProductionTaskStatus.Blocked))
            list.Add(new OpsBlocker("task-blocked", "blocking",
                $"Task '{t.Title}' is blocked{(t.StatusNote is null ? "" : ": " + t.StatusNote)}.",
                "task", t.TaskId, "tasks.update",
                ctx.Has("tasks.update"), $"{caseHref}#task-{t.TaskId}", t.Title, t.StatusNote));
        if (quality is not null)
            foreach (var f in quality.FailsWithoutRework)
                list.Add(new OpsBlocker("rework-missing", "blocking",
                    $"Failed inspection{(f.Reason is null ? "" : ": " + f.Reason)} has no rework task yet.",
                    "inspection", f.InspectionId, "tasks.create",
                    ctx.Has("tasks.create"), $"{caseHref}#inspection-{f.InspectionId}", null, f.Reason));
        if (shipments is not null)
            foreach (var s in shipments.Items.Where(s => s.Status == "Failed"))
                list.Add(new OpsBlocker("shipment-failed", "blocking",
                    $"Shipment {s.Number} failed.", "shipment", s.ShipmentId,
                    "cases.read", true, $"{caseHref}#case-shipments", s.Number));
        if (openReviews > 0)
            list.Add(new OpsBlocker("review-open", "attention",
                $"{openReviews} design review request(s) still open.",
                null, null, "cases.read", true, $"{caseHref}#case-reviews", null, null, openReviews));
        if (assets is not null && assets.Total == 0 && caseStatus == "Accepted")
            list.Add(new OpsBlocker("no-source-asset", "attention",
                "Accepted case has no linked source files yet.",
                null, null, "assets.upload",
                ctx.Has("assets.upload") && !writesBlocked, $"{caseHref}#case-files"));
        if (assets is not null && handoffs is not null && handoffs.Active == 0 && openTasks.Count > 0)
            list.Add(new OpsBlocker("production-without-handoff", "attention",
                "Production tasks are open but no active design handoff pins the input version.",
                null, null, "tasks.create",
                ctx.Has("tasks.create") && !writesBlocked, $"/org/{ctx.OrgId}/studio?caseId={caseId}"));
        if (assets is not null && handoffs is not null)
        {
            var handed = new HashSet<int>(handoffs.Items.Where(h => h.Status == "Active").Select(h => h.AssetVersion));
            if (handed.Count > 0 && assets.LatestVersion > handed.Max())
                list.Add(new OpsBlocker("newer-version", "attention",
                    $"A newer asset version (v{assets.LatestVersion}) exists beyond every active handoff.",
                    null, null, "tasks.create",
                    ctx.Has("tasks.create") && !writesBlocked, $"/org/{ctx.OrgId}/studio?caseId={caseId}", null, null, assets.LatestVersion));
        }
        if (tickets is not null && tickets.Open > 0)
            list.Add(new OpsBlocker("tickets-open", "attention",
                $"{tickets.Open} support ticket(s) open on this case.",
                null, null, "support.manage",
                ctx.Has("support.manage"), $"{caseHref}#case-desk", null, null, tickets.Open));
        return list;
    }

    private static List<OpsAction> BuildActions(MembershipContext ctx, Guid caseId,
        string caseStatus, OpsAssets? assets, IReadOnlyList<ProductionTask> openTasks,
        OpsQuality? quality, OpsHandoffs? handoffs, bool writesBlocked)
    {
        var list = new List<OpsAction>();
        var caseHref = $"/org/{ctx.OrgId}/cases/{caseId}";
        void Add(string key, string label, string perm, bool stateOk, string stateReason, string href, string? subject = null)
        {
            var allowed = ctx.Has(perm) && stateOk && !writesBlocked;
            var reason = !ctx.Has(perm) ? $"Requires {perm}."
                : writesBlocked ? "Organization is suspended; writes are blocked."
                : !stateOk ? stateReason : null;
            list.Add(new OpsAction(key, label, allowed, reason, perm, href, subject));
        }
        Add("submit", "Submit case", "cases.update", caseStatus == "Draft",
            "Only draft cases can be submitted.", caseHref);
        Add("decide", "Accept or reject", "orders.approve", caseStatus == "Submitted",
            "Only submitted cases await decision.", caseHref);
        Add("upload-asset", "Upload source file", "assets.upload",
            caseStatus is not ("Completed" or "Cancelled" or "Rejected"),
            "Case is terminal.", $"{caseHref}#case-files");
        Add("create-handoff", "Create design handoff", "tasks.create",
            caseStatus == "Accepted" && (assets?.Total ?? 0) > 0,
            "Requires an accepted case with at least one linked asset.",
            $"/org/{ctx.OrgId}/studio?caseId={caseId}");
        foreach (var t in openTasks.Take(5))
        {
            Add($"start-{t.TaskId}", $"Start '{t.Title}'", "tasks.update",
                t.Status == ProductionTaskStatus.Open,
                t.Status == ProductionTaskStatus.Open ? "Requires an assignee and satisfied dependencies."
                    : $"Task is {t.Status}.", $"{caseHref}#task-{t.TaskId}", t.Title);
            Add($"complete-{t.TaskId}", $"Complete '{t.Title}'", "tasks.update",
                t.Status is ProductionTaskStatus.Open or ProductionTaskStatus.InProgress
                    or ProductionTaskStatus.Blocked,
                $"Task is {t.Status}.", $"{caseHref}#task-{t.TaskId}", t.Title);
        }
        Add("record-inspection", "Record inspection", "quality.inspect",
            caseStatus == "Accepted", "Requires an accepted case.", $"{caseHref}#case-production");
        if (quality is not null)
            foreach (var f in quality.FailsWithoutRework.Take(3))
                Add($"rework-{f.InspectionId}", "Create rework task", "tasks.create",
                    true, string.Empty, $"{caseHref}#inspection-{f.InspectionId}");
        return list;
    }

    public async Task<Result<OperationsMetrics>> GetMetricsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var unavailable = new List<string>();
        IReadOnlyDictionary<string, int>? CasesByStatus = null;
        IReadOnlyDictionary<string, int>? TasksByStatus = null;
        int? reworkActive = null;
        IReadOnlyDictionary<string, int>? handoffsByStatus = null;
        int? pendingQc = null;
        IReadOnlyDictionary<string, int>? invoicesByStatus = null;

        if (ctx.Has("cases.read"))
        {
            var m = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in new[] { "Draft", "Submitted", "Accepted", "Completed", "Cancelled", "Rejected" })
            {
                var r = await cases.SearchAsync(ctx, null, s, null, null, true, "created", 1, 1, null, null, ct);
                if (r.IsFailure) { m.Clear(); break; }
                m[s] = r.Value.Total;
            }
            if (m.Count > 0) CasesByStatus = m; else unavailable.Add("cases");
        }
        else unavailable.Add("cases");

        if (ctx.Has("tasks.read"))
        {
            var m = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var ok = true;
            foreach (var s in new[] { "Open", "InProgress", "Blocked", "Completed", "Cancelled" })
            {
                var r = await tasks.SearchTasksAsync(ctx, null, null, s, null, false, null, null, 1, 1, ct);
                if (r.IsFailure) { ok = false; break; }
                m[s] = r.Value.Total;
            }
            if (ok)
            {
                TasksByStatus = m;
                var rw = 0;
                foreach (var s in new[] { "Open", "InProgress", "Blocked" })
                {
                    var r = await tasks.SearchTasksAsync(ctx, null, null, s, "Rework", false, null, null, 1, 1, ct);
                    if (r.IsFailure) { ok = false; break; }
                    rw += r.Value.Total;
                }
                if (ok) reworkActive = rw;
                var hb = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in new[] { "Active", "Superseded", "Cancelled" })
                    hb[s] = await handoffStore.CountByStatusAsync(ctx.OrgId, s, ct);
                handoffsByStatus = hb;
            }
            else unavailable.Add("tasks");
        }
        else unavailable.Add("tasks");

        if (ctx.Has("quality.read"))
        {
            var p = await tasks.PendingInspectionsAsync(ctx, 1, 1, ct);
            if (p.IsSuccess) pendingQc = p.Value.Total; else unavailable.Add("quality");
        }
        else unavailable.Add("quality");

        if (ctx.Has("finance.read"))
        {
            var m = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var ok = true;
            foreach (var s in new[] { "Draft", "Issued", "PartiallyPaid", "Paid", "Cancelled" })
            {
                var r = await finance.SearchAsync(ctx, null, null, s, 1, 1, ct);
                if (r.IsFailure) { ok = false; break; }
                m[s] = r.Value.Total;
            }
            if (ok) invoicesByStatus = m; else unavailable.Add("finance");
        }
        else unavailable.Add("finance");

        return Result<OperationsMetrics>.Ok(new OperationsMetrics(
            CasesByStatus, TasksByStatus, reworkActive, handoffsByStatus,
            pendingQc, invoicesByStatus, unavailable.Distinct().ToList()));
    }
}
