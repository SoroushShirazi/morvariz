// Feature 45: billing/provider and commercial-store contracts. The
// application depends on this seam only; provider-specific code stays in
// Infrastructure. No card data, credentials or provider secrets cross it.

using DentalLab.Domain.Common;
using DentalLab.Domain.Saas;

namespace DentalLab.Application.Saas.Ports;

public interface IPlanPriceStore
{
    Task<List<SaasPlanPrice>> ListAsync(CancellationToken ct = default);
    Task<List<SaasPlanPrice>> ListByPlanAsync(string planCode, CancellationToken ct = default);
    Task<SaasPlanPrice?> FindEffectiveAsync(string planCode, string interval, string currency, DateTimeOffset atUtc, CancellationToken ct = default);
    Task<SaasPlanPrice?> GetAsync(Guid priceId, CancellationToken ct = default);
    Task AddAsync(SaasPlanPrice row, CancellationToken ct = default);
    Task UpdateAsync(SaasPlanPrice row, CancellationToken ct = default);
}

public interface ISaasBillingIntentStore
{
    Task<SaasBillingIntent?> GetAsync(Guid checkoutId, CancellationToken ct = default);
    Task<List<SaasBillingIntent>> ListByOrgAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task AddAsync(SaasBillingIntent row, CancellationToken ct = default);
    Task UpdateAsync(SaasBillingIntent row, CancellationToken ct = default);
}

public interface ISaasPaymentStore
{
    Task<List<SaasPaymentRecord>> ListByOrgAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<List<SaasPaymentRecord>> ListAllAsync(int cap, CancellationToken ct = default);
    Task<SaasPaymentRecord?> FindByProviderPaymentIdAsync(string provider, string providerPaymentId, CancellationToken ct = default);
    Task AddAsync(SaasPaymentRecord row, CancellationToken ct = default);
}

public interface ISaasBillingEventStore
{
    Task<SaasBillingEvent?> GetAsync(string provider, string providerEventId, CancellationToken ct = default);
    Task AddAsync(SaasBillingEvent row, CancellationToken ct = default);
    Task UpdateAsync(SaasBillingEvent row, CancellationToken ct = default);
    Task<List<SaasBillingEvent>> ListRecentAsync(int cap, CancellationToken ct = default);
}

public interface ISaasPlanChangeStore
{
    Task<SaasPlanChangeRequest?> GetAsync(Guid requestId, CancellationToken ct = default);
    Task<List<SaasPlanChangeRequest>> ListByOrgAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<List<SaasPlanChangeRequest>> ListPendingAsync(int cap, CancellationToken ct = default);
    Task<List<SaasPlanChangeRequest>> ListApprovedPeriodEndAsync(int cap, CancellationToken ct = default);
    Task AddAsync(SaasPlanChangeRequest row, CancellationToken ct = default);
    Task UpdateAsync(SaasPlanChangeRequest row, CancellationToken ct = default);
}

/// <summary>Transaction-scoped SQL Server application lock. Held until the
/// surrounding transaction commits/rolls back, so quota check + insert are
/// atomic per organization.</summary>
public interface ISaasQuotaLockStore
{
    Task AcquireAsync(Guid orgId, CancellationToken ct = default);
}

public sealed record BillingCheckoutRequest(
    Guid OrgId, Guid CheckoutId, string PlanCode, string Interval,
    string Currency, decimal Amount, int TrialDays, string CustomerRef);

public sealed record BillingCheckoutSession(
    string ProviderSessionRef, string? CheckoutUrl, bool Simulated);

/// <summary>Verified provider event (signature already checked by the adapter).</summary>
public sealed record BillingWebhookEvent(
    string ProviderEventId, string Type, string DataJson);

public static class BillingEventTypes
{
    public const string CheckoutCompleted = "checkout.completed";
    public const string PaymentFailed = "payment.failed";
    public const string PaymentSucceeded = "payment.succeeded";
    public const string SubscriptionCanceled = "subscription.canceled";
}

public interface IBillingProvider
{
    string Key { get; }

    Task<Result<BillingCheckoutSession>> CreateCheckoutAsync(
        BillingCheckoutRequest request, CancellationToken ct = default);

    /// <summary>Verifies the signature and parses the event. A bad signature is
    /// a validation failure, never a processed event.</summary>
    Task<Result<BillingWebhookEvent>> VerifyAndParseAsync(
        string rawBody, string? signature, CancellationToken ct = default);
}

/// <summary>Deterministic sandbox transport used by tests and the UI demo.
/// It never contacts a payment network and never charges money.</summary>
public interface ISandboxBillingTransport
{
    string Sign(string rawBody);
    string BuildEvent(string eventType, string dataJson, string? eventId = null);
}
