// Feature 45: vendor platform-admin plane. There is no "act as tenant" bypass:
// every action is explicit, audited, and restricted to configured operators.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas;

public sealed record PlatformTenantRow(
    Guid OrgId, string DisplayName, string LifecycleState, string ServiceStatus,
    string? PlanCode, string? SubscriptionStatus, decimal? PriceAmount, string? Currency,
    string? Interval, DateTimeOffset? CurrentPeriodEndUtc, int Revision);

public sealed record PlatformOverview(
    IReadOnlyList<PlatformTenantRow> Tenants, RevenueSummary Revenue,
    int PendingPlanChanges, int RecentBillingEvents, string Note);

public sealed record PlatformTenantDetail(
    Guid OrgId, string DisplayName, string LifecycleState, string ServiceStatus,
    string OrgStatus, IReadOnlyList<SaasSubscriptionDetails> Subscriptions,
    IReadOnlyList<PaymentDetails> Payments,
    IReadOnlyList<PlanChangeDetails> PlanChanges,
    IReadOnlyList<QuotaDecision> Quotas,
    string Note,
    IReadOnlyList<AuditEntry> RecentAudit);

public sealed record PublishPlanPriceRequest(
    string PlanCode, string Interval, string Currency, decimal Amount,
    int TrialDays, int GraceDays, int? MemberLimit, int? BranchLimit,
    long? StorageLimitBytes, DateTimeOffset? EffectiveFromUtc);

