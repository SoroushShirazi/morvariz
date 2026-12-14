// Batch96: SaaS control-plane tables (saas schema, same tenant boundary).
// No cross-schema FKs by repo rule; OrgId references are logical (the
// Organization aggregate stays authoritative in org schema).

using DentalLab.Domain.Saas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class TenantRegistryConfiguration : IEntityTypeConfiguration<TenantRegistry>
{
    public void Configure(EntityTypeBuilder<TenantRegistry> b)
    {
        b.ToTable("TenantRegistries", "saas");
        b.HasKey(x => x.OrgId);
        b.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProvisioningState).HasMaxLength(32).IsRequired();
        b.Property(x => x.LifecycleState).HasMaxLength(32).IsRequired();
        b.Property(x => x.ServiceStatus).HasMaxLength(32).IsRequired();
        b.Property(x => x.OffboardingState).HasMaxLength(32).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class SaasSubscriptionConfiguration : IEntityTypeConfiguration<SaasSubscription>
{
    public void Configure(EntityTypeBuilder<SaasSubscription> b)
    {
        b.ToTable("SaasSubscriptions", "saas");
        b.HasKey(x => x.SubscriptionId);
        b.Property(x => x.PlanCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.Status).HasMaxLength(32).IsRequired();
        b.Property(x => x.ExternalRef).HasMaxLength(200);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.PriceAmount).HasPrecision(19, 4);
        b.Property(x => x.Currency).HasMaxLength(3);
        b.Property(x => x.BillingInterval).HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.ProviderRef).HasMaxLength(200);
        b.HasIndex(x => x.ProviderRef).HasDatabaseName("IX_SaasSubscription_ProviderRef");
        b.HasIndex(x => x.ExternalRef).HasDatabaseName("IX_SaasSubscription_ExternalRef")
            .HasFilter("[ExternalRef] IS NOT NULL");
        b.HasIndex(x => new { x.Status, x.OrgId, x.Revision })
            .HasDatabaseName("IX_SaasSubscription_Status_Org_Revision");
        b.HasIndex(x => new { x.OrgId, x.Revision }).IsUnique()
            .HasDatabaseName("UX_SaasSubscription_Org_Revision");
        b.HasIndex(x => x.OrgId).HasDatabaseName("IX_SaasSubscription_Org");
    }
}

public sealed class EntitlementOverrideConfiguration : IEntityTypeConfiguration<TenantEntitlementOverride>
{
    public void Configure(EntityTypeBuilder<TenantEntitlementOverride> b)
    {
        b.ToTable("EntitlementOverrides", "saas");
        b.HasKey(x => x.OverrideId);
        b.Property(x => x.FeatureKey).HasMaxLength(64).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.FeatureKey }).IsUnique()
            .HasDatabaseName("UX_EntitlementOverride_Org_Feature");
    }
}

public sealed class ExportManifestConfiguration : IEntityTypeConfiguration<TenantExportManifest>
{
    public void Configure(EntityTypeBuilder<TenantExportManifest> b)
    {
        b.ToTable("ExportManifests", "saas");
        b.HasKey(x => x.ExportId);
        b.Property(x => x.Scope).HasMaxLength(64).IsRequired();
        b.Property(x => x.Format).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(32).IsRequired();
        b.Property(x => x.ResultSummary).HasMaxLength(1000);
        b.Property(x => x.IntegrityHash).HasMaxLength(128);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.OrgId).HasDatabaseName("IX_ExportManifest_Org");
    }
}

// Feature 45: commercial price book, billing artifacts and approvals.
public sealed class SaasPlanPriceConfiguration : IEntityTypeConfiguration<SaasPlanPrice>
{
    public void Configure(EntityTypeBuilder<SaasPlanPrice> b)
    {
        b.ToTable("PlanPrices", "saas");
        b.HasKey(x => x.PriceId);
        b.Property(x => x.PlanCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.Interval).HasMaxLength(16).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.RowVersion).IsRowVersion();
        // Non-unique by design: history rows share the (plan, interval,
        // currency) prefix. The single-effective-window invariant lives in
        // PublishPriceAsync (append-only, closes overlapping windows); this
        // index exists so every effective-row read can resolve deterministically
        // with OrderByDescending(EffectiveFromUtc).
        b.HasIndex(x => new { x.PlanCode, x.Interval, x.Currency, x.EffectiveFromUtc })
            .HasDatabaseName("IX_PlanPrice_Plan_Interval_Currency_From");
    }
}

public sealed class SaasBillingIntentConfiguration : IEntityTypeConfiguration<SaasBillingIntent>
{
    public void Configure(EntityTypeBuilder<SaasBillingIntent> b)
    {
        b.ToTable("BillingIntents", "saas");
        b.HasKey(x => x.CheckoutId);
        b.Property(x => x.PlanCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.Interval).HasMaxLength(16).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        b.Property(x => x.ProviderSessionRef).HasMaxLength(200);
        b.Property(x => x.FailureReason).HasMaxLength(500);
        b.Property(x => x.PriceId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc }).HasDatabaseName("IX_BillingIntent_Org_Time");
    }
}

public sealed class SaasPaymentConfiguration : IEntityTypeConfiguration<SaasPaymentRecord>
{
    public void Configure(EntityTypeBuilder<SaasPaymentRecord> b)
    {
        b.ToTable("Payments", "saas");
        b.HasKey(x => x.PaymentId);
        b.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        b.Property(x => x.ProviderPaymentId).HasMaxLength(200);
        b.Property(x => x.Kind).HasMaxLength(16).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OccurredAtUtc }).HasDatabaseName("IX_SaasPayment_Org_Time");
        b.HasIndex(x => x.OccurredAtUtc).HasDatabaseName("IX_SaasPayment_OccurredAt");
        b.HasIndex(x => new { x.Provider, x.ProviderPaymentId }).IsUnique()
            .HasFilter("[ProviderPaymentId] IS NOT NULL")
            .HasDatabaseName("UX_SaasPayment_ProviderRef");
    }
}

public sealed class SaasBillingEventConfiguration : IEntityTypeConfiguration<SaasBillingEvent>
{
    public void Configure(EntityTypeBuilder<SaasBillingEvent> b)
    {
        b.ToTable("BillingEvents", "saas");
        b.HasKey(x => x.EventId);
        b.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        b.Property(x => x.ProviderEventId).HasMaxLength(200).IsRequired();
        b.Property(x => x.EventType).HasMaxLength(64).IsRequired();
        b.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.Error).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        // Exactly-once claim: the serializable webhook transaction inserts the
        // (provider, event) row first, so a concurrent redelivery blocks on,
        // then loses to, this unique index instead of double-applying effects.
        b.HasIndex(x => new { x.Provider, x.ProviderEventId }).IsUnique()
            .HasDatabaseName("UX_BillingEvent_Provider_Event");
        b.HasIndex(x => x.ReceivedAtUtc).HasDatabaseName("IX_BillingEvent_Received");
    }
}

public sealed class SaasPlanChangeRequestConfiguration : IEntityTypeConfiguration<SaasPlanChangeRequest>
{
    public void Configure(EntityTypeBuilder<SaasPlanChangeRequest> b)
    {
        b.ToTable("PlanChangeRequests", "saas");
        b.HasKey(x => x.RequestId);
        b.Property(x => x.FromPlanCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.ToPlanCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.EffectiveMode).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.DecisionNote).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.RequestedAtUtc }).HasDatabaseName("IX_PlanChange_Org_Time");
        b.HasIndex(x => x.Status).HasDatabaseName("IX_PlanChange_Status");
    }
}
