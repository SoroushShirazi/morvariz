// Module 08: CAPA reporting and analytics with explicit definitions and record
// drill-down ids. Metrics are computed from persisted CAPA facts only; no
// synthetic scores, completion percentages or fabricated benchmarks.

using DentalLab.Application.Capa.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Capa;

public sealed class CapaAnalyticsService(
    ICapaStore store,
    IAdvancedQualityStore qualityStore,
    IClock clock)
{
    private static readonly string[] ClosedStatuses = [CapaStatuses.Closed, CapaStatuses.Rejected, CapaStatuses.Cancelled];

    private static bool IsOpen(CapaRecord c) => !ClosedStatuses.Contains(c.Status);

    private static CapaCountRowView Row(string key, IEnumerable<Guid> ids, string? label = null)
        => new(key, label ?? key, ids.Count(), ids.Distinct().ToList());

    // Branch-scoped members see only CAPAs owned by their branch plus
    // organization-level CAPAs (no branch). Org-wide members (BranchId = null)
    // retain full organization visibility.
    private async Task<(List<CapaRecord> Capas, HashSet<Guid>? Allowed)> LoadScopedCapasAsync(
        MembershipContext ctx, CancellationToken ct)
    {
        var all = await store.ListAllCapasAsync(ctx.OrgId, ct);
        if (!ctx.BranchId.HasValue) return (all, null);
        var scoped = all.Where(c => !c.BranchId.HasValue || c.BranchId == ctx.BranchId).ToList();
        return (scoped, scoped.Select(c => c.CapaId).ToHashSet());
    }

    private static bool InScope(Guid capaId, HashSet<Guid>? allowed) =>
        allowed is null || allowed.Contains(capaId);

    public async Task<Result<CapaCommandCenterOverviewView>> GetOverviewAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.analytics")) return Result<CapaCommandCenterOverviewView>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var scoped = await LoadScopedCapasAsync(ctx, ct);
        var capas = scoped.Capas;
        var allowed = scoped.Allowed;
        var actions = (await store.ListAllActionsAsync(ctx.OrgId, ct)).Where(a => InScope(a.CapaId, allowed)).ToList();
        var rootCauses = (await store.ListAllRootCausesAsync(ctx.OrgId, ct)).Where(r => InScope(r.CapaId, allowed)).ToList();
        var containments = (await store.ListAllContainmentsAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var checks = (await store.ListAllEffectivenessChecksAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var open = capas.Where(IsOpen).ToList();
        var actionByCapa = actions.GroupBy(a => a.CapaId).ToDictionary(g => g.Key, g => g.ToList());
        var names = await store.GetMemberNamesAsync(ctx.OrgId, actions.Where(a => a.DueDate.HasValue && a.DueDate < today)
            .Select(a => a.OwnerMembershipId).Concat(capas.SelectMany(c => new[] { c.OwnerMembershipId ?? Guid.Empty, c.CreatedByMembershipId })).ToList(), ct);
        var cases = await store.GetCaseNumbersAsync(ctx.OrgId, capas.Where(c => c.CaseId.HasValue).Select(c => c.CaseId!.Value).ToList(), ct);
        var sources = await store.ListSourcesForCapasAsync(ctx.OrgId, capas.Select(c => c.CapaId).ToList(), ct);
        var sourceByCapa = sources.GroupBy(s => s.CapaId).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Relationship == CapaSourceRelationships.Primary ? 0 : 1).First());
        var overdueActions = actions.Where(a => a.DueDate.HasValue && a.DueDate < today
            && a.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)).ToList();
        var riskCandidates = open.Where(c => (c.CurrentRiskCategory ?? c.InitialRiskCategory) is CapaRiskCategories.Critical or CapaRiskCategories.High)
            .OrderByDescending(c => (c.CurrentRiskCategory ?? c.InitialRiskCategory) == CapaRiskCategories.Critical)
            .ThenByDescending(c => c.UpdatedAtUtc).Take(15).ToList();
        var criticalList = await ToListItemViewsAsync(ctx.OrgId, riskCandidates, names, cases, sourceByCapa, actionByCapa, today, ct);
        var closureCandidates = open.Where(c => c.Status == CapaStatuses.EffectivenessReview)
            .OrderByDescending(c => c.UpdatedAtUtc).Take(20).ToList();
        var closureList = await ToListItemViewsAsync(ctx.OrgId, closureCandidates, names, cases, sourceByCapa, actionByCapa, today, ct);
        var overdueViews = overdueActions.OrderBy(a => a.DueDate).Take(25).Select(a =>
            ToMinimalActionView(a, capas.FirstOrDefault(c => c.CapaId == a.CapaId), names, [], null)).ToList();
        return Result<CapaCommandCenterOverviewView>.Ok(new CapaCommandCenterOverviewView(
            now, open.Count,
            open.Count(c => c.Status is CapaStatuses.UnderInvestigation or CapaStatuses.RootCauseReview),
            containments.Count(c => CapaContainmentStatuses.IsOpen(c.Status)),
            rootCauses.Count(r => r.Status == CapaRootCauseStatuses.UnderReview),
            actions.Count(a => a.Status is CapaActionStatuses.Submitted or CapaActionStatuses.UnderReview),
            actions.Count(a => a.Status is CapaActionStatuses.InProgress or CapaActionStatuses.Overdue or CapaActionStatuses.Blocked),
            overdueActions.Count,
            checks.Count(c => c.Status is "Draft" or "Submitted"),
            open.Count(c => c.Status == CapaStatuses.EffectivenessReview),
            open.Count(c => c.Status == CapaStatuses.Reopened),
            open.Count(c => (c.CurrentRiskCategory ?? c.InitialRiskCategory) == CapaRiskCategories.High),
            open.Count(c => (c.CurrentRiskCategory ?? c.InitialRiskCategory) == CapaRiskCategories.Critical),
            criticalList, overdueViews, closureList,
            [
                "All counts are computed live from persisted CAPA records; no fake completion percentages are shown.",
                "Overdue actions: due date before today's UTC date and status not Completed/Cancelled/Rejected.",
                "Containment pending: status Proposed, PendingApproval, Approved or InProgress.",
                "High/Critical risk uses current risk category, falling back to initial approved risk.",
                "Reopened CAPAs count currently-Reopened lifecycle status (reopen history is separate).",
                "Effectiveness checks pending: Draft or Submitted awaiting verification/review."
            ]));
    }

    public async Task<Result<CapaAnalyticsOverviewView>> GetAnalyticsAsync(
        MembershipContext ctx, DateTimeOffset? fromUtc = null, DateTimeOffset? toUtc = null, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.analytics")) return Result<CapaAnalyticsOverviewView>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var to = toUtc ?? now;
        var from = fromUtc ?? to.AddDays(-30);
        if (from > to) return Result<CapaAnalyticsOverviewView>.Fail(Errors.Validation("Analytics start must not be after end."));
        if (to - from > TimeSpan.FromDays(1095)) return Result<CapaAnalyticsOverviewView>.Fail(Errors.Validation("Analytics window is limited to 1095 days."));
        var scoped = await LoadScopedCapasAsync(ctx, ct);
        var capas = scoped.Capas;
        var allowed = scoped.Allowed;
        var investigations = (await store.ListAllInvestigationsAsync(ctx.OrgId, ct)).Where(i => InScope(i.CapaId, allowed)).ToList();
        var rootCauses = (await store.ListAllRootCausesAsync(ctx.OrgId, ct)).Where(r => InScope(r.CapaId, allowed)).ToList();
        var containments = (await store.ListAllContainmentsAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var actions = (await store.ListAllActionsAsync(ctx.OrgId, ct)).Where(a => InScope(a.CapaId, allowed)).ToList();
        var checks = (await store.ListAllEffectivenessChecksAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var reopenings = (await store.ListAllReopeningsAsync(ctx.OrgId, ct)).Where(r => InScope(r.CapaId, allowed)).ToList();
        var recurrences = (await store.ListAllRecurrencesAsync(ctx.OrgId, ct)).Where(r => InScope(r.CapaId, allowed)).ToList();
        var createdIn = capas.Where(c => c.CreatedAtUtc >= from && c.CreatedAtUtc <= to).ToList();
        var closedIn = capas.Where(c => c.ClosedAtUtc >= from && c.ClosedAtUtc <= to).ToList();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var openCapas = capas.Where(IsOpen).ToList();
        var overdueCapas = openCapas.Where(c => c.TargetCompletionDate.HasValue && c.TargetCompletionDate < today).ToList();
        var metrics = new List<CapaMetricView>
        {
            new("total-capas", "analytics.capa.totalCapas", createdIn.Count, "capas",
                "count(CAPA records with CreatedAtUtc in selected window)", "selected-window"),
            new("closed-capas", "analytics.capa.closedCapas", closedIn.Count, "capas",
                "count(CAPA records with ClosedAtUtc in selected window; status Closed)", "selected-window"),
            new("open-capas", "analytics.capa.openCapas", createdIn.Count(IsOpen), "capas",
                "count(CAPA records created in selected window whose status is not Closed/Rejected/Cancelled)", "selected-window"),
            new("overdue-capas", "analytics.capa.overdueCapas", overdueCapas.Count, "capas",
                "count(current open CAPAs with TargetCompletionDate before today)", "current-open"),
            new("reopened-capas", "analytics.capa.reopenedCapas", reopenings.Count(r => r.ReopenedAtUtc >= from && r.ReopenedAtUtc <= to), "reopenings",
                "count(CAPA reopening records with ReopenedAtUtc in selected window)", "selected-window"),
            new("average-investigation-duration-days", "analytics.capa.avgInvestigationDays",
                Average(investigations.Where(i => i.Status == CapaInvestigationStatuses.Concluded && i.ApprovedAtUtc >= from && i.ApprovedAtUtc <= to)
                    .Select(i => (i.ApprovedAtUtc!.Value - i.CreatedAtUtc).TotalDays)), "days",
                "average ApprovedAtUtc - CreatedAtUtc for concluded investigations approved in selected window", "selected-window"),
            new("average-time-to-containment-hours", "analytics.capa.avgContainmentHours",
                Average(containments.Where(c => c.CompletedAtUtc >= from && c.CompletedAtUtc <= to)
                    .Select(c => (c.CompletedAtUtc!.Value - c.CreatedAtUtc).TotalHours)), "hours",
                "average CompletedAtUtc - CreatedAtUtc for containment actions completed in selected window", "selected-window"),
            new("average-time-to-root-cause-approval-days", "analytics.capa.avgRootCauseDays",
                Average(rootCauses.Where(r => r.Status == CapaRootCauseStatuses.Verified && r.ValidatedAtUtc >= from && r.ValidatedAtUtc <= to)
                    .Select(r => (r.ValidatedAtUtc!.Value - r.ProposedAtUtc).TotalDays)), "days",
                "average ValidatedAtUtc - ProposedAtUtc for verified root causes validated in selected window", "selected-window"),
            new("average-action-implementation-days", "analytics.capa.avgActionDays",
                Average(actions.Where(a => a.CompletedAtUtc >= from && a.CompletedAtUtc <= to)
                    .Select(a => (a.CompletedAtUtc!.Value - (a.ActualStartAtUtc ?? a.CreatedAtUtc)).TotalDays)), "days",
                "average CompletedAtUtc - (ActualStartAtUtc or CreatedAtUtc when no start is recorded) for actions completed in selected window", "selected-window"),
            new("average-effectiveness-verification-hours", "analytics.capa.avgEffectivenessHours",
                Average(checks.Where(c => c.ReviewedAtUtc >= from && c.ReviewedAtUtc <= to)
                    .Select(c => (c.ReviewedAtUtc!.Value - (c.SubmittedAtUtc ?? c.CreatedAtUtc)).TotalHours)), "hours",
                "average ReviewedAtUtc - SubmittedAtUtc for effectiveness checks reviewed in selected window", "selected-window"),
            new("confirmed-recurrences", "analytics.capa.confirmedRecurrences",
                recurrences.Count(r => r.State == CapaRelatedIncidentStates.ConfirmedRecurrence && r.ReviewedAtUtc >= from && r.ReviewedAtUtc <= to), "relationships",
                "count(related-incident reviews confirmed as ConfirmedRecurrence in selected window)", "selected-window"),
        };
        var byStatus = createdIn.GroupBy(c => c.Status).OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(c => c.CapaId))).ToList();
        var byRisk = createdIn.GroupBy(c => c.CurrentRiskCategory ?? c.InitialRiskCategory ?? "Unassessed").OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(c => c.CapaId))).ToList();
        var byClass = createdIn.GroupBy(c => c.ClassificationCode).OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(c => c.CapaId))).ToList();
        return Result<CapaAnalyticsOverviewView>.Ok(new CapaAnalyticsOverviewView(from, to, now, metrics, byStatus, byRisk, byClass,
        [
            "Analytics range applies to CreatedAtUtc/ClosedAtUtc/ApprovedAtUtc/ReviewedAtUtc fields stated in each metric definition.",
            "Averages ignore records lacking the event timestamp; zero rows produce 0, not an invented benchmark.",
            "Status/risk/classification rows group CAPA records created within the selected window using current stored facts."
        ]));
    }

    public async Task<Result<CapaRootCauseAnalyticsView>> GetRootCauseAnalyticsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.analytics")) return Result<CapaRootCauseAnalyticsView>.Fail(Errors.Forbidden());
        var allowed = (await LoadScopedCapasAsync(ctx, ct)).Allowed;
        var roots = (await store.ListAllRootCausesAsync(ctx.OrgId, ct)).Where(r => InScope(r.CapaId, allowed)).ToList();
        var factors = (await store.ListAllContributingFactorsAsync(ctx.OrgId, ct)).Where(f => InScope(f.CapaId, allowed)).ToList();
        var investigations = (await store.ListAllInvestigationsAsync(ctx.OrgId, ct)).Where(i => InScope(i.CapaId, allowed)).ToList();
        var verified = roots.Where(r => r.Status == CapaRootCauseStatuses.Verified)
            .GroupBy(r => r.Category).OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(r => r.RootCauseId))).ToList();
        var proposed = roots.Where(r => r.Status != CapaRootCauseStatuses.Verified)
            .GroupBy(r => $"{r.Category}:{r.Status}").OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(r => r.RootCauseId), $"{g.Key} ({g.Count()})")).ToList();
        var factorRows = factors.GroupBy(f => $"{f.Category}:{f.Status}").OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(f => f.FactorId), g.Key)).ToList();
        var inconclusive = investigations.Where(i => i.Status == CapaInvestigationStatuses.Inconclusive)
            .GroupBy(i => "Inconclusive").Select(g => Row("Inconclusive", g.Select(i => i.InvestigationId), "Inconclusive investigations")).ToList();
        return Result<CapaRootCauseAnalyticsView>.Ok(new CapaRootCauseAnalyticsView(clock.UtcNow,
            verified, proposed, factorRows, inconclusive,
            [
                "Confirmed root cause analytics include only causes with status Verified.",
                "Proposed, under-review, supported, inconclusive, rejected and superseded causes are reported separately.",
                "Contributing factors include their stored review status and are never merged into verified root causes."
            ]));
    }

    public async Task<Result<CapaActionAnalyticsView>> GetActionAnalyticsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.analytics")) return Result<CapaActionAnalyticsView>.Fail(Errors.Forbidden());
        var allowed = (await LoadScopedCapasAsync(ctx, ct)).Allowed;
        var actions = (await store.ListAllActionsAsync(ctx.OrgId, ct)).Where(a => InScope(a.CapaId, allowed)).ToList();
        var checks = (await store.ListAllEffectivenessChecksAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var actionIds = actions.Select(a => a.ActionId).ToHashSet();
        var extensions = (await store.ListAllDeadlineExtensionsAsync(ctx.OrgId, ct)).Where(e => actionIds.Contains(e.ActionId)).ToList();
        var byTypeCategory = actions.GroupBy(a => $"{a.Type}:{a.Category}").OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(a => a.ActionId))).ToList();
        var byStatus = actions.GroupBy(a => a.Status).OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(a => a.ActionId))).ToList();
        var latestByCapa = checks.Where(c => c.ReviewedAtUtc.HasValue).GroupBy(c => c.CapaId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.ReviewedAtUtc).First());
        var effectiveCapaIds = latestByCapa.Where(kv => kv.Value.Result == CapaEffectivenessResults.Effective).Select(kv => kv.Key).ToHashSet();
        var failedCapaIds = latestByCapa.Where(kv => kv.Value.Result != CapaEffectivenessResults.Effective).Select(kv => kv.Key).ToHashSet();
        var effectiveActions = actions.Where(a => effectiveCapaIds.Contains(a.CapaId) && a.Status == CapaActionStatuses.Completed).ToList();
        var effectiveRows = effectiveActions.GroupBy(a => a.Type).OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(a => a.ActionId), $"{g.Key} actions in CAPAs with latest Effective check")).ToList();
        var failedActions = actions.Where(a => failedCapaIds.Contains(a.CapaId) && a.Status is not (CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)).ToList();
        var failedRows = failedActions.GroupBy(a => $"{a.Type}:{a.Status}").OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(a => a.ActionId), $"{g.Key} in CAPAs with latest non-effective check")).ToList();
        var repeated = extensions.Where(e => e.Status == CapaDeadlineExtensionStatuses.Approved)
            .GroupBy(e => e.ActionId).Where(g => g.Count() >= 2).ToList();
        var repeatedRows = repeated.Select(g =>
        {
            var action = actions.FirstOrDefault(a => a.ActionId == g.Key);
            return Row(g.Key.ToString(), g.Select(e => e.ActionId), action?.Title ?? g.Key.ToString());
        }).ToList();
        var reopenedRows = actions.Where(a => a.Status == CapaActionStatuses.Reopened).Select(a =>
            new CapaCountRowView(a.ActionId.ToString(), a.Title, 1, [a.ActionId])).ToList();
        return Result<CapaActionAnalyticsView>.Ok(new CapaActionAnalyticsView(clock.UtcNow,
            byTypeCategory, byStatus, effectiveRows, failedRows, repeatedRows, reopenedRows,
            [
                "Effective actions are completed Corrective/Preventive actions whose CAPA's latest reviewed effectiveness check is Effective; task completion alone is not effectiveness.",
                "Failed effectiveness actions are current non-cancelled actions in CAPAs whose latest reviewed check is not Effective.",
                "Repeatedly extended actions have two or more Approved deadline extension records.",
                "Reopened actions currently carry status Reopened after a failed effectiveness result."
            ]));
    }

    public async Task<Result<CapaEffectivenessAnalyticsView>> GetEffectivenessAnalyticsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.analytics")) return Result<CapaEffectivenessAnalyticsView>.Fail(Errors.Forbidden());
        var allowed = (await LoadScopedCapasAsync(ctx, ct)).Allowed;
        var checks = (await store.ListAllEffectivenessChecksAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var actions = (await store.ListAllActionsAsync(ctx.OrgId, ct)).Where(a => InScope(a.CapaId, allowed)).ToList();
        var reviewed = checks.Where(c => c.ReviewedAtUtc.HasValue).ToList();
        var metrics = new List<CapaMetricView>
        {
            new("total-checks", "analytics.effectiveness.totalChecks", checks.Count, "checks", "count(all persisted effectiveness checks)", "all-records"),
            new("reviewed-checks", "analytics.effectiveness.reviewedChecks", reviewed.Count, "checks", "count(checks with ReviewedAtUtc)", "all-records"),
            new("pending-review", "analytics.effectiveness.pendingReview", checks.Count(c => c.Status == "Submitted"), "checks", "count(submitted checks without review)", "current"),
            new("effective-checks", "analytics.effectiveness.effective", reviewed.Count(c => c.Result == CapaEffectivenessResults.Effective), "checks", "count(reviewed checks with final result Effective)", "all-records"),
            new("failed-checks", "analytics.effectiveness.failed", reviewed.Count(c => c.Result != CapaEffectivenessResults.Effective), "checks", "count(reviewed checks with final result other than Effective)", "all-records"),
            new("average-review-hours", "analytics.effectiveness.avgReviewHours",
                Average(reviewed.Where(c => c.SubmittedAtUtc.HasValue).Select(c => (c.ReviewedAtUtc!.Value - c.SubmittedAtUtc!.Value).TotalHours)), "hours",
                "average ReviewedAtUtc - SubmittedAtUtc for reviewed checks", "all-records")
        };
        var byResult = reviewed.GroupBy(c => c.Result).OrderBy(g => g.Key)
            .Select(g => Row(g.Key, g.Select(c => c.CheckId))).ToList();
        var actionTypesByCapa = actions.Where(a => a.Status is not (CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected))
            .GroupBy(a => a.CapaId).ToDictionary(g => g.Key, g => g.Select(a => a.Type).Distinct().ToList());
        var byResultType = new List<CapaCountRowView>();
        foreach (var check in reviewed)
        {
            var types = actionTypesByCapa.TryGetValue(check.CapaId, out var found) && found.Count > 0 ? found : ["NoAction"];
            foreach (var type in types)
            {
                var key = $"{check.Result}:{type}";
                var existing = byResultType.FirstOrDefault(r => r.Key == key);
                var ids = (existing?.DrilldownIds ?? []).Append(check.CheckId).Distinct().ToList();
                if (existing is not null) byResultType.Remove(existing);
                byResultType.Add(new CapaCountRowView(key, key, ids.Count, ids));
            }
        }
        return Result<CapaEffectivenessAnalyticsView>.Ok(new CapaEffectivenessAnalyticsView(clock.UtcNow, metrics, byResult,
            byResultType.OrderBy(r => r.Key).ToList(),
            [
                "Only reviewed checks count as effectiveness outcomes; submitted checks remain pending independent review.",
                "By-result-and-action-type counts a check once for each distinct action type in its CAPA; a single check may appear under multiple action types.",
                "Effective results require server calculation meeting all configured criteria, sufficient sample, observation coverage and evidence rules."
            ]));
    }

    public async Task<Result<CapaRecurrenceAnalyticsView>> GetRecurrenceAnalyticsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.analytics")) return Result<CapaRecurrenceAnalyticsView>.Fail(Errors.Forbidden());
        var allowed = (await LoadScopedCapasAsync(ctx, ct)).Allowed;
        var rows = (await store.ListAllRecurrencesAsync(ctx.OrgId, ct)).Where(r => InScope(r.CapaId, allowed)).ToList();
        var monitors = (await store.ListAllRecurrenceMonitorsAsync(ctx.OrgId, ct)).Where(m => InScope(m.CapaId, allowed)).ToList();
        var byState = rows.GroupBy(r => r.State).OrderBy(g => g.Key).Select(g => Row(g.Key, g.Select(r => r.RelationId))).ToList();
        var bySource = rows.GroupBy(r => r.SourceType).OrderBy(g => g.Key).Select(g => Row(g.Key, g.Select(r => r.RelationId))).ToList();
        var confirmed = rows.Where(r => r.State is CapaRelatedIncidentStates.ConfirmedRecurrence or CapaRelatedIncidentStates.ConfirmedSharedRootCause)
            .OrderByDescending(r => r.ReviewedAtUtc).ToList();
        var names = await store.GetMemberNamesAsync(ctx.OrgId, confirmed.Where(r => r.ReviewedByMembershipId.HasValue)
            .Select(r => r.ReviewedByMembershipId!.Value).ToList(), ct);
        var confirmedViews = confirmed.Select(r => new CapaRelatedIncidentView(
            r.RelationId, r.CapaId, r.SourceType, r.SourceId, r.SourceReference, r.SourceTitle, r.State,
            CapaSupport.ParseStringList(r.MatchedDimensionsJson), r.Rationale, r.ReviewedByMembershipId,
            r.ReviewedByMembershipId.HasValue ? names.GetValueOrDefault(r.ReviewedByMembershipId.Value) : null,
            r.ReviewedAtUtc, r.CreatedAtUtc)).ToList();
        return Result<CapaRecurrenceAnalyticsView>.Ok(new CapaRecurrenceAnalyticsView(clock.UtcNow,
            byState, bySource,
            rows.Count(r => r.State == CapaRelatedIncidentStates.ConfirmedRecurrence),
            rows.Count(r => r.State == CapaRelatedIncidentStates.ConfirmedSharedRootCause),
            monitors.Count(m => m.Status == CapaRecurrenceMonitorStatuses.Active),
            confirmedViews,
            [
                "Suggested, ConfirmedRelated, ConfirmedRecurrence, ConfirmedSharedRootCause and Rejected are separate states; suggestions never automatically become recurrence.",
                "Only investigator-reviewed rows count as confirmed recurrence or shared root cause.",
                "Active recurrence monitors are counted from persisted monitoring records."
            ]));
    }

    public async Task<Result<CapaDurationAnalyticsView>> GetDurationAnalyticsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.analytics")) return Result<CapaDurationAnalyticsView>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var allowed = (await LoadScopedCapasAsync(ctx, ct)).Allowed;
        var investigations = (await store.ListAllInvestigationsAsync(ctx.OrgId, ct)).Where(i => InScope(i.CapaId, allowed)).ToList();
        var rootCauses = (await store.ListAllRootCausesAsync(ctx.OrgId, ct)).Where(r => InScope(r.CapaId, allowed)).ToList();
        var containments = (await store.ListAllContainmentsAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var actions = (await store.ListAllActionsAsync(ctx.OrgId, ct)).Where(a => InScope(a.CapaId, allowed)).ToList();
        var checks = (await store.ListAllEffectivenessChecksAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var closures = (await store.ListAllClosureDecisionsAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var histories = (await store.ListAllStatusHistoriesAsync(ctx.OrgId, ct)).Where(h => InScope(h.CapaId, allowed)).ToList();
        var actionIds = actions.Select(a => a.ActionId).ToHashSet();
        var extensions = (await store.ListAllDeadlineExtensionsAsync(ctx.OrgId, ct)).Where(e => actionIds.Contains(e.ActionId)).ToList();
        var metrics = new List<CapaMetricView>
        {
            new("avg-investigation-days", "analytics.duration.investigation",
                Average(investigations.Where(i => i.ApprovedAtUtc.HasValue).Select(i => (i.ApprovedAtUtc!.Value - i.CreatedAtUtc).TotalDays)), "days",
                "average ApprovedAtUtc - CreatedAtUtc for concluded/approved investigations", "all-records"),
            new("avg-root-cause-days", "analytics.duration.rootCause",
                Average(rootCauses.Where(r => r.ValidatedAtUtc.HasValue && r.Status == CapaRootCauseStatuses.Verified)
                    .Select(r => (r.ValidatedAtUtc!.Value - r.ProposedAtUtc).TotalDays)), "days",
                "average ValidatedAtUtc - ProposedAtUtc for verified root causes", "all-records"),
            new("avg-containment-hours", "analytics.duration.containment",
                Average(containments.Where(c => c.CompletedAtUtc.HasValue).Select(c => (c.CompletedAtUtc!.Value - c.CreatedAtUtc).TotalHours)), "hours",
                "average CompletedAtUtc - CreatedAtUtc for completed containment actions", "all-records"),
            new("avg-action-days", "analytics.duration.action",
                Average(actions.Where(a => a.CompletedAtUtc.HasValue).Select(a => (a.CompletedAtUtc!.Value - (a.ActualStartAtUtc ?? a.CreatedAtUtc)).TotalDays)), "days",
                "average CompletedAtUtc - (ActualStartAtUtc or CreatedAtUtc) for completed actions", "all-records"),
            new("avg-effectiveness-review-hours", "analytics.duration.effectiveness",
                Average(checks.Where(c => c.ReviewedAtUtc.HasValue && c.SubmittedAtUtc.HasValue)
                    .Select(c => (c.ReviewedAtUtc!.Value - c.SubmittedAtUtc!.Value).TotalHours)), "hours",
                "average ReviewedAtUtc - SubmittedAtUtc for reviewed effectiveness checks", "all-records"),
            new("avg-closure-review-hours", "analytics.duration.closure",
                Average(closures.Where(c => c.Decision == CapaClosureDecisionTypes.Approved && c.ReviewedAtUtc.HasValue)
                    .Select(c => (c.ReviewedAtUtc!.Value - c.RequestedAtUtc).TotalHours)), "hours",
                "average ReviewedAtUtc - RequestedAtUtc for approved closure decisions", "all-records")
        };
        var durationsByStatus = new Dictionary<string, (List<double> Hours, HashSet<Guid> Capas)>(StringComparer.Ordinal);
        foreach (var group in histories.GroupBy(h => h.CapaId))
        {
            var ordered = group.OrderBy(h => h.OccurredAtUtc).ThenBy(h => h.HistoryId).ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                var status = ordered[i].ToStatus;
                var next = i + 1 < ordered.Count ? ordered[i + 1].OccurredAtUtc : (ClosedStatuses.Contains(status) ? (DateTimeOffset?)null : now);
                if (!next.HasValue) continue;
                var hours = Math.Max(0, (next.Value - ordered[i].OccurredAtUtc).TotalHours);
                if (!durationsByStatus.TryGetValue(status, out var bucket))
                {
                    bucket = ([], []);
                    durationsByStatus[status] = bucket;
                }
                bucket.Hours.Add(hours); bucket.Capas.Add(group.Key);
            }
        }
        var timeInStatus = durationsByStatus.Select(kv => new CapaDurationRowView(
            kv.Key, Math.Round(kv.Value.Hours.Average(), 2), kv.Value.Hours.Count, kv.Value.Capas.ToList()))
            .OrderByDescending(r => r.AverageHours).ToList();
        var extensionRows = extensions.GroupBy(e => e.Reason).OrderByDescending(g => g.Count()).Take(50)
            .Select(g => Row(g.Key, g.Select(e => e.ActionId), g.Key)).ToList();
        return Result<CapaDurationAnalyticsView>.Ok(new CapaDurationAnalyticsView(now, metrics, timeInStatus, extensionRows,
        [
            "Durations use persisted timestamps; records missing start/end fields are excluded from that average.",
            "Time-in-status intervals are computed from consecutive status-history transitions; currently open final states run to generated time.",
            "Extension reasons list persisted deadline extension request reasons with action ids (max 50 groups)."
        ]));
    }

    public async Task<Result<CapaOverdueAnalyticsView>> GetOverdueAnalyticsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("capa.analytics")) return Result<CapaOverdueAnalyticsView>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var scoped = await LoadScopedCapasAsync(ctx, ct);
        var capas = scoped.Capas;
        var allowed = scoped.Allowed;
        var actions = (await store.ListAllActionsAsync(ctx.OrgId, ct)).Where(a => InScope(a.CapaId, allowed)).ToList();
        var containments = (await store.ListAllContainmentsAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var checks = (await store.ListAllEffectivenessChecksAsync(ctx.OrgId, ct)).Where(c => InScope(c.CapaId, allowed)).ToList();
        var sources = await store.ListSourcesForCapasAsync(ctx.OrgId, capas.Select(c => c.CapaId).ToList(), ct);
        var sourceByCapa = sources.GroupBy(s => s.CapaId).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Relationship == CapaSourceRelationships.Primary ? 0 : 1).First());
        var actionByCapa = actions.GroupBy(a => a.CapaId).ToDictionary(g => g.Key, g => g.ToList());
        var names = await store.GetMemberNamesAsync(ctx.OrgId, actions.Select(a => a.OwnerMembershipId)
            .Concat(containments.SelectMany(c => new[] { c.OwnerMembershipId, c.CreatedByMembershipId }))
            .Concat(checks.Select(c => c.SubmittedByMembershipId))
            .Concat(capas.SelectMany(c => new[] { c.OwnerMembershipId ?? Guid.Empty, c.CreatedByMembershipId })).ToList(), ct);
        var cases = await store.GetCaseNumbersAsync(ctx.OrgId, capas.Where(c => c.CaseId.HasValue).Select(c => c.CaseId!.Value).ToList(), ct);
        var overdueActions = actions.Where(a => a.DueDate.HasValue && a.DueDate < today
            && a.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected)).ToList();
        var actionViews = overdueActions.OrderBy(a => a.DueDate).Select(a =>
            ToMinimalActionView(a, capas.FirstOrDefault(c => c.CapaId == a.CapaId), names, [], null)).ToList();
        var overdueContainments = containments.Where(c => c.Status is not (CapaContainmentStatuses.Completed or CapaContainmentStatuses.Released
                or CapaContainmentStatuses.Rejected or CapaContainmentStatuses.Superseded)
            && ((c.TargetCompletionDate.HasValue && c.TargetCompletionDate < today) || (c.NextReviewDate.HasValue && c.NextReviewDate < today))).ToList();
        var containmentViews = new List<CapaContainmentView>();
        foreach (var c in overdueContainments)
        {
            string? holdStatus = null;
            if (c.LinkedQualityHoldId.HasValue)
            {
                var hold = await qualityStore.GetHoldAsync(ctx.OrgId, c.LinkedQualityHoldId.Value, ct);
                holdStatus = hold?.Status.ToString();
            }
            containmentViews.Add(new CapaContainmentView(c.ContainmentId, c.CapaId, c.Reference, c.Description,
                c.TargetScope, CapaSupport.ParseStringList(c.AffectedRecordIdsJson), c.OwnerMembershipId,
                names.GetValueOrDefault(c.OwnerMembershipId), c.Priority, c.Status, c.RequiredApproval,
                c.IntegrationType, c.CaseId, c.IntegrationTargetId, c.LinkedQualityHoldId, holdStatus,
                CapaSupport.ParseGuidList(c.EvidenceIdsJson), c.TargetCompletionDate, c.CompletedAtUtc,
                c.CompletedByMembershipId, c.CompletionNote, c.ReviewDate, c.NextReviewDate,
                c.LastReviewedAtUtc, c.LastReviewNote, c.ReleaseReason, c.ReleasedByMembershipId,
                c.ReleasedAtUtc, c.CreatedByMembershipId, c.CreatedAtUtc, c.UpdatedAtUtc,
                RowVersionCodec.ToToken(c.RowVersion) ?? string.Empty));
        }
        var overdueCapas = capas.Where(c => IsOpen(c) && c.TargetCompletionDate.HasValue && c.TargetCompletionDate < today).ToList();
        var capaViews = await ToListItemViewsAsync(ctx.OrgId, overdueCapas, names, cases, sourceByCapa, actionByCapa, today, ct);
        var pendingChecks = checks.Where(c => c.Status is "Draft" or "Submitted").Select(c => new CapaEffectivenessCheckView(
            c.CheckId, c.CapaId, c.PlanId, c.PeriodStart, c.PeriodEnd,
            CapaSupport.Deserialize<List<CapaMeasurementInput>>(c.MeasurementsJson) ?? [],
            c.DataSources, c.SampleSize, CapaSupport.ParseGuidList(c.EvidenceIdsJson), c.EvaluationJson,
            c.ComputedResult, c.Result, c.Status, c.SubmittedByMembershipId, c.SubmittedAtUtc,
            c.ReviewerMembershipId, c.ReviewerMembershipId.HasValue ? names.GetValueOrDefault(c.ReviewerMembershipId.Value) : null,
            c.ReviewedAtUtc, c.ReviewNote, c.CreatedByMembershipId, c.CreatedAtUtc, c.UpdatedAtUtc,
            RowVersionCodec.ToToken(c.RowVersion) ?? string.Empty)).ToList();
        return Result<CapaOverdueAnalyticsView>.Ok(new CapaOverdueAnalyticsView(now, actionViews, containmentViews,
            capaViews, pendingChecks,
            [
                "Overdue actions: due date before today's UTC date and status not Completed/Cancelled/Rejected.",
                "Overdue containments: not Completed/Released/Rejected/Superseded and target date or next review date before today.",
                "Overdue CAPAs: open CAPA target completion date before today.",
                "Pending effectiveness checks include Draft and Submitted checks; each links to its CAPA record."
            ]));
    }

    private static decimal Average(IEnumerable<double> values)
    {
        var list = values.Where(v => !double.IsNaN(v) && !double.IsInfinity(v)).ToList();
        return list.Count == 0 ? 0m : (decimal)Math.Round(list.Average(), 2);
    }

    private async Task<IReadOnlyList<CapaListItemView>> ToListItemViewsAsync(
        Guid orgId, IReadOnlyList<CapaRecord> rows, IReadOnlyDictionary<Guid, string> names,
        IReadOnlyDictionary<Guid, string> cases, IReadOnlyDictionary<Guid, CapaSourceReference> sourceByCapa,
        IReadOnlyDictionary<Guid, List<CapaAction>> actionByCapa, DateOnly today, CancellationToken ct)
    {
        var classifications = await store.ListClassificationsAsync(orgId, false, ct);
        var classNames = classifications.ToDictionary(c => c.ClassificationId, c => c.Name);
        return rows.Select(r =>
        {
            var source = sourceByCapa.GetValueOrDefault(r.CapaId);
            var actions = actionByCapa.GetValueOrDefault(r.CapaId) ?? [];
            var openActions = actions.Count(a => a.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected));
            var overdue = actions.Count(a => a.DueDate.HasValue && a.DueDate < today
                && a.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected));
            var isOverdue = r.TargetCompletionDate.HasValue && r.TargetCompletionDate < today && IsOpen(r);
            return new CapaListItemView(r.CapaId, r.Reference, r.Title, r.CaseId,
                r.CaseId.HasValue ? cases.GetValueOrDefault(r.CaseId.Value) : null, r.ClassificationCode,
                classNames.GetValueOrDefault(r.ClassificationId, r.ClassificationCode), r.Status, r.Priority,
                r.Severity, r.CurrentRiskCategory ?? r.InitialRiskCategory, r.ResidualRiskCategory,
                r.OwnerMembershipId, r.OwnerMembershipId.HasValue ? names.GetValueOrDefault(r.OwnerMembershipId.Value) : null,
                source?.SourceReference, source?.SourceType, r.TargetCompletionDate, isOverdue,
                r.CreatedAtUtc, r.UpdatedAtUtc, openActions, overdue, RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty);
        }).ToList();
    }

    private static CapaActionView ToMinimalActionView(
        CapaAction a, CapaRecord? capa, IReadOnlyDictionary<Guid, string> names,
        IReadOnlyList<CapaActionApprovalView> approvals, IReadOnlyList<CapaActionDependencyView>? deps)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new CapaActionView(a.ActionId, a.CapaId, a.RootCauseId, a.Type, a.Category, a.Title,
            a.Description, a.ExpectedOutcome, a.Rationale, a.OwnerMembershipId,
            names.GetValueOrDefault(a.OwnerMembershipId), a.DepartmentOrgUnitId, a.WorkcellId,
            a.TargetScope, CapaSupport.ParseStringList(a.AffectedRecordIdsJson), a.Priority,
            a.TargetStartDate, a.OriginalDueDate, a.DueDate, a.ActualStartAtUtc, a.CompletedAtUtc,
            a.CompletedByMembershipId, a.CompletionNote, a.RequiresEvidence, a.Status, a.BlockedReason,
            a.BlockedAtUtc, a.ChangeType, a.ChangeTargetId, a.ChangeTargetReference,
            a.ChangePlanJson is null ? null : CapaSupport.ParseElement(a.ChangePlanJson), a.ChangeStatus,
            a.ChangeVerifiedAtUtc, a.ChangeFailureReason,
            a.PreventiveCoverageJson is null ? null : CapaSupport.ParseElement(a.PreventiveCoverageJson),
            [], approvals, deps ?? [], a.DueDate.HasValue && a.DueDate < today
                && a.Status is not (CapaActionStatuses.Completed or CapaActionStatuses.Cancelled or CapaActionStatuses.Rejected),
            false, a.ChangeType != CapaChangeTypes.None && a.ChangeStatus != CapaChangeStatuses.AppliedVerified,
            a.CreatedByMembershipId, a.CreatedAtUtc, a.UpdatedAtUtc,
            RowVersionCodec.ToToken(a.RowVersion) ?? string.Empty);
    }
}
