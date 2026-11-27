// Feature 45: plan catalog with real price book data (never hardcoded
// commercial terms), and the plan-change approval workflow. Organizations
// request; only a configured platform operator approves. Immediate upgrades
// require a settled payment; downgrades and period-end changes preserve data.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Saas;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Saas;

public sealed record SaasPlanPriceDetails(
    Guid PriceId, string PlanCode, string Interval, string Currency, decimal Amount,
    int TrialDays, int GraceDays, int? MemberLimit, int? BranchLimit,
    long? StorageLimitBytes, DateTimeOffset EffectiveFromUtc, DateTimeOffset? EffectiveToUtc);

public sealed record SaasPlanCatalogEntry(
    string Code, string DisplayName, string Description,
    IReadOnlyList<string> Features, IReadOnlyList<SaasPlanPriceDetails> Prices);

public sealed class SaasCatalogService(
    IPlanPriceStore prices, IClock clock)
{
    public async Task<Result<IReadOnlyList<SaasPlanCatalogEntry>>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<IReadOnlyList<SaasPlanCatalogEntry>>.Fail(Errors.Forbidden());
        var all = await prices.ListAsync(ct);
        var now = clock.UtcNow;
        var effective = all.Where(p => p.EffectiveFromUtc <= now
            && (p.EffectiveToUtc == null || p.EffectiveToUtc > now)).ToList();
        var list = SaasPlanCatalog.All.Select(plan => new SaasPlanCatalogEntry(
            plan.Code, plan.DisplayName, plan.Description, plan.Features,
            effective.Where(p => p.PlanCode == plan.Code).Select(ToDetails).ToList())).ToList();
        return Result<IReadOnlyList<SaasPlanCatalogEntry>>.Ok(list);
    }

    internal static SaasPlanPriceDetails ToDetails(SaasPlanPrice p) => new(
        p.PriceId, p.PlanCode, p.Interval, p.Currency, p.Amount, p.TrialDays,
        p.GraceDays, p.MemberLimit, p.BranchLimit, p.StorageLimitBytes,
        p.EffectiveFromUtc, p.EffectiveToUtc);
}

public sealed record PlanChangeDetails(
    Guid RequestId, Guid OrgId, string FromPlanCode, string ToPlanCode,
    string EffectiveMode, string Status, string Reason, DateTimeOffset RequestedAtUtc,
    DateTimeOffset? DecidedAtUtc, string? DecisionNote, int? AppliedRevision);

