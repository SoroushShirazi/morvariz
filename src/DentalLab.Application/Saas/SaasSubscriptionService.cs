// Batch96: subscription lifecycle with full revision history. Every
// plan/status change appends a new row (Revision = max+1); the latest row is
// current. Lab invoices stay separate: this is SaaS platform metadata, never
// dental-clinic billing. No prices, no provider callbacks (blocked: no billing
// provider is configured — see billing-provider-architecture doc).

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas;

public sealed record SaasSubscriptionDetails(
    Guid SubscriptionId, Guid OrgId, int Revision, string PlanCode, string Status,
    DateTimeOffset StartedAtUtc, DateTimeOffset? EndedAtUtc, string? ExternalRef,
    string? Reason, DateTimeOffset CreatedAtUtc,
    decimal? PriceAmount = null, string? Currency = null, string? BillingInterval = null,
    DateTimeOffset? TrialEndsAtUtc = null, DateTimeOffset? CurrentPeriodStartUtc = null,
    DateTimeOffset? CurrentPeriodEndUtc = null, bool CancelAtPeriodEnd = false,
    DateTimeOffset? GraceEndsAtUtc = null, int DunningAttempts = 0,
    int? MemberLimit = null, int? BranchLimit = null, long? StorageLimitBytes = null,
    string? ProviderRef = null);

