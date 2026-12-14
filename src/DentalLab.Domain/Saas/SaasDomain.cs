// Batch96: SaaS control-plane domain. Tenant registry references the
// authoritative Organization (OrgId == tenant); it never duplicates identity.
// Subscriptions keep full revision history; plan catalog is code-defined
// (no prices, no FX, no invented commercial terms); entitlement overrides are
// explicit; export manifests are scoped and never auto-delete.

namespace DentalLab.Domain.Saas;

public static class TenantLifecycle
{
    public const string Requested = "Requested";
    public const string Approved = "Approved";
    public const string Provisioning = "Provisioning";
    public const string Provisioned = "Provisioned";
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string ReactivationPending = "ReactivationPending";
    public const string Offboarding = "Offboarding";
    public const string Archived = "Archived";

    public static readonly string[] All =
    [
        Requested, Approved, Provisioning, Provisioned, Active,
        Suspended, ReactivationPending, Offboarding, Archived
    ];

    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public static class SaasSubscriptionStatus
{
    public const string Draft = "Draft";
    public const string PendingActivation = "PendingActivation";
    public const string Trialing = "Trialing";
    public const string Active = "Active";
    public const string PastDue = "PastDue";
    public const string Suspended = "Suspended";
    public const string CancellationPending = "CancellationPending";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";

    public static readonly string[] All =
    [
        Draft, PendingActivation, Trialing, Active, PastDue, Suspended,
        CancellationPending, Cancelled, Expired
    ];

    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);

    /// <summary>States in which the commercial plan is still usable.</summary>
    public static bool IsUsable(string status) =>
        status is Trialing or Active or PastDue or CancellationPending;
}

public static class SaasBillingIntervals
{
    public const string Monthly = "Monthly";
    public const string Yearly = "Yearly";
    public static readonly string[] All = [Monthly, Yearly];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);

    public static DateTimeOffset AddPeriod(DateTimeOffset from, string interval) =>
        interval == Yearly ? from.AddYears(1) : from.AddMonths(1);
}

public static class SaasBillingIntentStatus
{
    public const string Pending = "Pending";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Expired = "Expired";
    public static readonly string[] All = [Pending, Completed, Failed, Expired];
}

public static class SaasPaymentStatus
{
    public const string Pending = "Pending";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public const string Refunded = "Refunded";
    public static readonly string[] All = [Pending, Succeeded, Failed, Refunded];
}

public static class SaasPaymentKind
{
    public const string Subscription = "Subscription";
    public const string Proration = "Proration";
    public const string Renewal = "Renewal";
}

public static class SaasPlanChangeStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Pending, Approved, Rejected, Cancelled];
}

public static class SaasPlanChangeEffective
{
    public const string Immediate = "Immediate";
    public const string PeriodEnd = "PeriodEnd";
    public static readonly string[] All = [Immediate, PeriodEnd];
}

public static class SaasBillingEventStatus
{
    public const string Processed = "Processed";
    public const string Ignored = "Ignored";
    public const string Failed = "Failed";
}

