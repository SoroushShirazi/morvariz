// Batch96: explicit feature-entitlement engine. Commercial access (plan +
// override) is evaluated separately from user authorization (permission):
// a user needs BOTH the entitlement AND the permission. Every restricted
// backend operation must call EvaluateAsync; the UI only explains.
// Grandfathering: orgs without any subscription keep legacy access (allowed,
// reason recorded) so Batch93 partner behavior is preserved until the tenant
// is provisioned — never a silent denial upgrade.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas;

public sealed record EntitlementEvaluation(
    string FeatureKey, bool Allowed, string Source, string Reason, string Code = "ok");

public sealed record EntitlementOverrideDetails(
    Guid OverrideId, Guid OrgId, string FeatureKey, bool Allowed, string Reason,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? ExpiresAtUtc);

public sealed class SaasEntitlementService(
    ISaasSubscriptionStore subscriptions,
    IEntitlementOverrideStore overrides,
    SaasPlatformAccess platform,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<EntitlementEvaluation> EvaluateAsync(
        Guid orgId, string featureKey, CancellationToken ct = default)
    {
        if (!SaasFeatureKeys.IsSupported(featureKey))
            return new(featureKey, false, "unknown", "Unknown feature.", "unknown-feature");
        var now = clock.UtcNow;

        var subs = await subscriptions.ListByOrgAsync(orgId, ct);
        var current = subs.OrderByDescending(s => s.Revision).FirstOrDefault();
        if (current is null)
            return new(featureKey, true, "legacy", "Legacy tenant without subscription: access preserved.", "legacy");

        var plan = SaasPlanCatalog.Find(current.PlanCode);
        if (plan is null)
            return new(featureKey, false, "plan", $"Plan '{current.PlanCode}' is not in the catalog.", "unknown-plan");

        var included = plan.Features.Contains(featureKey, StringComparer.Ordinal);
        // Lifecycle gate first: an override can widen the feature set within a
        // usable subscription but can never resurrect a suspended/cancelled/
        // expired tenant. Fail closed when the governing timestamp is absent.
        string? gate = current.Status switch
        {
            SaasSubscriptionStatus.Draft => "Subscription has not been activated.",
            SaasSubscriptionStatus.PendingActivation => "Subscription activation is pending.",
            SaasSubscriptionStatus.Trialing =>
                current.TrialEndsAtUtc is { } t && t > now ? null : "Trial has expired.",
            SaasSubscriptionStatus.Active => null,
            SaasSubscriptionStatus.PastDue =>
                current.GraceEndsAtUtc is not null && current.GraceEndsAtUtc > now ? null : "Grace period has ended.",
            SaasSubscriptionStatus.CancellationPending =>
                current.CurrentPeriodEndUtc is { } c && c > now ? null : "Paid period has ended.",
            SaasSubscriptionStatus.Suspended => "Subscription is suspended.",
            SaasSubscriptionStatus.Cancelled => "Subscription is cancelled.",
            SaasSubscriptionStatus.Expired => "Subscription is expired.",
            _ => "Subscription is not active."
        };
        if (gate is not null)
        {
            var code = current.Status == SaasSubscriptionStatus.Trialing ? "trial-expired"
                : current.Status == SaasSubscriptionStatus.PastDue ? "grace-expired"
                : "subscription-inactive";
            return new(featureKey, false, "subscription", gate, code);
        }

        var all = await overrides.ListByOrgAsync(orgId, ct);
        var match = all.FirstOrDefault(o =>
            string.Equals(o.FeatureKey, featureKey, StringComparison.Ordinal) &&
            (o.ExpiresAtUtc == null || o.ExpiresAtUtc > now));
        if (match is not null)
            return new(featureKey, match.Allowed, "override",
                match.Allowed ? $"Allowed by override ({match.Reason})." : $"Denied by override ({match.Reason}).",
                match.Allowed ? "override-allow" : "override-deny");

        if (!included)
            return new(featureKey, false, "plan", $"Plan '{plan.Code}' does not include '{featureKey}'.", "not-in-plan");

        var source = current.Status switch
        {
            SaasSubscriptionStatus.Trialing => "trial",
            SaasSubscriptionStatus.PastDue => "grace",
            SaasSubscriptionStatus.CancellationPending => "cancellation-pending",
            _ => "plan"
        };
        return new(featureKey, true, source, $"Included in plan '{plan.Code}' ({current.Status}).", "entitled");
    }

    public async Task<Result<IReadOnlyList<EntitlementEvaluation>>> EvaluateAllAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<IReadOnlyList<EntitlementEvaluation>>.Fail(Errors.Forbidden());
        var out_ = new List<EntitlementEvaluation>();
        foreach (var f in SaasFeatureKeys.All)
            out_.Add(await EvaluateAsync(ctx.OrgId, f, ct));
        return Result<IReadOnlyList<EntitlementEvaluation>>.Ok(out_);
    }

    public Task<Result<IReadOnlyList<SaasPlanDefinition>>> PlansAsync(MembershipContext ctx)
    {
        if (!ctx.Has("saas.read")) return Task.FromResult(Result<IReadOnlyList<SaasPlanDefinition>>.Fail(Errors.Forbidden()));
        return Task.FromResult(Result<IReadOnlyList<SaasPlanDefinition>>.Ok(SaasPlanCatalog.All));
    }

    public async Task<Result<IReadOnlyList<EntitlementOverrideDetails>>> ListOverridesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<IReadOnlyList<EntitlementOverrideDetails>>.Fail(Errors.Forbidden());
        var rows = await overrides.ListByOrgAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<EntitlementOverrideDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<EntitlementOverrideDetails>> SetOverrideAsync(
        MembershipContext ctx, string featureKey, bool allowed, string reason,
        DateTimeOffset? expiresAtUtc, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result<EntitlementOverrideDetails>.Fail(Errors.Forbidden());
        var operator_ = await platform.ResolveAsync(ctx.UserId, ct);
        if (!operator_.IsPlatformAdmin)
            return Result<EntitlementOverrideDetails>.Fail(Errors.Forbidden(
                "Commercial overrides require a configured platform operator."));
        if (!SaasFeatureKeys.IsSupported(featureKey))
            return Result<EntitlementOverrideDetails>.Fail(Errors.Validation($"Unknown feature '{featureKey}'."));
        if (string.IsNullOrWhiteSpace(reason))
            return Result<EntitlementOverrideDetails>.Fail(Errors.Validation("An override reason is required."));
        var existing = await overrides.FindAsync(ctx.OrgId, featureKey, ct);
        if (existing is null)
        {
            existing = new TenantEntitlementOverride
            {
                OrgId = ctx.OrgId,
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
            await overrides.UpdateAsync(existing, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<EntitlementOverrideDetails>.Fail(Errors.Conflict("Override changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "entitlement.override-set",
            "entitlement", featureKey, "success", detail: $"{allowed} ({reason.Trim()})", ct: ct);
        return Result<EntitlementOverrideDetails>.Ok(ToDetails(existing));
    }

    public async Task<Result> ClearOverrideAsync(
        MembershipContext ctx, string featureKey, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result.Fail(Errors.Forbidden());
        var operator_ = await platform.ResolveAsync(ctx.UserId, ct);
        if (!operator_.IsPlatformAdmin)
            return Result.Fail(Errors.Forbidden("Commercial overrides require a configured platform operator."));
        var existing = await overrides.FindAsync(ctx.OrgId, featureKey, ct);
        if (existing is null) return Result.Fail(Errors.NotFound("entitlement", featureKey));
        await overrides.DeleteAsync(existing, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result.Fail(Errors.Conflict("Override changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "entitlement.override-cleared",
            "entitlement", featureKey, "success", ct: ct);
        return Result.Ok();
    }

    private static EntitlementOverrideDetails ToDetails(TenantEntitlementOverride o) => new(
        o.OverrideId, o.OrgId, o.FeatureKey, o.Allowed, o.Reason, o.CreatedAtUtc, o.ExpiresAtUtc);
}