public sealed class SaasPlanChangeService(
    ISaasPlanChangeStore requests,
    ISaasSubscriptionStore subscriptions,
    IPlanPriceStore prices,
    ISaasPaymentStore payments,
    ISaasQuotaLockStore locks,
    SaasSubscriptionService subscriptionService,
    SaasPlatformAccess platform,
    IOptions<SaasBillingOptions> options,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private SaasBillingOptions Options => options.Value;

    public async Task<Result<PlanChangeDetails>> RequestAsync(
        MembershipContext ctx, string toPlanCode, string effectiveMode, string reason,
        CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result<PlanChangeDetails>.Fail(Errors.Forbidden());
        if (SaasPlanCatalog.Find(toPlanCode) is not { } target)
            return Result<PlanChangeDetails>.Fail(Errors.Validation($"Unknown plan '{toPlanCode}'."));
        if (!SaasPlanChangeEffective.All.Contains(effectiveMode, StringComparer.Ordinal))
            return Result<PlanChangeDetails>.Fail(Errors.Validation("Effective mode must be Immediate or PeriodEnd."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<PlanChangeDetails>.Fail(Errors.Validation("A reason (3-500 characters) is required."));

        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        if (current is null || !SaasSubscriptionStatus.IsUsable(current.Status))
            return Result<PlanChangeDetails>.Fail(Errors.Conflict("There is no usable subscription to change."));
        if (string.Equals(current.PlanCode, target.Code, StringComparison.Ordinal))
            return Result<PlanChangeDetails>.Fail(Errors.Validation("The organization is already on that plan."));
        var pending = await requests.ListByOrgAsync(ctx.OrgId, 50, ct);
        if (pending.Any(r => r.Status == SaasPlanChangeStatus.Pending))
            return Result<PlanChangeDetails>.Fail(Errors.Conflict("A plan-change request is already pending."));

        var price = await FindPriceAsync(target.Code, current, ct);
        if (price.IsFailure) return Result<PlanChangeDetails>.Fail(price.Error);

        var row = new SaasPlanChangeRequest
        {
            RequestId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            RequestedByMembershipId = ctx.MembershipId,
            FromPlanCode = current.PlanCode,
            ToPlanCode = target.Code,
            EffectiveMode = effectiveMode,
            Status = SaasPlanChangeStatus.Pending,
            Reason = reason,
            RequestedAtUtc = clock.UtcNow
        };
        await using var tx = await uow.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await locks.AcquireAsync(ctx.OrgId, ct);
        var lockedPending = await requests.ListByOrgAsync(ctx.OrgId, 50, ct);
        if (lockedPending.Any(r => r.Status == SaasPlanChangeStatus.Pending))
            return Result<PlanChangeDetails>.Fail(Errors.Conflict("A plan-change request is already pending."));
        await requests.AddAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "plan-change.requested", "plan-change", row.RequestId.ToString(), "success",
            detail: $"{row.FromPlanCode} → {row.ToPlanCode} ({effectiveMode})", ct: ct);
        return Result<PlanChangeDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<IReadOnlyList<PlanChangeDetails>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<IReadOnlyList<PlanChangeDetails>>.Fail(Errors.Forbidden());
        var rows = await requests.ListByOrgAsync(ctx.OrgId, 50, ct);
        return Result<IReadOnlyList<PlanChangeDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<PlanChangeDetails>> CancelAsync(
        MembershipContext ctx, Guid requestId, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result<PlanChangeDetails>.Fail(Errors.Forbidden());
        var row = await requests.GetAsync(requestId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<PlanChangeDetails>.Fail(Errors.NotFound("plan-change", requestId.ToString()));
        if (row.Status != SaasPlanChangeStatus.Pending)
            return Result<PlanChangeDetails>.Fail(Errors.Conflict("Only a pending request can be cancelled."));
        row.Status = SaasPlanChangeStatus.Cancelled;
        await requests.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "plan-change.cancelled", "plan-change", requestId.ToString(), "success", ct: ct);
        return Result<PlanChangeDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<IReadOnlyList<PlanChangeDetails>>> ListPendingAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var operator_ = await platform.ResolveAsync(ctx.UserId, ct);
        if (!operator_.IsPlatformAdmin) return Result<IReadOnlyList<PlanChangeDetails>>.Fail(Errors.Forbidden());
        var rows = await requests.ListPendingAsync(200, ct);
        return Result<IReadOnlyList<PlanChangeDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<PlanChangeDetails>> DecideAsync(
        MembershipContext ctx, Guid requestId, bool approve, string? note,
        CancellationToken ct = default)
    {
        var operator_ = await platform.ResolveAsync(ctx.UserId, ct);
        if (!operator_.IsPlatformAdmin) return Result<PlanChangeDetails>.Fail(Errors.Forbidden());
        var row = await requests.GetAsync(requestId, ct);
        if (row is null) return Result<PlanChangeDetails>.Fail(Errors.NotFound("plan-change", requestId.ToString()));
        if (row.Status != SaasPlanChangeStatus.Pending)
            return Result<PlanChangeDetails>.Fail(Errors.Conflict("The request was already decided."));

        await using var tx = await uow.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await locks.AcquireAsync(row.OrgId, ct);
        row = await requests.GetAsync(requestId, ct);
        if (row is null || row.Status != SaasPlanChangeStatus.Pending)
            return Result<PlanChangeDetails>.Fail(Errors.Conflict("The request was already decided."));
        row.DecidedAtUtc = clock.UtcNow;
        row.DecidedByUserId = ctx.UserId;
        row.DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (!approve)
        {
            row.Status = SaasPlanChangeStatus.Rejected;
            await requests.UpdateAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await audit.WriteAsync(row.OrgId, "user", ctx.UserId.ToString(), "plan-change.rejected",
                "plan-change", row.RequestId.ToString(), "success", detail: row.DecisionNote, ct: ct);
            return Result<PlanChangeDetails>.Ok(ToDetails(row));
        }

        row.Status = SaasPlanChangeStatus.Approved;
        if (row.EffectiveMode == SaasPlanChangeEffective.PeriodEnd)
        {
            await requests.UpdateAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await audit.WriteAsync(row.OrgId, "user", ctx.UserId.ToString(), "plan-change.approved",
                "plan-change", row.RequestId.ToString(), "success",
                detail: "applies at period end", ct: ct);
            return Result<PlanChangeDetails>.Ok(ToDetails(row));
        }

        var applied = await ApplyImmediateAsync(row, ct);
        if (applied.IsFailure) return Result<PlanChangeDetails>.Fail(applied.Error);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Result<PlanChangeDetails>.Ok(ToDetails(row));
    }

    private async Task<Result> ApplyImmediateAsync(SaasPlanChangeRequest row, CancellationToken ct)
    {
        var rows = await subscriptions.ListByOrgAsync(row.OrgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        if (current is null) return Result.Fail(Errors.Conflict("The subscription no longer exists."));
        var price = await FindPriceAsync(row.ToPlanCode, current, ct);
        if (price.IsFailure) return Result.Fail(price.Error);
        var p = price.Value;
        var now = clock.UtcNow;
        var start = current.CurrentPeriodStartUtc ?? now;
        var end = current.CurrentPeriodEndUtc ?? SaasBillingIntervals.AddPeriod(now, p.Interval);
        var oldAmount = current.PriceAmount ?? 0m;
        var due = SaasProration.Calculate(oldAmount, p.Amount, start, end, now);
        var upgrade = p.Amount > oldAmount;

        if (upgrade && due != 0m && !Options.IsSandboxSettle(Options.Provider))
            return Result.Fail(Errors.DependencyUnavailable(
                "proration settlement (no live billing provider is configured)"));

        var applied = await subscriptionService.AppendRevisionAsync(
            row.OrgId, row.RequestedByMembershipId, row.ToPlanCode, current.Status,
            $"plan-change-approved (proration {due} {p.Currency})",
            s =>
            {
                s.PriceAmount = p.Amount;
                s.Currency = p.Currency;
                s.BillingInterval = p.Interval;
                s.MemberLimit = p.MemberLimit;
                s.BranchLimit = p.BranchLimit;
                s.StorageLimitBytes = p.StorageLimitBytes;
                s.GraceDays = p.GraceDays;
                s.ExternalRef = $"plan-change:{row.RequestId:N}";
            }, ct);
        if (applied.IsFailure) return Result.Fail(applied.Error);

        // Only a sandbox settlement creates a Succeeded proration row. A real
        // provider would create it from a verified payment event instead; a
        // downgrade carries no charge.
        if (upgrade && due != 0m && Options.IsSandboxSettle(Options.Provider))
            await payments.AddAsync(new SaasPaymentRecord
            {
                PaymentId = Guid.NewGuid(),
                OrgId = row.OrgId,
                SubscriptionId = applied.Value.SubscriptionId,
                Provider = Options.Provider,
                ProviderPaymentId = $"proration:{row.RequestId:N}",
                Kind = SaasPaymentKind.Proration,
                Amount = due,
                Currency = p.Currency,
                Status = SaasPaymentStatus.Succeeded,
                OccurredAtUtc = now,
                CreatedAtUtc = now
            }, ct);

        row.Status = SaasPlanChangeStatus.Approved;
        row.AppliedRevision = applied.Value.Revision;
        await requests.UpdateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(row.OrgId, "user", row.DecidedByUserId?.ToString() ?? "system",
            "plan-change.applied", "plan-change", row.RequestId.ToString(), "success",
            detail: $"proration {due} {p.Currency}", ct: ct);
        return Result.Ok();
    }

    /// <summary>Applies approved period-end changes. Downgrades never delete
    /// data; upgrades wait for a settled renewal unless sandbox auto-settle is
    /// explicitly enabled.</summary>
    public async Task<int> ApplyDueAsync(int cap = 100, CancellationToken ct = default)
    {
        var applied = 0;
        foreach (var candidate in await requests.ListApprovedPeriodEndAsync(cap, ct))
        {
            var rows = await subscriptions.ListByOrgAsync(candidate.OrgId, ct);
            var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
            if (current is null || current.Status != SaasSubscriptionStatus.Active)
                continue; // only a healthy active period can change plan
            if (!string.Equals(current.PlanCode, candidate.FromPlanCode, StringComparison.Ordinal))
                continue; // the request no longer describes the current plan
            if (current.CurrentPeriodEndUtc is null || current.CurrentPeriodEndUtc > clock.UtcNow)
                continue;
            var price = await FindPriceAsync(candidate.ToPlanCode, current, ct);
            if (price.IsFailure) continue;
            var p = price.Value;
            var upgrade = p.Amount > (current.PriceAmount ?? 0m);
            if (upgrade && !Options.IsSandboxSettle(Options.Provider)) continue;
            var now = clock.UtcNow;
            var anchor = current.CurrentPeriodEndUtc.Value;

            await using var tx = await uow.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            var result = await subscriptionService.AppendRevisionAsync(candidate.OrgId,
                candidate.RequestedByMembershipId, candidate.ToPlanCode, SaasSubscriptionStatus.Active,
                "scheduled-plan-change", s =>
                {
                    s.PriceAmount = p.Amount;
                    s.Currency = p.Currency;
                    s.BillingInterval = p.Interval;
                    s.MemberLimit = p.MemberLimit;
                    s.BranchLimit = p.BranchLimit;
                    s.StorageLimitBytes = p.StorageLimitBytes;
                    s.GraceDays = p.GraceDays;
                    s.CurrentPeriodStartUtc = anchor;
                    s.CurrentPeriodEndUtc = SaasBillingIntervals.AddPeriod(anchor, p.Interval);
                    s.CancelAtPeriodEnd = false;
                    s.ExternalRef = $"plan-change:{candidate.RequestId:N}";
                }, ct);
            if (result.IsFailure) continue;
            // Upgrade settlement exists only in the explicit sandbox demo mode.
            // Downgrades carry no charge and never fabricate a Succeeded row.
            if (upgrade && Options.IsSandboxSettle(Options.Provider) && p.Amount > 0m)
                await payments.AddAsync(new SaasPaymentRecord
                {
                    PaymentId = Guid.NewGuid(), OrgId = candidate.OrgId, SubscriptionId = result.Value.SubscriptionId,
                    Provider = Options.Provider, ProviderPaymentId = $"plan:{candidate.RequestId:N}",
                    Kind = SaasPaymentKind.Subscription,
                    Amount = p.Amount, Currency = p.Currency, Status = SaasPaymentStatus.Succeeded,
                    OccurredAtUtc = now, CreatedAtUtc = now
                }, ct);
            candidate.Status = SaasPlanChangeStatus.Approved;
            candidate.AppliedRevision = result.Value.Revision;
            await requests.UpdateAsync(candidate, ct);
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            applied++;
        }
        return applied;
    }

    private async Task<Result<SaasPlanPrice>> FindPriceAsync(
        string planCode, SaasSubscription current, CancellationToken ct)
    {
        var interval = current.BillingInterval ?? SaasBillingIntervals.Monthly;
        var currency = current.Currency ?? "USD";
        var price = await prices.FindEffectiveAsync(planCode, interval, currency, clock.UtcNow, ct);
        if (price is null)
            return Result<SaasPlanPrice>.Fail(Errors.Conflict(
                $"No price is configured for {planCode} ({interval}, {currency})."));
        return Result<SaasPlanPrice>.Ok(price);
    }

    private static PlanChangeDetails ToDetails(SaasPlanChangeRequest r) => new(
        r.RequestId, r.OrgId, r.FromPlanCode, r.ToPlanCode, r.EffectiveMode, r.Status,
        r.Reason, r.RequestedAtUtc, r.DecidedAtUtc, r.DecisionNote, r.AppliedRevision);
}