public sealed class SaasSubscriptionService(
    ISaasSubscriptionStore subscriptions,
    IOrganizationStore orgs,
    SaasPlatformAccess platform,
    DentalLab.Application.Saas.Ports.IPlanPriceStore prices,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<SaasSubscriptionDetails>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<IReadOnlyList<SaasSubscriptionDetails>>.Fail(Errors.Forbidden());
        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<SaasSubscriptionDetails>>.Ok(
            rows.OrderBy(r => r.Revision).Select(ToDetails).ToList());
    }

    public async Task<Result<SaasSubscriptionDetails>> CurrentAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<SaasSubscriptionDetails>.Fail(Errors.Forbidden());
        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        if (current is null)
            return Result<SaasSubscriptionDetails>.Fail(Errors.NotFound("subscription", ctx.OrgId.ToString()));
        return Result<SaasSubscriptionDetails>.Ok(ToDetails(current));
    }

    /// <summary>Appends a new revision (never mutates history). Only a
    /// configured platform operator may change plan/status directly; an
    /// organization requests changes through the approval workflow. When the
    /// plan changes, the current price-book terms are snapshotted so features
    /// and quotas stay in sync.</summary>
    public async Task<Result<SaasSubscriptionDetails>> ChangeAsync(
        MembershipContext ctx, string planCode, string status, string? reason, CancellationToken ct = default)
    {
        var operator_ = await platform.ResolveAsync(ctx.UserId, ct);
        if (!operator_.IsPlatformAdmin) return Result<SaasSubscriptionDetails>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<SaasSubscriptionDetails>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<SaasSubscriptionDetails>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        Action<SaasSubscription>? snapshot = null;
        if (current is null || !string.Equals(current.PlanCode, planCode, StringComparison.OrdinalIgnoreCase))
        {
            var interval = current?.BillingInterval ?? SaasBillingIntervals.Monthly;
            var currency = current?.Currency ?? "USD";
            var price = await prices.FindEffectiveAsync(planCode, interval, currency, clock.UtcNow, ct);
            if (price is not null)
            {
                var p = price;
                snapshot = s =>
                {
                    s.PriceAmount = p.Amount;
                    s.Currency = p.Currency;
                    s.BillingInterval = p.Interval;
                    s.MemberLimit = p.MemberLimit;
                    s.BranchLimit = p.BranchLimit;
                    s.StorageLimitBytes = p.StorageLimitBytes;
                    s.GraceDays = p.GraceDays;
                };
            }
        }
        return await AppendRevisionAsync(ctx.OrgId, ctx.MembershipId, planCode, status, reason, snapshot, ct);
    }

    /// <summary>Platform-operator direct change for an explicit target tenant.
    /// The operator does not need membership in the target organization.</summary>
    public async Task<Result<SaasSubscriptionDetails>> ChangeForOrgAsync(
        MembershipContext operatorCtx, Guid targetOrgId, string planCode, string status,
        string? reason, CancellationToken ct = default)
    {
        var operator_ = await platform.ResolveAsync(operatorCtx.UserId, ct);
        if (!operator_.IsPlatformAdmin) return Result<SaasSubscriptionDetails>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(targetOrgId, ct);
        if (org is null) return Result<SaasSubscriptionDetails>.Fail(Errors.NotFound("organization", targetOrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<SaasSubscriptionDetails>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        var rows = await subscriptions.ListByOrgAsync(targetOrgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        Action<SaasSubscription>? snapshot = null;
        if (current is null || !string.Equals(current.PlanCode, planCode, StringComparison.OrdinalIgnoreCase))
        {
            var interval = current?.BillingInterval ?? SaasBillingIntervals.Monthly;
            var currency = current?.Currency ?? "USD";
            var price = await prices.FindEffectiveAsync(planCode, interval, currency, clock.UtcNow, ct);
            if (price is not null)
            {
                var p = price;
                snapshot = s =>
                {
                    s.PriceAmount = p.Amount;
                    s.Currency = p.Currency;
                    s.BillingInterval = p.Interval;
                    s.MemberLimit = p.MemberLimit;
                    s.BranchLimit = p.BranchLimit;
                    s.StorageLimitBytes = p.StorageLimitBytes;
                    s.GraceDays = p.GraceDays;
                };
            }
        }
        return await AppendRevisionAsync(targetOrgId, operatorCtx.MembershipId, planCode, status, reason, snapshot, ct);
    }

    /// <summary>Organization-initiated cancellation. End-of-period is the
    /// default; immediate cancellation ends access now. Data is never deleted.</summary>
    public async Task<Result<SaasSubscriptionDetails>> CancelAsync(
        MembershipContext ctx, bool immediate, string? reason, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result<SaasSubscriptionDetails>.Fail(Errors.Forbidden());
        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        if (current is null) return Result<SaasSubscriptionDetails>.Fail(Errors.NotFound("subscription", ctx.OrgId.ToString()));
        if (current.Status is SaasSubscriptionStatus.Cancelled or SaasSubscriptionStatus.Expired)
            return Result<SaasSubscriptionDetails>.Ok(ToDetails(current));
        if (immediate)
            return await AppendRevisionAsync(ctx.OrgId, ctx.MembershipId, current.PlanCode,
                SaasSubscriptionStatus.Cancelled, reason ?? "immediate-cancellation", null, ct);
        return await AppendRevisionAsync(ctx.OrgId, ctx.MembershipId, current.PlanCode,
            SaasSubscriptionStatus.CancellationPending, reason ?? "cancel-at-period-end",
            s => s.CancelAtPeriodEnd = true, ct);
    }

    /// <summary>Reverses a scheduled cancellation while the paid period is
    /// still running.</summary>
    public async Task<Result<SaasSubscriptionDetails>> ResumeAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result<SaasSubscriptionDetails>.Fail(Errors.Forbidden());
        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        if (current is null) return Result<SaasSubscriptionDetails>.Fail(Errors.NotFound("subscription", ctx.OrgId.ToString()));
        if (current.Status != SaasSubscriptionStatus.CancellationPending)
            return Result<SaasSubscriptionDetails>.Fail(Errors.Conflict("No scheduled cancellation to reverse."));
        if (current.CurrentPeriodEndUtc is not null && current.CurrentPeriodEndUtc <= clock.UtcNow)
            return Result<SaasSubscriptionDetails>.Fail(Errors.Conflict("The paid period has already ended."));
        return await AppendRevisionAsync(ctx.OrgId, ctx.MembershipId, current.PlanCode,
            SaasSubscriptionStatus.Active, "cancellation-reversed",
            s => s.CancelAtPeriodEnd = false, ct);
    }

    /// <summary>Append a revision from a trusted internal path (billing webhook,
    /// monitor, platform approval). Copies the current commercial snapshot and
    /// applies an optional mutation. Callers validate their own authority.</summary>
    internal async Task<Result<SaasSubscriptionDetails>> AppendRevisionAsync(
        Guid orgId, Guid actorMembershipId, string planCode, string status, string? reason,
        Action<SaasSubscription>? mutate, CancellationToken ct = default)
    {
        var plan = SaasPlanCatalog.Find(planCode);
        if (plan is null) return Result<SaasSubscriptionDetails>.Fail(Errors.Validation($"Unknown plan '{planCode}'."));
        if (!SaasSubscriptionStatus.IsSupported(status))
            return Result<SaasSubscriptionDetails>.Fail(Errors.Validation($"Unsupported status '{status}'."));

        var rows = await subscriptions.ListByOrgAsync(orgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        if (current is not null && !Allows(current.Status, status))
            return Result<SaasSubscriptionDetails>.Fail(Errors.Conflict(
                $"Transition {current.Status} → {status} is not allowed."));

        var now = clock.UtcNow;
        var next = new SaasSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            OrgId = orgId,
            Revision = (current?.Revision ?? 0) + 1,
            PlanCode = plan.Code,
            Status = status,
            StartedAtUtc = now,
            CreatedAtUtc = now,
            CreatedByMembershipId = actorMembershipId,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            PriceAmount = current?.PriceAmount,
            Currency = current?.Currency,
            BillingInterval = current?.BillingInterval,
            TrialEndsAtUtc = current?.TrialEndsAtUtc,
            CurrentPeriodStartUtc = current?.CurrentPeriodStartUtc,
            CurrentPeriodEndUtc = current?.CurrentPeriodEndUtc,
            CancelAtPeriodEnd = current?.CancelAtPeriodEnd ?? false,
            GraceEndsAtUtc = current?.GraceEndsAtUtc,
            GraceDays = current?.GraceDays ?? 0,
            DunningAttempts = current?.DunningAttempts ?? 0,
            MemberLimit = current?.MemberLimit,
            BranchLimit = current?.BranchLimit,
            StorageLimitBytes = current?.StorageLimitBytes,
            ProviderRef = current?.ProviderRef
        };
        mutate?.Invoke(next);
        if (status is SaasSubscriptionStatus.Cancelled or SaasSubscriptionStatus.Expired)
            next.EndedAtUtc = now;
        await subscriptions.AddAsync(next, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SaasSubscriptionDetails>.Fail(Errors.Conflict("Subscription changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(orgId, actorMembershipId == Guid.Empty ? "system" : "membership",
            actorMembershipId.ToString(), "subscription.changed",
            "subscription", next.SubscriptionId.ToString(), "success",
            detail: $"{plan.Code} rev{next.Revision} → {status}", ct: ct);
        return Result<SaasSubscriptionDetails>.Ok(ToDetails(next));
    }

    private static bool Allows(string from, string to) => (from, to) switch
    {
        (SaasSubscriptionStatus.Draft, SaasSubscriptionStatus.PendingActivation) => true,
        (SaasSubscriptionStatus.Draft, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.Draft, SaasSubscriptionStatus.Trialing) => true,
        (SaasSubscriptionStatus.Draft, SaasSubscriptionStatus.Cancelled) => true,
        (SaasSubscriptionStatus.PendingActivation, SaasSubscriptionStatus.Trialing) => true,
        (SaasSubscriptionStatus.PendingActivation, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.PendingActivation, SaasSubscriptionStatus.Cancelled) => true,
        (SaasSubscriptionStatus.Trialing, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.Trialing, SaasSubscriptionStatus.PastDue) => true,
        (SaasSubscriptionStatus.Trialing, SaasSubscriptionStatus.Cancelled) => true,
        (SaasSubscriptionStatus.Trialing, SaasSubscriptionStatus.Expired) => true,
        (SaasSubscriptionStatus.Active, SaasSubscriptionStatus.PastDue) => true,
        (SaasSubscriptionStatus.Active, SaasSubscriptionStatus.Suspended) => true,
        (SaasSubscriptionStatus.Active, SaasSubscriptionStatus.CancellationPending) => true,
        (SaasSubscriptionStatus.Active, SaasSubscriptionStatus.Cancelled) => true,
        (SaasSubscriptionStatus.Active, SaasSubscriptionStatus.Expired) => true,
        (SaasSubscriptionStatus.Active, SaasSubscriptionStatus.Trialing) => true,
        (SaasSubscriptionStatus.Active, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.PastDue, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.PastDue, SaasSubscriptionStatus.Suspended) => true,
        (SaasSubscriptionStatus.PastDue, SaasSubscriptionStatus.Cancelled) => true,
        (SaasSubscriptionStatus.PastDue, SaasSubscriptionStatus.Expired) => true,
        (SaasSubscriptionStatus.CancellationPending, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.CancellationPending, SaasSubscriptionStatus.Cancelled) => true,
        (SaasSubscriptionStatus.CancellationPending, SaasSubscriptionStatus.Expired) => true,
        (SaasSubscriptionStatus.Suspended, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.Suspended, SaasSubscriptionStatus.Cancelled) => true,
        (SaasSubscriptionStatus.Suspended, SaasSubscriptionStatus.Expired) => true,
        (SaasSubscriptionStatus.Cancelled, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.Cancelled, SaasSubscriptionStatus.Trialing) => true,
        (SaasSubscriptionStatus.Expired, SaasSubscriptionStatus.Active) => true,
        (SaasSubscriptionStatus.Expired, SaasSubscriptionStatus.Trialing) => true,
        (_, SaasSubscriptionStatus.Expired) => true,
        (var f, var t) when f == t => true,
        _ => false
    };

    private static SaasSubscriptionDetails ToDetails(SaasSubscription s) => new(
        s.SubscriptionId, s.OrgId, s.Revision, s.PlanCode, s.Status,
        s.StartedAtUtc, s.EndedAtUtc, s.ExternalRef, s.Reason, s.CreatedAtUtc,
        s.PriceAmount, s.Currency, s.BillingInterval, s.TrialEndsAtUtc,
        s.CurrentPeriodStartUtc, s.CurrentPeriodEndUtc, s.CancelAtPeriodEnd,
        s.GraceEndsAtUtc, s.DunningAttempts, s.MemberLimit, s.BranchLimit,
        s.StorageLimitBytes, s.ProviderRef);
}