public sealed class SaasPlatformService(
    ITenantRegistryStore registries,
    IOrganizationStore orgs,
    ISaasSubscriptionStore subscriptions,
    ISaasPaymentStore payments,
    ISaasPlanChangeStore planChanges,
    ISaasBillingEventStore billingEvents,
    IPlanPriceStore prices,
    IEntitlementOverrideStore overrides,
    SaasQuotaService quotas,
    SaasRevenueService revenue,
    SaasPlatformAccess platform,
    IAuditWriter audit,
    IAuditReader auditReader,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<SaasPlatformIdentity>> AccessAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var identity = await platform.ResolveAsync(ctx.UserId, ct);
        return Result<SaasPlatformIdentity>.Ok(identity);
    }

    public async Task<Result<PlatformOverview>> OverviewAsync(
        MembershipContext ctx, int cap = 200, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result<PlatformOverview>.Fail(denied);
        var registryRows = await registries.ListAsync(cap, ct);
        var currentRows = (await subscriptions.ListCurrentAsync(1000, ct))
            .GroupBy(s => s.OrgId).ToDictionary(g => g.Key, g => g.First());
        var tenants = registryRows.Select(r =>
        {
            currentRows.TryGetValue(r.OrgId, out var sub);
            return new PlatformTenantRow(
                r.OrgId, r.DisplayName, r.LifecycleState, r.ServiceStatus,
                sub?.PlanCode, sub?.Status, sub?.PriceAmount, sub?.Currency,
                sub?.BillingInterval, sub?.CurrentPeriodEndUtc, sub?.Revision ?? 0);
        }).ToList();
        var pending = (await planChanges.ListPendingAsync(500, ct)).Count;
        var events = (await billingEvents.ListRecentAsync(200, ct)).Count;
        var rev = (await revenue.PlatformAsync(ctx, ct)).Value!;
        return Result<PlatformOverview>.Ok(new PlatformOverview(
            tenants, rev, pending, events,
            "Platform metadata and commercial snapshots only; no customer content is read here."));
    }

    public async Task<Result<PlatformTenantDetail>> DetailAsync(
        MembershipContext ctx, Guid orgId, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result<PlatformTenantDetail>.Fail(denied);
        var reg = await registries.GetAsync(orgId, ct);
        if (reg is null) return Result<PlatformTenantDetail>.Fail(Errors.NotFound("tenant", orgId.ToString()));
        var org = await orgs.GetAsync(orgId, ct);
        var subs = await subscriptions.ListByOrgAsync(orgId, ct);
        var pays = await payments.ListByOrgAsync(orgId, 100, ct);
        var changes = await planChanges.ListByOrgAsync(orgId, 50, ct);
        var quotaRows = new List<QuotaDecision>();
        foreach (var meter in new[] { SaasQuotaService.MeterMembers, SaasQuotaService.MeterBranches, SaasQuotaService.MeterStorage })
        {
            var decision = await quotas.DecideAsync(orgId, meter, 0, ct);
            if (decision.IsSuccess) quotaRows.Add(decision.Value);
        }
        // Sampled audit trail: DetailAsync is the ONLY platform read that touches
        // audit. Overview/List must never fan out per-tenant audit reads (N+1).
        // Capped to the 20 most recent entries; best-effort so an audit-store
        // hiccup never hides the commercial detail it annotates.
        IReadOnlyList<AuditEntry> recentAudit = [];
        try
        {
            var page = await auditReader.QueryAsync(orgId, action: null, from: null, to: null,
                page: 1, pageSize: 20, ct);
            recentAudit = page.Items;
        }
        catch (Exception) { recentAudit = []; }
        return Result<PlatformTenantDetail>.Ok(new PlatformTenantDetail(
            orgId, reg.DisplayName, reg.LifecycleState, reg.ServiceStatus,
            org?.Status.ToString() ?? "Unknown",
            subs.Select(ToDetails).ToList(),
            pays.Select(p => new PaymentDetails(p.PaymentId, p.Kind, p.Amount, p.Currency,
                p.Status, p.Provider, p.ProviderPaymentId, p.OccurredAtUtc)).ToList(),
            changes.Select(r => new PlanChangeDetails(r.RequestId, r.OrgId, r.FromPlanCode,
                r.ToPlanCode, r.EffectiveMode, r.Status, r.Reason, r.RequestedAtUtc,
                r.DecidedAtUtc, r.DecisionNote, r.AppliedRevision)).ToList(),
            quotaRows,
            "Commercial metadata only; payment card data is never stored.",
            recentAudit));
    }

    /// <summary>Publishes a new price row and closes every overlapping window so
    /// at most one row is effective per (plan, interval, currency) at any
    /// instant (single-effective-window invariant; see <see cref="SaasPlanPrice"/>).
    /// History is append-only: an effective date earlier than the latest
    /// published row for the same key is rejected, so backdated publishes can
    /// never fork the effective row. Concurrent publishes serialize on an
    /// in-process gate plus a serializable transaction; a cross-instance loser
    /// surfaces as Conflict for the operator to retry.</summary>
    private static readonly SemaphoreSlim PublishGate = new(1, 1);

    public async Task<Result<SaasPlanPriceDetails>> PublishPriceAsync(
        MembershipContext ctx, PublishPlanPriceRequest dto, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result<SaasPlanPriceDetails>.Fail(denied);
        if (SaasPlanCatalog.Find(dto.PlanCode) is null)
            return Result<SaasPlanPriceDetails>.Fail(Errors.Validation($"Unknown plan '{dto.PlanCode}'."));
        if (!SaasBillingIntervals.IsSupported(dto.Interval))
            return Result<SaasPlanPriceDetails>.Fail(Errors.Validation("Interval must be Monthly or Yearly."));
        var currency = (dto.Currency ?? string.Empty).Trim().ToUpperInvariant();
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetter))
            return Result<SaasPlanPriceDetails>.Fail(Errors.Validation("Currency must be a 3-letter ISO code."));
        if (dto.Amount < 0m) return Result<SaasPlanPriceDetails>.Fail(Errors.Validation("Amount cannot be negative."));
        if (dto.TrialDays is < 0 or > 365 || dto.GraceDays is < 0 or > 365)
            return Result<SaasPlanPriceDetails>.Fail(Errors.Validation("Trial/grace days are limited to 0-365."));
        if (dto.MemberLimit is < 0 || dto.BranchLimit is < 0 || dto.StorageLimitBytes is < 0)
            return Result<SaasPlanPriceDetails>.Fail(Errors.Validation("Limits cannot be negative."));

        await PublishGate.WaitAsync(ct);
        try
        {
            await using var tx = await uow.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            // Read inside the gate/tx so the latest-row guard and the window
            // close observe the same state a concurrent publisher would.
            var sameKey = (await prices.ListByPlanAsync(dto.PlanCode, ct))
                .Where(p => p.Interval == dto.Interval && p.Currency == currency)
                .OrderByDescending(p => p.EffectiveFromUtc)
                .ThenByDescending(p => p.CreatedAtUtc)
                .ToList();
            var latest = sameKey.FirstOrDefault();
            var effectiveFrom = dto.EffectiveFromUtc ?? clock.UtcNow;
            if (latest is not null && effectiveFrom < latest.EffectiveFromUtc)
                return Result<SaasPlanPriceDetails>.Fail(Errors.Validation(
                    "The effective date cannot be earlier than the latest published price " +
                    "for this plan, interval and currency; price history is append-only."));
            var row = new SaasPlanPrice
            {
                PriceId = Guid.NewGuid(),
                PlanCode = dto.PlanCode,
                Interval = dto.Interval,
                Currency = currency,
                Amount = dto.Amount,
                TrialDays = dto.TrialDays,
                GraceDays = dto.GraceDays,
                MemberLimit = dto.MemberLimit,
                BranchLimit = dto.BranchLimit,
                StorageLimitBytes = dto.StorageLimitBytes,
                EffectiveFromUtc = effectiveFrom,
                CreatedAtUtc = clock.UtcNow,
                CreatedByUserId = ctx.UserId
            };
            await prices.AddAsync(row, ct);
            // Close the previous open window so at most one row is effective per
            // (plan, interval, currency) at any instant.
            var prior = sameKey
                .Where(p => p.PriceId != row.PriceId
                    && p.EffectiveFromUtc <= effectiveFrom
                    && (p.EffectiveToUtc == null || p.EffectiveToUtc > effectiveFrom))
                .ToList();
            foreach (var prev in prior)
            {
                prev.EffectiveToUtc = effectiveFrom;
                await prices.UpdateAsync(prev, ct);
            }
            try
            {
                await uow.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result<SaasPlanPriceDetails>.Fail(Errors.Conflict(
                    "Price changed concurrently; refresh and retry."));
            }
            await audit.WriteAsync(ctx.OrgId, "user", ctx.UserId.ToString(), "platform.price-published",
                "plan-price", row.PriceId.ToString(), "success",
                detail: $"{row.PlanCode} {row.Interval} {row.Amount} {row.Currency}", ct: ct);
            return Result<SaasPlanPriceDetails>.Ok(SaasCatalogService.ToDetails(row));
        }
        finally
        {
            PublishGate.Release();
        }
    }

    public async Task<Result<IReadOnlyList<SaasPlanPriceDetails>>> ListPricesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result<IReadOnlyList<SaasPlanPriceDetails>>.Fail(denied);
        var rows = await prices.ListAsync(ct);
        return Result<IReadOnlyList<SaasPlanPriceDetails>>.Ok(rows.Select(SaasCatalogService.ToDetails).ToList());
    }

    public async Task<Result<IReadOnlyList<SaasBillingEvent>>> ListBillingEventsAsync(
        MembershipContext ctx, int cap = 100, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result<IReadOnlyList<SaasBillingEvent>>.Fail(denied);
        return Result<IReadOnlyList<SaasBillingEvent>>.Ok(await billingEvents.ListRecentAsync(cap, ct));
    }

    /// <summary>Vendor suspend for an explicit target tenant. The operator does
    /// not need membership in the target organization.</summary>
    public async Task<Result<TenantRegistryDetails>> SuspendTenantAsync(
        MembershipContext ctx, Guid targetOrgId, string? reason, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result<TenantRegistryDetails>.Fail(denied);
        if (string.IsNullOrWhiteSpace(reason))
            return Result<TenantRegistryDetails>.Fail(Errors.Validation("A suspension reason is required."));
        var org = await orgs.GetAsync(targetOrgId, ct);
        if (org is null) return Result<TenantRegistryDetails>.Fail(Errors.NotFound("organization", targetOrgId.ToString()));
        org.Status = OrgStatus.Suspended;
        await orgs.UpdateAsync(org, ct);
        var reg = await registries.GetAsync(targetOrgId, ct);
        if (reg is not null)
        {
            reg.LifecycleState = TenantLifecycle.Suspended;
            reg.ServiceStatus = "Suspended";
            reg.ConfigRevision++;
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TenantRegistryDetails>.Fail(Errors.Conflict("Tenant changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(targetOrgId, "user", ctx.UserId.ToString(), "tenant.suspended",
            "tenant", targetOrgId.ToString(), "success", detail: reason.Trim(), ct: ct);
        var fresh = await registries.GetAsync(targetOrgId, ct);
        return Result<TenantRegistryDetails>.Ok(ToTenantDetails(fresh!, OrgStatus.Suspended.ToString()));
    }

    /// <summary>Vendor reactivate for an explicit target tenant.</summary>
    public async Task<Result<TenantRegistryDetails>> ReactivateTenantAsync(
        MembershipContext ctx, Guid targetOrgId, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result<TenantRegistryDetails>.Fail(denied);
        var org = await orgs.GetAsync(targetOrgId, ct);
        if (org is null) return Result<TenantRegistryDetails>.Fail(Errors.NotFound("organization", targetOrgId.ToString()));
        if (org.Status == OrgStatus.Archived)
            return Result<TenantRegistryDetails>.Fail(Errors.Conflict("Archived organizations cannot be reactivated."));
        if (org.Status == OrgStatus.Active)
            return Result<TenantRegistryDetails>.Fail(Errors.Conflict("The tenant is already active."));
        org.Status = OrgStatus.Active;
        await orgs.UpdateAsync(org, ct);
        var reg = await registries.GetAsync(targetOrgId, ct);
        if (reg is not null)
        {
            reg.LifecycleState = TenantLifecycle.Active;
            reg.ServiceStatus = "Active";
            reg.ConfigRevision++;
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TenantRegistryDetails>.Fail(Errors.Conflict("Tenant changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(targetOrgId, "user", ctx.UserId.ToString(), "tenant.reactivated",
            "tenant", targetOrgId.ToString(), "success", ct: ct);
        var fresh = await registries.GetAsync(targetOrgId, ct);
        return Result<TenantRegistryDetails>.Ok(ToTenantDetails(fresh!, OrgStatus.Active.ToString()));
    }

    /// <summary>Vendor commercial override for an explicit target tenant.</summary>
    public async Task<Result<EntitlementOverrideDetails>> SetOverrideAsync(
        MembershipContext ctx, Guid targetOrgId, string featureKey, bool allowed,
        string reason, DateTimeOffset? expiresAtUtc, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result<EntitlementOverrideDetails>.Fail(denied);
        if (!SaasFeatureKeys.IsSupported(featureKey))
            return Result<EntitlementOverrideDetails>.Fail(Errors.Validation($"Unknown feature '{featureKey}'."));
        if (string.IsNullOrWhiteSpace(reason))
            return Result<EntitlementOverrideDetails>.Fail(Errors.Validation("An override reason is required."));
        var existing = await overrides.FindAsync(targetOrgId, featureKey, ct);
        if (existing is null)
        {
            existing = new TenantEntitlementOverride
            {
                OrgId = targetOrgId,
                FeatureKey = featureKey,
                Allowed = allowed,
                Reason = reason.Trim(),
                CreatedAtUtc = clock.UtcNow,
                ExpiresAtUtc = expiresAtUtc,
                CreatedByMembershipId = ctx.MembershipId
            };
            await overrides.AddAsync(existing, ct);
        }
        else
        {
            existing.Allowed = allowed;
            existing.Reason = reason.Trim();
            existing.ExpiresAtUtc = expiresAtUtc;
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<EntitlementOverrideDetails>.Fail(Errors.Conflict("Override changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(targetOrgId, "user", ctx.UserId.ToString(), "entitlement.override-set",
            "entitlement", featureKey, "success", detail: $"{allowed} ({reason.Trim()})", ct: ct);
        return Result<EntitlementOverrideDetails>.Ok(new EntitlementOverrideDetails(
            existing.OverrideId, existing.OrgId, existing.FeatureKey, existing.Allowed,
            existing.Reason, existing.CreatedAtUtc, existing.ExpiresAtUtc));
    }

    /// <summary>Vendor override removal for an explicit target tenant.</summary>
    public async Task<Result> ClearOverrideAsync(
        MembershipContext ctx, Guid targetOrgId, string featureKey, CancellationToken ct = default)
    {
        var denied = await RequireAdminAsync(ctx, ct);
        if (denied is not null) return Result.Fail(denied);
        var existing = await overrides.FindAsync(targetOrgId, featureKey, ct);
        if (existing is null) return Result.Fail(Errors.NotFound("entitlement", featureKey));
        await overrides.DeleteAsync(existing, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result.Fail(Errors.Conflict("Override changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(targetOrgId, "user", ctx.UserId.ToString(), "entitlement.override-cleared",
            "entitlement", featureKey, "success", ct: ct);
        return Result.Ok();
    }

    private static TenantRegistryDetails ToTenantDetails(TenantRegistry r, string orgStatus) => new(
        r.OrgId, r.DisplayName, r.ProvisioningState, r.LifecycleState, r.ConfigRevision,
        r.CreatedAtUtc, r.ActivatedAtUtc, r.ServiceStatus, r.OffboardingState, orgStatus);

    private async Task<Error?> RequireAdminAsync(MembershipContext ctx, CancellationToken ct)
    {
        var identity = await platform.ResolveAsync(ctx.UserId, ct);
        return identity.IsPlatformAdmin
            ? null
            : Errors.Forbidden("The platform operator plane is restricted to configured operators.");
    }

    private static SaasSubscriptionDetails ToDetails(SaasSubscription s) => new(
        s.SubscriptionId, s.OrgId, s.Revision, s.PlanCode, s.Status,
        s.StartedAtUtc, s.EndedAtUtc, s.ExternalRef, s.Reason, s.CreatedAtUtc,
        s.PriceAmount, s.Currency, s.BillingInterval, s.TrialEndsAtUtc,
        s.CurrentPeriodStartUtc, s.CurrentPeriodEndUtc, s.CancelAtPeriodEnd,
        s.GraceEndsAtUtc, s.DunningAttempts, s.MemberLimit, s.BranchLimit,
        s.StorageLimitBytes, s.ProviderRef);
}
