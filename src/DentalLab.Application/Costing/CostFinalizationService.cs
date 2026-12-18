// Module 09: controlled cost finalization, independent approval, immutable
// snapshots, reopening, reconciliation and data-adjusted finalization versions.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Costing.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Domain.Costing;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Costing;

public sealed class CostFinalizationService(
    ICostingStore store,
    ICostingSourceReader reader,
    IOrganizationStore orgs,
    CostProfitabilityService profitability,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static Error? EnsureOrgActive(Organization? org) =>
        org is null ? Errors.NotFound("organization", "current")
        : org.Status != OrgStatus.Active ? Errors.Forbidden("This organization is suspended; costing writes are blocked.")
        : null;

    private async Task<Result<CostingCaseFact>> LoadCaseAsync(MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        var fact = await reader.GetCaseAsync(ctx.OrgId, caseId, ct);
        if (fact is null) return Result<CostingCaseFact>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId)
            return Result<CostingCaseFact>.Fail(Errors.Forbidden());
        return Result<CostingCaseFact>.Ok(fact);
    }

    private async Task<JobCostFinalizationView> ToViewAsync(MembershipContext ctx, JobCostFinalization row, CancellationToken ct)
    {
        var caseFact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId,
            new[] { row.RequestedByMembershipId, row.DecidedByMembershipId ?? Guid.Empty, row.ReopenedByMembershipId ?? Guid.Empty }, ct);
        return CostingViewMaps.ToFinalizationView(row, caseFact?.CaseNumber ?? string.Empty, names);
    }

    public async Task<Result<JobFinalizationReadinessView>> GetReadinessAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.read")) return Result<JobFinalizationReadinessView>.Fail(Errors.Forbidden());
        var loaded = await LoadCaseAsync(ctx, caseId, ct);
        if (loaded.IsFailure) return Result<JobFinalizationReadinessView>.Fail(loaded.Error);
        var computation = await profitability.FindJobAsync(ctx, caseId, true, ct);
        if (computation is null) return Result<JobFinalizationReadinessView>.Fail(Errors.NotFound("case", caseId.ToString()));
        return Result<JobFinalizationReadinessView>.Ok(computation.Readiness);
    }

    public async Task<Result<IReadOnlyList<JobFinalizationReadinessView>>> GetQueueAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.read")) return Result<IReadOnlyList<JobFinalizationReadinessView>>.Fail(Errors.Forbidden());
        var data = await profitability.LoadOrgDataAsync(ctx, ct);
        var rows = new List<JobFinalizationReadinessView>();
        foreach (var fact in data.Cases)
        {
            if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId) continue;
            if (fact.Status is "Rejected" or "Cancelled") continue;
            var c = await profitability.ComputeJobAsync(ctx, fact, data, false, ct);
            if (c.CostingStatus == CostingJobStatuses.Finalized) continue;
            rows.Add(c.Readiness);
        }
        var ordered = rows.OrderBy(r => r.CostingStatus == CostingJobStatuses.AwaitingReview ? 0
            : r.CostingStatus == CostingJobStatuses.ReadyForFinalization ? 1
            : r.CostingStatus == CostingJobStatuses.Reopened ? 2
            : r.CostingStatus == CostingJobStatuses.AwaitingData ? 3 : 4)
            .ThenBy(r => r.CaseNumber, StringComparer.Ordinal).ToList();
        return Result<IReadOnlyList<JobFinalizationReadinessView>>.Ok(ordered);
    }

    public async Task<Result<JobCostFinalizationView>> GetFinalizationAsync(MembershipContext ctx, Guid finalizationId, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.read")) return Result<JobCostFinalizationView>.Fail(Errors.Forbidden());
        var row = await store.GetFinalizationAsync(ctx.OrgId, finalizationId, ct);
        if (row is null) return Result<JobCostFinalizationView>.Fail(Errors.NotFound("job-cost-finalization", finalizationId.ToString()));
        var fact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId, ct);
        if (fact is null) return Result<JobCostFinalizationView>.Fail(Errors.NotFound("job-cost-finalization", finalizationId.ToString()));
        if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId)
            return Result<JobCostFinalizationView>.Fail(Errors.Forbidden());
        return Result<JobCostFinalizationView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    private static void ApplySnapshotToRow(JobCostFinalization row, CostProfitabilityService.JobComputation c, string status, Guid actorMembershipId, DateTimeOffset now)
    {
        var included = c.IncludedEntries.OrderBy(e => e.EntryId).ToList();
        var revenueAvailable = c.Revenue.Available;
        var revenueAmount = revenueAvailable ? c.Revenue.Amount ?? 0m : 0m;
        var direct = c.DirectCost;
        var indirect = c.IndirectCost;
        var total = CostingMath.Round4(direct + indirect);
        row.Status = status;
        row.ReportingCurrency = c.Data.Settings.ReportingCurrency;
        row.RevenueBasis = c.Data.Settings.RevenueBasis;
        row.TotalCost = total;
        row.DirectCost = direct;
        row.IndirectCost = indirect;
        row.RevenueAmount = revenueAmount;
        row.GrossProfit = c.Profitability.GrossProfit;
        row.GrossMarginPercent = c.Profitability.GrossMarginPercent;
        row.VariableCost = c.Profitability.VariableCost;
        row.ContributionMargin = c.Profitability.ContributionMargin;
        row.Completeness = "Complete";
        row.OutstandingExclusions = c.Readiness.Warnings.Count > 0 ? string.Join("; ", c.Readiness.Warnings) : null;
        row.CostEntryIdsJson = CostingSupport.Serialize(included.Select(e => e.EntryId).ToList());
        row.ComponentBreakdownJson = CostingSupport.Serialize(c.ComponentBreakdown);
        row.SnapshotJson = CostingSupport.Serialize(new
        {
            finalizationVersion = row.Version,
            caseId = c.Fact.CaseId,
            caseNumber = c.Fact.CaseNumber,
            generatedAtUtc = now,
            actorMembershipId,
            reportingCurrency = row.ReportingCurrency,
            revenueBasis = row.RevenueBasis,
            targetGrossMarginPercent = c.Data.Settings.TargetGrossMarginPercent,
            lowMarginThresholdPercent = c.Data.Settings.LowMarginThresholdPercent,
            varianceTolerancePercent = c.Data.Settings.VarianceTolerancePercent,
            cost = new
            {
                total, direct, indirect, entryCount = included.Count,
                entries = included.Select(e => new
                {
                    e.EntryId, e.EntryState, e.CategoryCode, e.Classification, e.CostKind,
                    e.SourceModule, e.SourceRecordType, e.SourceRecordId, e.IdempotencyKey,
                    e.OriginalAmount, e.OriginalCurrency, e.ExchangeRate, e.ExchangeRateId,
                    e.ExchangeRateDate, e.ConvertedAmount, e.ReportingCurrency, e.RateId,
                    e.RateVersion, e.CostPolicyId, e.CostPolicyVersion, e.CalculationSnapshotJson, e.EffectiveDate
                })
            },
            revenue = new
            {
                available = c.Revenue.Available, amount = c.Revenue.Amount, invoiced = c.Revenue.Invoiced,
                approvedSelling = c.Revenue.ApprovedSelling, paid = c.Revenue.Paid,
                outstanding = c.Revenue.Outstanding, discounts = c.Revenue.Discounts,
                unavailableReason = c.Revenue.UnavailableReason, basis = c.Data.Settings.RevenueBasis
            },
            estimate = c.ApprovedEstimateVersion is null ? null : new
            {
                c.ApprovedEstimateVersion.EstimateVersionId, c.ApprovedEstimateVersion.VersionNumber,
                c.ApprovedEstimateVersion.Completeness, c.ApprovedEstimateVersion.TotalCost,
                c.ApprovedEstimateVersion.CostingCurrency, c.ApprovedEstimateVersion.CalculationSnapshotJson
            },
            variance = new
            {
                c.Variance.Outcome, c.Variance.AbsoluteVariance, c.Variance.PercentageVariance,
                c.Variance.Explanation, drivers = c.VarianceDrivers
            },
            estimateByCategory = c.EstimateByCategory,
            actualByCategory = c.ActualByCategory,
            componentBreakdown = c.ComponentBreakdown,
            profitability = new
            {
                grossProfit = c.Profitability.GrossProfit, grossMarginPercent = c.Profitability.GrossMarginPercent,
                variableCost = c.Profitability.VariableCost, contributionMargin = c.Profitability.ContributionMargin,
                marginCategory = c.Profitability.MarginCategory, unavailableReason = c.Profitability.UnavailableReason
            },
            profitabilityUnavailableReason = c.Profitability.UnavailableReason,
            readiness = c.Readiness.Requirements.Select(r => new { r.Code, r.Passed, r.Message }),
            sourceWarnings = c.Readiness.Warnings
        });
    }

    private async Task MarkIncludedEntriesFinalizedAsync(
        MembershipContext ctx, JobCostFinalization row, CostProfitabilityService.JobComputation c, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var entry in c.IncludedEntries.OrderBy(e => e.EntryId))
        {
            if (entry.EntryState != CostEntryStates.Verified) continue;
            entry.EntryState = CostEntryStates.Finalized;
            await store.UpdateCostEntryAsync(entry, ct);
            await store.AddEntryHistoryAsync(new CostEntryHistory
            {
                HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, EntryId = entry.EntryId, Action = "Finalized",
                ActorMembershipId = ctx.MembershipId, OccurredAtUtc = now,
                Reason = $"Included in job cost finalization v{row.Version}",
                DetailsJson = CostingSupport.Serialize(new { finalizationId = row.FinalizationId, row.Version })
            }, ct);
        }
    }

    private async Task NotifyFinalizationOutcomeAsync(
        MembershipContext ctx, JobCostFinalization row, CostProfitabilityService.JobComputation c, string dedupeSuffix, CancellationToken ct)
    {
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
            NotificationEvents.CostingFinalized, "job-cost-finalization", row.FinalizationId, row.CaseId, ctx.MembershipId, dedupeSuffix, ct);
        if (c.Profitability.MarginCategory == MarginCategories.Negative)
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.profitability.read",
                NotificationEvents.CostingNegativeMargin, "job-cost-finalization", row.FinalizationId, row.CaseId, ctx.MembershipId, dedupeSuffix, ct);
        else if (c.Profitability.MarginCategory == MarginCategories.BelowTarget)
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.profitability.read",
                NotificationEvents.CostingLowMargin, "job-cost-finalization", row.FinalizationId, row.CaseId, ctx.MembershipId, dedupeSuffix, ct);
        if (c.Profitability.MarginCategory == MarginCategories.Unavailable && !c.Revenue.Available)
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.profitability.read",
                NotificationEvents.CostingMissingData, "job-cost-finalization", row.FinalizationId, row.CaseId, ctx.MembershipId, dedupeSuffix, ct);
    }

    public async Task<Result<JobCostFinalizationView>> FinalizeJobAsync(
        MembershipContext ctx, Guid caseId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.finalize")) return Result<JobCostFinalizationView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<JobCostFinalizationView>.Fail(active);
        var loaded = await LoadCaseAsync(ctx, caseId, ct);
        if (loaded.IsFailure) return Result<JobCostFinalizationView>.Fail(loaded.Error);
        var computation = await profitability.FindJobAsync(ctx, caseId, true, ct);
        if (computation is null) return Result<JobCostFinalizationView>.Fail(Errors.NotFound("case", caseId.ToString()));
        var settings = computation.Data.Settings;
        if (!settings.CostingEnabled) return Result<JobCostFinalizationView>.Fail(Errors.Conflict("Job costing is disabled for this organization."));
        if (computation.ActiveFinalization is { Status: FinalizationStatuses.Finalized })
            return Result<JobCostFinalizationView>.Fail(Errors.Conflict("Job is already finalized; reopen it before creating a new finalization version."));
        if (computation.ActiveFinalization is { Status: FinalizationStatuses.PendingApproval })
            return Result<JobCostFinalizationView>.Fail(Errors.Conflict("A cost finalization request is already awaiting approval."));
        if (!computation.Readiness.Ready)
        {
            var failed = computation.Readiness.Requirements.Where(r => !r.Passed)
                .Select(r => $"{r.Code}: {r.Message}");
            return Result<JobCostFinalizationView>.Fail(Errors.Conflict("Cost finalization is blocked. " + string.Join(" | ", failed)));
        }
        var existing = await store.ListFinalizationsAsync(ctx.OrgId, caseId, ct);
        var version = existing.Count == 0 ? 1 : existing.Max(f => f.Version) + 1;
        var now = clock.UtcNow;
        var row = new JobCostFinalization
        {
            FinalizationId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId, Version = version,
            RequestedByMembershipId = ctx.MembershipId, RequestedAtUtc = now,
            SupersedesFinalizationId = existing.Where(f => f.Status is FinalizationStatuses.Finalized or FinalizationStatuses.Reopened)
                .OrderByDescending(f => f.Version).FirstOrDefault()?.FinalizationId
        };
        if (settings.RequireFinalizationApproval)
        {
            ApplySnapshotToRow(row, computation, FinalizationStatuses.PendingApproval, ctx.MembershipId, now);
            await store.AddFinalizationAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.finalization.requested", "job-cost-finalization", row.FinalizationId,
                $"case={caseId};version={version};total={row.TotalCost};currency={row.ReportingCurrency}", null, ct);
            await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.finalization.requested", caseId, "job-cost-finalization", row.FinalizationId, $"v{version}", ct);
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.finalize",
                NotificationEvents.CostingFinalizationReady, "job-cost-finalization", row.FinalizationId, caseId, ctx.MembershipId, $"v{version}", ct);
            return Result<JobCostFinalizationView>.Ok(await ToViewAsync(ctx, row, ct));
        }
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        ApplySnapshotToRow(row, computation, FinalizationStatuses.Finalized, ctx.MembershipId, now);
        row.DecidedByMembershipId = ctx.MembershipId;
        row.DecidedAtUtc = now;
        row.DecisionNote = "Finalized under organization settings (separate approval not required).";
        await store.AddFinalizationAsync(row, ct);
        await MarkIncludedEntriesFinalizedAsync(ctx, row, computation, now, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.finalized", "job-cost-finalization", row.FinalizationId,
            $"case={caseId};version={version};total={row.TotalCost};currency={row.ReportingCurrency}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.finalized", caseId, "job-cost-finalization", row.FinalizationId, $"v{version};total={row.TotalCost}", ct);
        await NotifyFinalizationOutcomeAsync(ctx, row, computation, $"v{version}", ct);
        return Result<JobCostFinalizationView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    private async Task<Result<JobCostFinalizationView>> DecideAsync(
        MembershipContext ctx, Guid finalizationId, CostDecisionRequest input, bool approve, CancellationToken ct)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.finalize")) return Result<JobCostFinalizationView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<JobCostFinalizationView>.Fail(active);
        var row = await store.GetFinalizationAsync(ctx.OrgId, finalizationId, ct);
        if (row is null) return Result<JobCostFinalizationView>.Fail(Errors.NotFound("job-cost-finalization", finalizationId.ToString()));
        var loaded = await LoadCaseAsync(ctx, row.CaseId, ct);
        if (loaded.IsFailure) return Result<JobCostFinalizationView>.Fail(loaded.Error);
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<JobCostFinalizationView>.Fail(Errors.Conflict("Finalization changed concurrently; refresh and retry."));
        if (row.Status != FinalizationStatuses.PendingApproval)
            return Result<JobCostFinalizationView>.Fail(Errors.Conflict($"Only PendingApproval finalization requests can be decided (current: {row.Status})."));
        if (row.RequestedByMembershipId == ctx.MembershipId)
            return Result<JobCostFinalizationView>.Fail(Errors.Forbidden("Finalization decisions require a different member than the requester."));
        var now = clock.UtcNow;
        if (!approve)
        {
            var note = CostingSupport.Trim(input.Note);
            if (note.Length < 3) return Result<JobCostFinalizationView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
            row.Status = FinalizationStatuses.Rejected; row.DecidedByMembershipId = ctx.MembershipId;
            row.DecidedAtUtc = now; row.DecisionNote = note;
            await store.UpdateFinalizationAsync(row, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException) { return Result<JobCostFinalizationView>.Fail(Errors.Conflict("Finalization changed concurrently; refresh and retry.")); }
            await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.finalization.rejected", "job-cost-finalization", row.FinalizationId, $"v{row.Version}", note, ct);
            return Result<JobCostFinalizationView>.Ok(await ToViewAsync(ctx, row, ct));
        }
        // Recompute current facts; never finalize a stale snapshot.
        var computation = await profitability.FindJobAsync(ctx, row.CaseId, true, ct);
        if (computation is null) return Result<JobCostFinalizationView>.Fail(Errors.NotFound("case", row.CaseId.ToString()));
        if (!computation.Readiness.Ready)
        {
            var failed = computation.Readiness.Requirements.Where(r => !r.Passed).Select(r => $"{r.Code}: {r.Message}");
            return Result<JobCostFinalizationView>.Fail(Errors.Conflict("Finalization approval is blocked because current facts no longer satisfy readiness. " + string.Join(" | ", failed)));
        }
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        ApplySnapshotToRow(row, computation, FinalizationStatuses.Finalized, ctx.MembershipId, now);
        row.DecidedByMembershipId = ctx.MembershipId;
        row.DecidedAtUtc = now;
        row.DecisionNote = CostingSupport.BlankToNull(input.Note) ?? "Approved";
        await MarkIncludedEntriesFinalizedAsync(ctx, row, computation, now, ct);
        await store.UpdateFinalizationAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.finalized", "job-cost-finalization", row.FinalizationId,
            $"case={row.CaseId};version={row.Version};total={row.TotalCost};currency={row.ReportingCurrency}", row.DecisionNote, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.finalized", row.CaseId, "job-cost-finalization", row.FinalizationId, $"v{row.Version};total={row.TotalCost}", ct);
        await NotifyFinalizationOutcomeAsync(ctx, row, computation, $"v{row.Version}", ct);
        return Result<JobCostFinalizationView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public Task<Result<JobCostFinalizationView>> ApproveAsync(MembershipContext ctx, Guid finalizationId, CostDecisionRequest input, CancellationToken ct = default) =>
        DecideAsync(ctx, finalizationId, input, true, ct);

    public Task<Result<JobCostFinalizationView>> RejectAsync(MembershipContext ctx, Guid finalizationId, CostDecisionRequest input, CancellationToken ct = default) =>
        DecideAsync(ctx, finalizationId, input, false, ct);

    public async Task<Result<JobCostFinalizationView>> ReopenJobAsync(
        MembershipContext ctx, Guid caseId, ReopenJobRequest input, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.reopen")) return Result<JobCostFinalizationView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<JobCostFinalizationView>.Fail(active);
        var loaded = await LoadCaseAsync(ctx, caseId, ct);
        if (loaded.IsFailure) return Result<JobCostFinalizationView>.Fail(loaded.Error);
        var finalization = await store.GetActiveFinalizationAsync(ctx.OrgId, caseId, ct);
        if (finalization is null) return Result<JobCostFinalizationView>.Fail(Errors.NotFound("job-cost-finalization", caseId.ToString()));
        if (finalization.Status != FinalizationStatuses.Finalized)
            return Result<JobCostFinalizationView>.Fail(Errors.Conflict($"Only a finalized job can be reopened (current status: {finalization.Status})."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, finalization.RowVersion))
            return Result<JobCostFinalizationView>.Fail(Errors.Conflict("Finalization changed concurrently; refresh and retry."));
        var reason = CostingSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<JobCostFinalizationView>.Fail(Errors.Validation("Reopen reason must be 3-1000 characters."));
        var now = clock.UtcNow;
        finalization.Status = FinalizationStatuses.Reopened;
        finalization.ReopenedByMembershipId = ctx.MembershipId;
        finalization.ReopenedAtUtc = now;
        finalization.ReopenReason = reason;
        await store.UpdateFinalizationAsync(finalization, ct);
        await store.AddReopeningAsync(new CostReopening
        {
            ReopenId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId,
            FinalizationId = finalization.FinalizationId, Reason = reason,
            ReopenedByMembershipId = ctx.MembershipId, ReopenedAtUtc = now
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<JobCostFinalizationView>.Fail(Errors.Conflict("Finalization changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.reopened", "job-cost-finalization", finalization.FinalizationId,
            $"case={caseId};version={finalization.Version};preservedTotal={finalization.TotalCost};currency={finalization.ReportingCurrency}", reason, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.reopened", caseId, "job-cost-finalization", finalization.FinalizationId, $"v{finalization.Version}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
            NotificationEvents.CostingReopened, "job-cost-finalization", finalization.FinalizationId, caseId, ctx.MembershipId, $"v{finalization.Version}", ct);
        return Result<JobCostFinalizationView>.Ok(await ToViewAsync(ctx, finalization, ct));
    }

    internal async Task<Result<Guid>> CreatePostFinalizationVersionAsync(
        Guid orgId, Guid actorMembershipId, Guid caseId, Guid adjustmentId, string reason, CancellationToken ct)
    {
        var synthetic = new MembershipContext(Guid.Empty, actorMembershipId, orgId, null, false,
            ["costing.read", "costing.profitability.read", "costing.finalize"], 0);
        var data = await profitability.LoadCaseDataAsync(synthetic, caseId, ct);
        var fact = data.Cases.FirstOrDefault();
        if (fact is null) return Result<Guid>.Fail(Errors.NotFound("case", caseId.ToString()));
        var computation = await profitability.ComputeJobAsync(synthetic, fact, data, true, ct, ignoreActiveFinalization: true);
        var previous = data.Finalizations.Where(f => f.Status == FinalizationStatuses.Finalized).OrderByDescending(f => f.Version).FirstOrDefault();
        if (previous is null) return Result<Guid>.Fail(Errors.Conflict("No active finalized snapshot exists to adjust."));
        var now = clock.UtcNow;
        var version = data.Finalizations.Max(f => f.Version) + 1;
        var row = new JobCostFinalization
        {
            FinalizationId = Guid.NewGuid(), OrgId = orgId, CaseId = caseId, Version = version,
            RequestedByMembershipId = actorMembershipId, RequestedAtUtc = now,
            DecidedByMembershipId = actorMembershipId, DecidedAtUtc = now,
            DecisionNote = $"Post-finalization adjustment {adjustmentId}: {reason}",
            SupersedesFinalizationId = previous.FinalizationId
        };
        ApplySnapshotToRow(row, computation, FinalizationStatuses.Finalized, actorMembershipId, now);
        previous.Status = FinalizationStatuses.Superseded;
        await store.UpdateFinalizationAsync(previous, ct);
        await store.AddFinalizationAsync(row, ct);
        await MarkIncludedEntriesFinalizedAsync(synthetic, row, computation, now, ct);
        await CostingSupport.AuditAsync(audit, orgId, actorMembershipId, "costing.finalization.adjusted", "job-cost-finalization", row.FinalizationId,
            $"supersedes={previous.FinalizationId};version={version};case={caseId};total={row.TotalCost}", reason, ct);
        return Result<Guid>.Ok(row.FinalizationId);
    }

    // ---- Reconciliation ----
    private async Task<CostReconciliationView> ToReconciliationViewAsync(MembershipContext ctx, CostReconciliation row, CancellationToken ct)
    {
        var fact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId, ct);
        var findings = CostingSupport.Deserialize<List<ReconciliationFindingView>>(row.FindingsJson) ?? [];
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [row.CheckedByMembershipId], ct);
        return new CostReconciliationView(row.ReconciliationId, row.CaseId, fact?.CaseNumber ?? string.Empty,
            row.FinalizationId, row.OverallStatus, findings, row.CheckedByMembershipId,
            names.TryGetValue(row.CheckedByMembershipId, out var n) ? n : null, row.CheckedAtUtc);
    }

    public async Task<Result<CostReconciliationView>> ReconcileAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.finalize")) return Result<CostReconciliationView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostReconciliationView>.Fail(active);
        var loaded = await LoadCaseAsync(ctx, caseId, ct);
        if (loaded.IsFailure) return Result<CostReconciliationView>.Fail(loaded.Error);
        var data = await profitability.LoadCaseDataAsync(ctx, caseId, ct);
        var computation = await profitability.ComputeJobAsync(ctx, loaded.Value, data, true, ct);
        var findings = new List<ReconciliationFindingView>();
        void Add(string code, string severity, string message, Guid? entryId = null, string? reference = null) =>
            findings.Add(new ReconciliationFindingView(code, severity, message, entryId, reference));
        if (computation.HasUnconvertedCosts)
            Add("unconverted_currency", "Error", $"{computation.UnconvertedEntryCount} cost entry(ies) lack reporting-currency conversion.");
        if (computation.HasProvisionalCosts)
            Add("provisional_entries", "Error", $"{computation.ProvisionalEntries.Count} provisional cost entry(ies) remain unverified.");
        foreach (var req in computation.Readiness.Requirements.Where(r => !r.Passed && r.Code is not ("production_completion" or "case_accepted_or_completed")))
            Add(req.Code, "Error", req.Message);
        if (computation.ApprovedEstimateVersion is null)
            Add("missing_approved_estimate", data.Settings.RequireApprovedEstimateForFinalization ? "Error" : "Warning",
                "No approved cost estimate is available.");
        if (!computation.Revenue.Available)
            Add("revenue_basis_unavailable", "Warning", computation.Revenue.UnavailableReason ?? "Revenue basis is unavailable.");
        // Duplicate source cost records (non-reversal, same source record & category) are flagged even though idempotency keys are unique.
        foreach (var group in computation.IncludedEntries.Where(e => e.SourceRecordId.HasValue && e.ReversalOfEntryId is null)
                     .GroupBy(e => new { e.SourceModule, e.SourceRecordType, e.SourceRecordId, e.CategoryCode })
                     .Where(g => g.Count() > 1))
            Add("duplicate_source_cost", "Error", $"{group.Count()} cost entries reference the same source {group.Key.SourceRecordType}/{group.Key.SourceRecordId} and category {group.Key.CategoryCode}.", group.First().EntryId);
        if (computation.ActiveFinalization is { Status: FinalizationStatuses.Finalized } finalized)
        {
            var includedSum = CostingMath.Round4(computation.IncludedEntries.Sum(e => e.ConvertedAmount ?? 0m));
            if (includedSum != finalized.TotalCost)
                Add("finalized_snapshot_mismatch", "Error", $"Verified cost entries total {includedSum:0.####} differs from finalized snapshot {finalized.TotalCost:0.####}.", null, finalized.FinalizationId.ToString());
            var snapshotEntryIds = CostingSupport.Deserialize<List<Guid>>(finalized.CostEntryIdsJson) ?? [];
            var snapshotSet = snapshotEntryIds.ToHashSet();
            foreach (var extra in computation.IncludedEntries.Where(e => !snapshotSet.Contains(e.EntryId)))
                Add("entry_after_finalization", "Error", "A verified cost entry exists outside the finalized cost snapshot; reopen or adjustment workflow is required.", extra.EntryId, extra.SourceReference);
        }
        if (computation.CaseEntries.Any(e => e.OriginalAmount == 0m && e.ReversalOfEntryId is null))
            Add("zero_amount_entry", "Warning", "A non-reversal cost entry has a zero original amount.");
        var overall = findings.Any(f => f.Severity == "Error") ? CostReconciliationStatuses.Failed : CostReconciliationStatuses.Passed;
        var row = new CostReconciliation
        {
            ReconciliationId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId,
            FinalizationId = computation.ActiveFinalization?.FinalizationId, OverallStatus = overall,
            FindingsJson = CostingSupport.Serialize(findings), CheckedByMembershipId = ctx.MembershipId,
            CheckedAtUtc = clock.UtcNow
        };
        await store.AddReconciliationAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.reconciliation", "cost-reconciliation", row.ReconciliationId,
            $"case={caseId};status={overall};findings={findings.Count}", null, ct);
        if (overall == CostReconciliationStatuses.Failed)
        {
            await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.reconciliation.failed", caseId, "cost-reconciliation", row.ReconciliationId, $"findings={findings.Count}", ct);
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.finalize",
                NotificationEvents.CostingReconciliationFailed, "cost-reconciliation", row.ReconciliationId, caseId, ctx.MembershipId, null, ct);
        }
        return Result<CostReconciliationView>.Ok(await ToReconciliationViewAsync(ctx, row, ct));
    }

    public async Task<Result<IReadOnlyList<CostReconciliationView>>> ListReconciliationsAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.read")) return Result<IReadOnlyList<CostReconciliationView>>.Fail(Errors.Forbidden());
        var loaded = await LoadCaseAsync(ctx, caseId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CostReconciliationView>>.Fail(loaded.Error);
        var rows = await store.ListReconciliationsAsync(ctx.OrgId, caseId, ct);
        var result = new List<CostReconciliationView>();
        foreach (var row in rows.OrderByDescending(r => r.CheckedAtUtc)) result.Add(await ToReconciliationViewAsync(ctx, row, ct));
        return Result<IReadOnlyList<CostReconciliationView>>.Ok(result);
    }
}
