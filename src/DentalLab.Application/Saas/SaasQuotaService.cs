// Feature 45: server-side quota evaluation and concurrency-safe enforcement.
// Limits come from the commercial snapshot on the current subscription
// revision (never from React, never from a global constant). Legacy tenants
// without a sold subscription keep the pre-billing behavior. Enforcement for
// member seats and branches runs inside a serializable transaction plus a
// transaction-owned SQL Server app lock, so concurrent requests cannot exceed
// a hard limit.

using System.Data;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas;

public sealed record QuotaDecision(
    string MeterKey, bool Allowed, string Code, string Reason,
    long Current, long Increment, long? Limit, long? Remaining);

public sealed record QuotaMeterRow(
    string MeterKey, long Current, long? Limit, long? Remaining, string Status);

public sealed record QuotaSnapshot(
    string SubscriptionStatus, string? GateReason,
    IReadOnlyList<QuotaMeterRow> Meters);

public sealed class SaasQuotaService(
    ISaasSubscriptionStore subscriptions,
    IMembershipStore memberships,
    IInvitationStore invitations,
    IOrganizationStore orgs,
    IUsageProbe probe,
    ISaasQuotaLockStore locks,
    IUnitOfWork uow,
    IClock clock)
{
    public const string MeterMembers = "members.active";
    public const string MeterBranches = "branches.total";
    public const string MeterStorage = "storage.used-bytes";

    private sealed record Gate(bool Allowed, string? Reason, string Code);

    private static Gate EvaluateStatus(SaasSubscription? current, DateTimeOffset now)
    {
        if (current is null)
            return new(true, null, "legacy");
        return current.Status switch
        {
            SaasSubscriptionStatus.Draft =>
                new(false, "Subscription has not been activated.", "subscription-inactive"),
            SaasSubscriptionStatus.Trialing =>
                current.TrialEndsAtUtc is { } t && t > now
                    ? new(true, null, "trial")
                    : new(false, "Trial has expired.", "trial-expired"),
            SaasSubscriptionStatus.Active => new(true, null, "active"),
            SaasSubscriptionStatus.PastDue =>
                current.GraceEndsAtUtc is not null && current.GraceEndsAtUtc > now
                    ? new(true, null, "grace")
                    : new(false, "Grace period has ended.", "grace-expired"),
            SaasSubscriptionStatus.CancellationPending =>
                current.CurrentPeriodEndUtc is { } c && c > now
                    ? new(true, null, "cancellation-pending")
                    : new(false, "Paid period has ended.", "period-ended"),
            SaasSubscriptionStatus.PendingActivation =>
                new(false, "Subscription activation is pending.", "subscription-inactive"),
            _ => new(false, $"Subscription is {current.Status}.", "subscription-inactive")
        };
    }

    private static long? LimitFor(SaasSubscription? current, string meterKey) => meterKey switch
    {
        MeterMembers => current?.MemberLimit,
        MeterBranches => current?.BranchLimit,
        MeterStorage => current?.StorageLimitBytes,
        _ => null
    };

    private async Task<long> CurrentForAsync(Guid orgId, string meterKey, CancellationToken ct)
    {
        switch (meterKey)
        {
            case MeterMembers:
                var members = await memberships.ListByOrgAsync(orgId, ct);
                var pending = await invitations.ListPendingByOrgAsync(orgId, ct);
                var now = clock.UtcNow;
                // Expired invitations can never be accepted; counting them
                // would permanently leak seats after InvitationTtlDays.
                var live = pending.Count(i => i.ExpiresAtUtc > now);
                return members.Count(m => m.Status == MembershipStatus.Active) + live;
            case MeterBranches:
                return (await orgs.ListBranchesAsync(orgId, ct)).Count;
            case MeterStorage:
                return (await probe.StorageAsync(orgId, ct)).UsedBytes;
            default:
                return 0;
        }
    }

    public async Task<Result<QuotaDecision>> DecideAsync(
        Guid orgId, string meterKey, long increment, CancellationToken ct = default)
    {
        if (meterKey is not (MeterMembers or MeterBranches or MeterStorage))
            return Result<QuotaDecision>.Fail(Errors.Validation($"Unknown quota meter '{meterKey}'."));
        if (increment < 0) return Result<QuotaDecision>.Fail(Errors.Validation("Increment cannot be negative."));
        var rows = await subscriptions.ListByOrgAsync(orgId, ct);
        var current = rows.OrderByDescending(s => s.Revision).FirstOrDefault();
        var gate = EvaluateStatus(current, clock.UtcNow);
        if (!gate.Allowed)
            return Result<QuotaDecision>.Ok(new QuotaDecision(
                meterKey, false, gate.Code, gate.Reason ?? "Subscription inactive.",
                0, increment, LimitFor(current, meterKey), 0));
        var limit = LimitFor(current, meterKey);
        if (limit is null)
            return Result<QuotaDecision>.Ok(new QuotaDecision(
                meterKey, true, "unlimited", "No configured limit for this meter.", 0, increment, null, null));
        var used = await CurrentForAsync(orgId, meterKey, ct);
        var remaining = Math.Max(0, limit.Value - used);
        var allowed = used + increment <= limit.Value;
        return Result<QuotaDecision>.Ok(new QuotaDecision(
            meterKey, allowed, allowed ? "allowed" : "limit-reached",
            allowed
                ? $"Within the plan limit ({used} + {increment} ≤ {limit})."
                : $"Plan limit reached ({used} of {limit}); the operation is blocked.",
            used, increment, limit, remaining));
    }

    /// <summary>Runs a create operation under the quota lock. When no limit is
    /// configured, the action runs without extra locking (legacy/unlimited).</summary>
    public async Task<Result<T>> GuardAsync<T>(
        Guid orgId, string meterKey, long increment,
        Func<Task<Result<T>>> action, CancellationToken ct = default)
    {
        var probeDecision = await DecideAsync(orgId, meterKey, increment, ct);
        if (probeDecision.IsFailure) return Result<T>.Fail(probeDecision.Error);
        if (probeDecision.Value.Limit is null)
            return probeDecision.Value.Allowed ? await action() : Result<T>.Fail(Errors.Conflict(probeDecision.Value.Reason));

        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await locks.AcquireAsync(orgId, ct);
        var decision = (await DecideAsync(orgId, meterKey, increment, ct)).Value;
        if (!decision.Allowed) return Result<T>.Fail(Errors.Conflict(decision.Reason));
        var result = await action();
        if (result.IsSuccess) await tx.CommitAsync(ct);
        return result;
    }

    public async Task<Result> GuardAsync(
        Guid orgId, string meterKey, long increment,
        Func<Task<Result>> action, CancellationToken ct = default)
    {
        // G06: the non-generic path carries no value, so bridge with a non-null
        // sentinel — Result<T>.Ok rejects null and would 500 every success path.
        var guarded = await GuardAsync<object>(orgId, meterKey, increment,
            async () => { var r = await action(); return r.IsSuccess ? Result<object>.Ok(new object()) : Result<object>.Fail(r.Error!); }, ct);
        return guarded.IsSuccess ? Result.Ok() : Result.Fail(guarded.Error!);
    }

    public async Task<Result<QuotaSnapshot>> GetSnapshotAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<QuotaSnapshot>.Fail(Errors.Forbidden());
        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        var current = rows.OrderByDescending(s => s.Revision).FirstOrDefault();
        var gate = EvaluateStatus(current, clock.UtcNow);
        var meters = new List<QuotaMeterRow>();
        foreach (var meter in new[] { MeterMembers, MeterBranches, MeterStorage })
        {
            var used = await CurrentForAsync(ctx.OrgId, meter, ct);
            var limit = LimitFor(current, meter);
            var status = !gate.Allowed ? "inactive"
                : limit is null ? "unlimited"
                : used >= limit ? "limit-reached"
                : used >= (long)Math.Floor(limit.Value * 0.8m) ? "approaching"
                : "ok";
            meters.Add(new QuotaMeterRow(meter, used, limit,
                limit is null ? null : Math.Max(0, limit.Value - used), status));
        }
        return Result<QuotaSnapshot>.Ok(new QuotaSnapshot(
            current?.Status ?? "None", gate.Allowed ? null : gate.Reason, meters));
    }
}