/// <summary>Commercial price book row. Prices are NEVER invented by code:
/// they are configured by an authorized platform operator with currency,
/// interval, trial/grace policy and resource limits, and become effective at
/// a stated instant. Historical rows are immutable (new rows supersede).</summary>
/// <remarks>Single-effective-window invariant: for any (plan, interval,
/// currency) at most one row satisfies
/// EffectiveFromUtc &lt;= t &lt; (EffectiveToUtc ?? +inf). PublishPriceAsync
/// enforces it by closing every overlapping window and rejecting backdated
/// effective dates (history is append-only). IX_PlanPrice_Plan_Interval_Currency_From
/// is deliberately non-unique (history rows share the key prefix); readers
/// resolve the effective row with OrderByDescending(EffectiveFromUtc),
/// CreatedAtUtc tie-break, never by assuming uniqueness.</remarks>
public sealed class SaasPlanPrice
{
    public Guid PriceId { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public string Interval { get; set; } = SaasBillingIntervals.Monthly;
    public string Currency { get; set; } = "USD";
    public decimal Amount { get; set; }
    public int TrialDays { get; set; }
    public int GraceDays { get; set; }
    public int? MemberLimit { get; set; }
    public int? BranchLimit { get; set; }
    public long? StorageLimitBytes { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Provider-neutral checkout intent. The browser return URL never
/// activates anything: only a verified provider webhook completes it.</summary>
public sealed class SaasBillingIntent
{
    public Guid CheckoutId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public string Interval { get; set; } = SaasBillingIntervals.Monthly;
    public string Currency { get; set; } = "USD";
    public decimal Amount { get; set; }
    public string Status { get; set; } = SaasBillingIntentStatus.Pending;
    public string Provider { get; set; } = "sandbox";
    public string? ProviderSessionRef { get; set; }
    // Commercial snapshot taken at checkout: activation must use the terms the
    // customer accepted, not a price row that may have changed meanwhile.
    public Guid? PriceId { get; set; }
    public int TrialDays { get; set; }
    public int GraceDays { get; set; }
    public int? MemberLimit { get; set; }
    public int? BranchLimit { get; set; }
    public long? StorageLimitBytes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? FailureReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Verified money movement. Amounts are decimal (never floating
/// point); proration rows may be negative credits. No card data is stored.</summary>
public sealed class SaasPaymentRecord
{
    public Guid PaymentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? SubscriptionId { get; set; }
    public Guid? CheckoutId { get; set; }
    public string Provider { get; set; } = "sandbox";
    public string? ProviderPaymentId { get; set; }
    public string Kind { get; set; } = SaasPaymentKind.Subscription;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public string Status { get; set; } = SaasPaymentStatus.Pending;
    public DateTimeOffset OccurredAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Webhook inbox. Provider event ids are unique, so duplicate or
/// replayed events are ignored; handler failures persist as Failed rows (never
/// committed alongside partial business effects) so provider redelivery can
/// retry them to Processed. Concurrent redeliveries serialize on the
/// serializable claim plus UX_BillingEvent_Provider_Event; the loser observes
/// the winner instead of double-applying money effects.</summary>
public sealed class SaasBillingEvent
{
    public Guid EventId { get; set; }
    public string Provider { get; set; } = "sandbox";
    public string ProviderEventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string PayloadHash { get; set; } = string.Empty;
    public string Status { get; set; } = SaasBillingEventStatus.Processed;
    public string? Error { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Plan changes require platform approval when requested by an
/// organization. The approval is a separate, audited decision.</summary>
public sealed class SaasPlanChangeRequest
{
    public Guid RequestId { get; set; }
    public Guid OrgId { get; set; }
    public Guid RequestedByMembershipId { get; set; }
    public string FromPlanCode { get; set; } = string.Empty;
    public string ToPlanCode { get; set; } = string.Empty;
    public string EffectiveMode { get; set; } = SaasPlanChangeEffective.PeriodEnd;
    public string Status { get; set; } = SaasPlanChangeStatus.Pending;
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public string? DecisionNote { get; set; }
    public int? AppliedRevision { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Pure proration math: remaining fraction of the current period
/// times the price difference. Decimal only; 4dp, away-from-zero.</summary>
public static class SaasProration
{
    public static decimal Calculate(
        decimal oldAmount, decimal newAmount,
        DateTimeOffset periodStart, DateTimeOffset periodEnd, DateTimeOffset now)
    {
        var total = (periodEnd - periodStart).TotalSeconds;
        if (total <= 0) return 0m;
        var remaining = Math.Clamp((periodEnd - now).TotalSeconds, 0, total);
        var fraction = (decimal)(remaining / total);
        return Math.Round((newAmount - oldAmount) * fraction, 4,
            MidpointRounding.AwayFromZero);
    }
}

public static class SaasFeatureKeys
{
    public const string Studio = "studio";
    public const string AssetLibrary = "asset.library";
    public const string StudioAdvanced3D = "studio.3d.advanced";
    public const string EnterpriseBranches = "enterprise.branches";
    public const string MultiWarehouse = "inventory.multiwarehouse";
    public const string AnalyticsAdvanced = "analytics.advanced";
    public const string CadCamConnectors = "connectors.cadcam";
    public const string ApiAccess = "api.access";
    public const string Webhooks = "webhooks";
    public const string Quality = "quality";
    public const string Workforce = "workforce";
    public const string ReportingAdvanced = "reporting.advanced";

    public static readonly string[] All =
    [
        Studio, AssetLibrary, StudioAdvanced3D, EnterpriseBranches, MultiWarehouse,
        AnalyticsAdvanced, CadCamConnectors, ApiAccess, Webhooks, Quality, Workforce, ReportingAdvanced
    ];

    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed record SaasPlanDefinition(
    string Code, string DisplayName, string Description, string[] Features);

public static class SaasPlanCatalog
{
    // Code-defined catalog: features only. No prices, no currency, no billing
    // interval, no trial policy — all commercial terms stay unconfigured until
    // an authorized business owner defines them (see pricing-governance doc).
    public static readonly IReadOnlyList<SaasPlanDefinition> All = new List<SaasPlanDefinition>
    {
        new("starter", "Starter",
            "Core laboratory operations for a single site.",
            [SaasFeatureKeys.Studio, SaasFeatureKeys.AssetLibrary, SaasFeatureKeys.Quality,
             SaasFeatureKeys.ApiAccess, SaasFeatureKeys.Webhooks]),
        new("growth", "Growth",
            "Starter plus branches, advanced analytics and workforce.",
            [SaasFeatureKeys.Studio, SaasFeatureKeys.AssetLibrary, SaasFeatureKeys.EnterpriseBranches,
             SaasFeatureKeys.AnalyticsAdvanced, SaasFeatureKeys.ReportingAdvanced,
             SaasFeatureKeys.Quality, SaasFeatureKeys.Workforce,
             SaasFeatureKeys.ApiAccess, SaasFeatureKeys.Webhooks]),
        new("enterprise", "Enterprise",
            "All platform capabilities including advanced 3D, multi-warehouse and CAD/CAM connectors.",
            [SaasFeatureKeys.Studio, SaasFeatureKeys.AssetLibrary, SaasFeatureKeys.StudioAdvanced3D,
             SaasFeatureKeys.EnterpriseBranches, SaasFeatureKeys.MultiWarehouse,
             SaasFeatureKeys.AnalyticsAdvanced, SaasFeatureKeys.CadCamConnectors,
             SaasFeatureKeys.ApiAccess, SaasFeatureKeys.Webhooks,
             SaasFeatureKeys.Quality, SaasFeatureKeys.Workforce, SaasFeatureKeys.ReportingAdvanced]),
    }.AsReadOnly();

    public static SaasPlanDefinition? Find(string code) =>
        All.FirstOrDefault(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Tenant registry row: operational metadata only, keyed by the
/// authoritative OrgId. Never an alternate identity; never customer content.</summary>
public sealed class TenantRegistry
{
    public Guid OrgId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string ProvisioningState { get; set; } = TenantLifecycle.Requested;
    public string LifecycleState { get; set; } = TenantLifecycle.Requested;
    public int ConfigRevision { get; set; } = 1;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ActivatedAtUtc { get; set; }
    public string ServiceStatus { get; set; } = "Provisioning";
    public string OffboardingState { get; set; } = "None";
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Subscription revision: every plan/status change appends a new row
/// with Revision = max+1. The latest revision is current; history is preserved.</summary>
public sealed class SaasSubscription
{
    public Guid SubscriptionId { get; set; }
    public Guid OrgId { get; set; }
    public int Revision { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public string Status { get; set; } = SaasSubscriptionStatus.Draft;
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? EndedAtUtc { get; set; }
    public string? ExternalRef { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }

    // Feature 45: commercial snapshot. Historical revisions keep the terms
    // they were sold under; plan/price edits never rewrite them.
    public decimal? PriceAmount { get; set; }
    public string? Currency { get; set; }
    public string? BillingInterval { get; set; }
    public DateTimeOffset? TrialEndsAtUtc { get; set; }
    public DateTimeOffset? CurrentPeriodStartUtc { get; set; }
    public DateTimeOffset? CurrentPeriodEndUtc { get; set; }
    public bool CancelAtPeriodEnd { get; set; }
    public DateTimeOffset? GraceEndsAtUtc { get; set; }
    public int GraceDays { get; set; }
    public int DunningAttempts { get; set; }
    public int? MemberLimit { get; set; }
    public int? BranchLimit { get; set; }
    public long? StorageLimitBytes { get; set; }
    public string? ProviderRef { get; set; }

    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Explicit tenant-level feature override. Overrides beat the plan;
/// both are beaten by the permission check (commercial access ≠ authorization).</summary>
public sealed class TenantEntitlementOverride
{
    public Guid OverrideId { get; set; }
    public Guid OrgId { get; set; }
    public string FeatureKey { get; set; } = string.Empty;
    public bool Allowed { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class ExportManifestStatus
{
    public const string Requested = "Requested";
    public const string Preparing = "Preparing";
    public const string Ready = "Ready";
    public const string Delivered = "Delivered";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All = [Requested, Preparing, Ready, Delivered, Cancelled];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

/// <summary>Scoped export manifest: what was requested, by whom, and what
/// happened. Never contains another org's data; never triggers deletion.</summary>
public sealed class TenantExportManifest
{
    public Guid ExportId { get; set; }
    public Guid OrgId { get; set; }
    public string Scope { get; set; } = string.Empty;
    public string Format { get; set; } = "json";
    public string Status { get; set; } = ExportManifestStatus.Requested;
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? ResultSummary { get; set; }
    public string? IntegrityHash { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
