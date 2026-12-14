// Feature 45: honest revenue reporting. "Contracted monthly" is derived from
// the price snapshot on the current subscription (Yearly / 12) and is NOT
// recognized revenue. "Collected" is the sum of succeeded provider payment
// records, per currency; currencies are never converted or mixed.

using DentalLab.Application.Identity;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Saas;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Saas;

public sealed record CurrencyAmount(string Currency, decimal Amount);

public sealed record RevenueSummary(
    IReadOnlyList<CurrencyAmount> ContractedMonthly,
    IReadOnlyList<CurrencyAmount> Collected,
    int ActiveSubscriptions, int Trialing, int PastDue, int CancelledOrExpired,
    string Basis, string Note);

public sealed class SaasRevenueService(
    ISaasSubscriptionStore subscriptions,
    ISaasPaymentStore payments,
    SaasPlatformAccess platform)
{
    private const string NoteText =
        "Contracted monthly value is derived from stored price snapshots, not recognized revenue. " +
        "Collected is the sum of succeeded payment records per currency. Currencies are never converted.";

    public async Task<Result<RevenueSummary>> OrgAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<RevenueSummary>.Fail(Errors.Forbidden());
        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        var current = rows.OrderByDescending(r => r.Revision).FirstOrDefault();
        // Local name must not shadow the injected store: `payments` on the right
        // side otherwise resolves to the variable being declared (CS0841).
        var paymentRows = await payments.ListByOrgAsync(ctx.OrgId, 500, ct);
        return Result<RevenueSummary>.Ok(Build(
            current is null ? [] : [current], paymentRows));
    }

    public async Task<Result<RevenueSummary>> PlatformAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var operator_ = await platform.ResolveAsync(ctx.UserId, ct);
        if (!operator_.IsPlatformAdmin) return Result<RevenueSummary>.Fail(Errors.Forbidden());
        var current = await subscriptions.ListCurrentAsync(1000, ct);
        var paymentRows = await payments.ListAllAsync(2000, ct);
        return Result<RevenueSummary>.Ok(Build(current, paymentRows));
    }

    private static RevenueSummary Build(
        IReadOnlyList<SaasSubscription> current, IReadOnlyList<SaasPaymentRecord> paymentRows)
    {
        var contracted = current
            .Where(s => SaasSubscriptionStatus.IsUsable(s.Status) && s.PriceAmount is not null && s.Currency is not null)
            .GroupBy(s => s.Currency!, StringComparer.Ordinal)
            .Select(g => new CurrencyAmount(g.Key, Round(g.Sum(s =>
                s.BillingInterval == SaasBillingIntervals.Yearly ? (s.PriceAmount ?? 0m) / 12m : (s.PriceAmount ?? 0m)))))
            .OrderBy(x => x.Currency, StringComparer.Ordinal)
            .ToList();
        var collected = paymentRows
            .Where(p => p.Status == SaasPaymentStatus.Succeeded)
            .GroupBy(p => p.Currency, StringComparer.Ordinal)
            .Select(g => new CurrencyAmount(g.Key, Round(g.Sum(p => p.Amount))))
            .OrderBy(x => x.Currency, StringComparer.Ordinal)
            .ToList();
        return new RevenueSummary(
            contracted, collected,
            current.Count(s => s.Status == SaasSubscriptionStatus.Active),
            current.Count(s => s.Status == SaasSubscriptionStatus.Trialing),
            current.Count(s => s.Status == SaasSubscriptionStatus.PastDue),
            current.Count(s => s.Status is SaasSubscriptionStatus.Cancelled or SaasSubscriptionStatus.Expired),
            "current price snapshots + succeeded payment records",
            NoteText);
    }

    private static decimal Round(decimal value) =>
        Math.Round(value, 4, MidpointRounding.AwayFromZero);
}
