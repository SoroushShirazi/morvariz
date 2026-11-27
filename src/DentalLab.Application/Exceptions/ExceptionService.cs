// G05 (fazes 041-050): rule-based exception worklists over recorded data.
// No ML, no probabilities, no auto-actions: every group lists real records with
// a stated reason and a deep link. Categories are gated by the caller's own
// read permissions (a member without finance.read sees no finance group).

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;

namespace DentalLab.Application.Exceptions;

public sealed record ExceptionItem(
    string Title,
    string Detail,
    Guid? CaseId,
    Guid? ShipmentId,
    // Stable sentence key plus its values; clients render Detail from their own
    // locale dictionary and keep Detail only as a fallback for older clients.
    string? DetailCode = null,
    IReadOnlyDictionary<string, string>? DetailValues = null);

public sealed record ExceptionGroup(
    string Kind,
    int Total,
    IReadOnlyList<ExceptionItem> Items);

public sealed class ExceptionService(
    ICaseStore cases,
    IProductionTaskStore tasks,
    IQualityInspectionStore inspections,
    IInvoiceStore invoices,
    IInventoryItemStore items,
    IStockLocationStore locations,
    IStockMovementStore movements,
    IReservationStore reservations,
    IShipmentStore shipments,
    IDesignRevisionRequestStore reviews,
    DentalLab.Application.Feedback.FeedbackService feedbacks,
    IClock clock){
    private const int Cap = 20;

    public async Task<Result<IReadOnlyList<ExceptionGroup>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var groups = new List<ExceptionGroup>();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        if (ctx.Has("cases.read"))
        {
            // Overdue open cases (server date).
            var overdue = await cases.SearchAsync(ctx.OrgId, null, null, null, null,
                includeClosed: false, sort: "due", page: 1, pageSize: Cap,
                dueTo: today.AddDays(-1), ct: ct);
            groups.Add(new ExceptionGroup("overdue-cases", overdue.Total,
                overdue.Items.Select(c => Item(c.CaseNumber, $"due {c.DueDate}", c.CaseId, null,
                    "exceptions.detail.due", ("date", c.DueDate?.ToString("yyyy-MM-dd") ?? ""))).ToList()));

            // Submitted, awaiting a decision (oldest first, age stated, no threshold judgment).
            var submitted = await cases.SearchAsync(ctx.OrgId, null, "Submitted", null, null,
                includeClosed: false, sort: "due", page: 1, pageSize: Cap, ct: ct);
            groups.Add(new ExceptionGroup("awaiting-acceptance", submitted.Total,
                submitted.Items
                    .OrderBy(c => c.SubmittedAtUtc ?? c.CreatedAtUtc)
                    .Select(c =>
                    {
                        var since = c.SubmittedAtUtc ?? c.CreatedAtUtc;
                        var age = today.DayNumber - DateOnly.FromDateTime(since.UtcDateTime).DayNumber;
                        return new ExceptionItem(c.CaseNumber, $"waiting {age}d", c.CaseId, null,
                            "exceptions.detail.waiting",
                            new Dictionary<string, string> { ["days"] = age.ToString() });
                    }).ToList()));

            // Accepted but with no open production tasks (stalled intake-to-production).
            if (ctx.Has("tasks.read"))
            {
                var accepted = await cases.SearchAsync(ctx.OrgId, null, "Accepted", null, null,
                    includeClosed: false, sort: "due", page: 1, pageSize: 50, ct: ct);
                var stalled = new List<ExceptionItem>();
                foreach (var c in accepted.Items)
                {
                    if (await tasks.CountOpenAsync(ctx.OrgId, c.CaseId, ct) == 0)
                        stalled.Add(Item(c.CaseNumber, "no open tasks", c.CaseId, null,
                            "exceptions.detail.noOpenTasks"));
                    if (stalled.Count >= Cap) break;
                }
                groups.Add(new ExceptionGroup("stalled-production", stalled.Count, stalled));
            }
        }

        if (ctx.Has("quality.read"))
        {
            var fails = await inspections.ListRecentFailsAsync(ctx.OrgId, Cap, ct);
            var items = new List<ExceptionItem>();
            foreach (var f in fails)
            {
                var kase = await cases.GetAsync(f.CaseId, ct);
                if (kase is null || kase.OrgId != ctx.OrgId) continue;
                items.Add(f.Reason is { Length: > 0 }
                    ? new ExceptionItem(kase.CaseNumber, f.Reason, f.CaseId, null)
                    : Item(kase.CaseNumber, "failed inspection", f.CaseId, null,
                        "exceptions.detail.failedInspection"));
            }
            groups.Add(new ExceptionGroup("failed-qc", fails.Count, items));
        }

        if (ctx.Has("inventory.read"))
        {
            var itemRows = (await items.SearchAsync(ctx.OrgId, null, null, null, 1, 200, ct)).Items
                .Where(i => i.IsActive && i.ReorderThreshold.HasValue).ToList();
            var locationRows = await locations.ListAsync(ctx.OrgId, true, ct);
            var low = new List<ExceptionItem>();
            foreach (var item in itemRows)
            {
                foreach (var loc in locationRows)
                {
                    var onHand = await movements.OnHandAsync(ctx.OrgId, item.ItemId, loc.LocationId, ct);
                    var reserved = await reservations.ReservedTotalAsync(ctx.OrgId, item.ItemId, loc.LocationId, ct);
                    var blocked = loc.IsQuarantine ? onHand : await movements.IneligibleOnHandAsync(
                        ctx.OrgId, item.ItemId, loc.LocationId, today, item.RequiresExpiry, ct);
                    var available = Math.Max(0m, onHand - reserved - blocked);
                    if (available < item.ReorderThreshold!.Value)
                        low.Add(Item($"{item.Sku} · {item.Name}",
                            $"avail {available:0.####} {item.Unit} @ {loc.Name}", null, null,
                            "exceptions.detail.lowStock",
                            ("qty", available.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)),
                            ("unit", item.Unit), ("location", loc.Name)));
                    if (low.Count >= Cap) break;
                }
                if (low.Count >= Cap) break;
            }
            groups.Add(new ExceptionGroup("low-stock", low.Count, low));
        }

        if (ctx.Has("finance.read"))
        {
            var unpaid = new List<ExceptionItem>();
            foreach (var status in new[] { "Issued", "PartiallyPaid" })
            {
                var page = await invoices.SearchAsync(ctx.OrgId, null, null, status, 1, 50, ct);
                foreach (var inv in page.Items)
                {
                    if (inv.DueDate.HasValue && inv.DueDate.Value < today)
                        unpaid.Add(Item(inv.InvoiceNumber,
                            $"due {inv.DueDate.Value} · {inv.Total:0.##} {inv.Currency}", inv.CaseId, null,
                            "exceptions.detail.invoiceDue",
                            ("date", inv.DueDate.Value.ToString("yyyy-MM-dd")),
                            ("amount", inv.Total.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)),
                            ("currency", inv.Currency)));
                    if (unpaid.Count >= Cap) break;
                }
                if (unpaid.Count >= Cap) break;
            }
            groups.Add(new ExceptionGroup("unpaid-overdue", unpaid.Count, unpaid));
        }

        if (ctx.Has("shipping.read"))
        {
            var failed = await shipments.SearchAsync(ctx.OrgId, "Failed", null, null, 1, Cap, ct);
            var failedItems = failed.Items
                .Select(s => s.FailureReason is { Length: > 0 }
                    ? new ExceptionItem(s.ShipmentNumber, s.FailureReason, s.CaseId, s.ShipmentId)
                    : Item(s.ShipmentNumber, "failed delivery", s.CaseId, s.ShipmentId,
                        "exceptions.detail.failedDelivery"))
                .ToList();
            groups.Add(new ExceptionGroup("delivery-failed", failed.Total, failedItems));
            var outForDelivery = await shipments.SearchAsync(ctx.OrgId, "HandedOver", null, null, 1, Cap, ct);
            groups.Add(new ExceptionGroup("out-for-delivery", outForDelivery.Total,
                outForDelivery.Items.Select(s =>
                {
                    var age = today.DayNumber - DateOnly.FromDateTime(s.UpdatedAtUtc.UtcDateTime).DayNumber;
                    return Item(s.ShipmentNumber,
                        $"{s.Method} · {age}d out", s.CaseId, s.ShipmentId,
                        "exceptions.detail.outForDelivery",
                        ("method", s.Method?.ToString() ?? "none"), ("days", age.ToString()));
                }).ToList()));
        }

        // Scores of 2 or less flag a human follow-up (recovery stays human, G40).
        if (ctx.Has("cases.read"))
        {
            var unhappy = await feedbacks.RecentLowAsync(ctx.OrgId, 2, Cap, ct);
            groups.Add(new ExceptionGroup("unhappy-customers", unhappy.Count,
                unhappy.Select(u => u.Entry.Comment is { Length: > 0 }
                    ? new ExceptionItem($"★{u.Entry.Score} {u.CaseNumber}", u.Entry.Comment,
                        u.Entry.CaseId, u.Entry.ShipmentId)
                    : Item($"★{u.Entry.Score} {u.CaseNumber}", "no comment",
                        u.Entry.CaseId, u.Entry.ShipmentId, "exceptions.detail.noComment")).ToList()));

            // Open revision requests (G09-S3): version-anchored review text
            // awaiting a human resolve/reject — no thresholds, no SLA invented.
            var openReviews = await reviews.ListOpenAsync(ctx.OrgId, Cap, ct);
            var reviewItems = new List<ExceptionItem>();
            foreach (var r in openReviews)
            {
                var kase = await cases.GetAsync(r.CaseId, ct);
                if (kase is null || kase.OrgId != ctx.OrgId) continue;
                var snippet = r.Body.Length > 60 ? r.Body.Substring(0, 60) + "…" : r.Body;
                reviewItems.Add(new ExceptionItem($"{kase.CaseNumber} · v{r.AssetVersion}",
                    snippet, r.CaseId, null));
                if (reviewItems.Count >= Cap) break;
            }
            groups.Add(new ExceptionGroup("open-revision-requests", reviewItems.Count, reviewItems));
        }

        // G18 anomaly flags (folded into G05): rule-based threshold flags only.
        // Stated numbers, no probabilities, no ML, no auto-actions. Thresholds
        // (2x weekly use, >=3 reworks/7d, started >14d ago) are detection rules,
        // not business policy, and each detail states the measured figures.
        if (ctx.Has("inventory.read"))
        {
            var since30 = clock.UtcNow.AddDays(-30);
            var since7 = clock.UtcNow.AddDays(-7);
            var candidates = (await items.SearchAsync(ctx.OrgId, null, null, true, 1, 200, ct)).Items
                .Where(i => i.IsActive).ToList();
            var unusual = new List<ExceptionItem>();
            foreach (var item in candidates)
            {
                ct.ThrowIfCancellationRequested();
                var moves = await movements.ListSinceAsync(ctx.OrgId, item.ItemId, since30, 5000, ct);
                decimal baseline = 0m, recent = 0m;
                foreach (var m in moves)
                {
                    if (m.Type is not (StockMovementType.Consume or StockMovementType.Waste)) continue;
                    if (m.CreatedAtUtc >= since7) recent -= m.Quantity;
                    else baseline -= m.Quantity;
                }
                var dailyAvg = baseline / 23m;
                if (dailyAvg > 0 && recent > 2 * dailyAvg * 7)
                    unusual.Add(Item($"{item.Sku} · {item.Name}",
                        $"7d {recent:0.##} {item.Unit} vs avg {dailyAvg:0.##}/d", null, null,
                        "exceptions.detail.unusualConsumption",
                        ("recent", recent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)),
                        ("unit", item.Unit),
                        ("avg", dailyAvg.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))));
                if (unusual.Count >= Cap) break;
            }
            groups.Add(new ExceptionGroup("unusual-consumption", unusual.Count, unusual));
        }

        if (ctx.Has("quality.read"))
        {
            var reworks = await tasks.SearchAsync(ctx.OrgId, null, null, false, null, "Rework", overdueOnly: false, today: default, page: 1, pageSize: 200, ct: ct);
            var cutoff = clock.UtcNow.AddDays(-7);
            var fresh = reworks.Items.Where(t => t.CreatedAtUtc >= cutoff)
                .OrderByDescending(t => t.CreatedAtUtc).ToList();
            var spike = new List<ExceptionItem>();
            var spikeTotal = 0;
            if (fresh.Count >= 3)
            {
                spikeTotal = fresh.Count;
                foreach (var t in fresh.Take(Cap))
                {
                    var kase = await cases.GetAsync(t.CaseId, ct);
                    if (kase is null || kase.OrgId != ctx.OrgId) continue;
                    spike.Add(Item($"{kase.CaseNumber} · {t.Title}",
                        $"rework {fresh.Count} in 7d", t.CaseId, null,
                        "exceptions.detail.reworkSpike", ("count", fresh.Count.ToString())));
                }
            }
            groups.Add(new ExceptionGroup("rework-spike", spikeTotal, spike));
        }

        if (ctx.Has("tasks.read"))
        {
            var cutoffDay = today.AddDays(-14);
            var longRunning = new List<ExceptionItem>();
            foreach (var status in new[] { "InProgress", "Blocked" })
            {
                var page = await tasks.SearchAsync(ctx.OrgId, null, null, false, status, null, overdueOnly: false, today: default, page: 1, pageSize: 50, ct: ct);
                foreach (var t in page.Items.OrderBy(t => t.StartedAtUtc))
                {
                    if (t.StartedAtUtc is null) continue;
                    var startDay = DateOnly.FromDateTime(t.StartedAtUtc.Value.UtcDateTime);
                    if (startDay > cutoffDay) continue;
                    var kase = await cases.GetAsync(t.CaseId, ct);
                    if (kase is null || kase.OrgId != ctx.OrgId) continue;
                    var age = today.DayNumber - startDay.DayNumber;
                    var blocked = t.Status == Domain.Cases.ProductionTaskStatus.Blocked;
                    longRunning.Add(Item($"{kase.CaseNumber} · {t.Title}",
                        $"started {age}d ago · still {(blocked ? "blocked" : "in progress")}", t.CaseId, null,
                        blocked ? "exceptions.detail.longTaskBlocked" : "exceptions.detail.longTaskInProgress",
                        ("days", age.ToString())));
                    if (longRunning.Count >= Cap) break;
                }
                if (longRunning.Count >= Cap) break;
            }
            groups.Add(new ExceptionGroup("odd-durations", longRunning.Count, longRunning));
        }

        return Result<IReadOnlyList<ExceptionGroup>>.Ok(groups);
    }

    /// <summary>Builds an item whose detail is a stable sentence key, so the
    /// client renders it in the selected locale. The English detail stays as a
    /// fallback for clients that predate keyed localization.</summary>
    private static ExceptionItem Item(string title, string detail, Guid? caseId, Guid? shipmentId,
        string code, params (string Key, string Value)[] values) =>
        new(title, detail, caseId, shipmentId, code,
            values.Length == 0 ? null : values.ToDictionary(v => v.Key, v => v.Value));
}
