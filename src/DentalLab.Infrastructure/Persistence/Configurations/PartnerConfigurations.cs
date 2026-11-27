// Batch93: partner tables (integration schema, same tenant boundary).

using DentalLab.Domain.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class PartnerApplicationConfiguration : IEntityTypeConfiguration<PartnerApplication>
{
    public void Configure(EntityTypeBuilder<PartnerApplication> b)
    {
        b.ToTable("PartnerApplications", "integration");
        b.HasKey(x => x.PartnerId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.ApplicationName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Contact).HasMaxLength(200);
        b.Property(x => x.Documentation).HasMaxLength(2000);
        b.Property(x => x.ApprovedScopes).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(32).IsRequired();
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).HasDatabaseName("IX_Partner_Org_Name");
    }
}

public sealed class PartnerCredentialConfiguration : IEntityTypeConfiguration<PartnerCredential>
{
    public void Configure(EntityTypeBuilder<PartnerCredential> b)
    {
        b.ToTable("PartnerCredentials", "integration");
        b.HasKey(x => x.CredentialId);
        b.Property(x => x.KeyHash).HasMaxLength(128).IsRequired();
        b.Property(x => x.KeyPrefix).HasMaxLength(16).IsRequired();
        b.Property(x => x.Label).HasMaxLength(100).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.KeyHash).IsUnique().HasDatabaseName("UX_PartnerCredential_Hash");
        b.HasIndex(x => x.KeyPrefix).HasDatabaseName("IX_PartnerCredential_Prefix");
        b.HasIndex(x => new { x.OrgId, x.PartnerId }).HasDatabaseName("IX_PartnerCredential_Org_Partner");
    }
}

public sealed class WebhookSubscriptionConfiguration : IEntityTypeConfiguration<WebhookSubscription>
{
    public void Configure(EntityTypeBuilder<WebhookSubscription> b)
    {
        b.ToTable("WebhookSubscriptions", "integration");
        b.HasKey(x => x.SubscriptionId);
        b.Property(x => x.EventType).HasMaxLength(64).IsRequired();
        b.Property(x => x.SchemaVersion).HasMaxLength(16).IsRequired();
        b.Property(x => x.CallbackUrl).HasMaxLength(1000).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EventType }).HasDatabaseName("IX_WebhookSub_Org_Event");
        b.HasIndex(x => new { x.OrgId, x.PartnerId }).HasDatabaseName("IX_WebhookSub_Org_Partner");
    }
}

public sealed class WebhookDeliveryConfiguration : IEntityTypeConfiguration<WebhookDelivery>
{
    public void Configure(EntityTypeBuilder<WebhookDelivery> b)
    {
        b.ToTable("WebhookDeliveries", "integration");
        b.HasKey(x => x.DeliveryId);
        b.Property(x => x.EventId).HasMaxLength(200).IsRequired();
        b.Property(x => x.EventType).HasMaxLength(64).IsRequired();
        b.Property(x => x.SchemaVersion).HasMaxLength(16).IsRequired();
        b.Property(x => x.ResourceRef).HasMaxLength(200).IsRequired();
        b.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasMaxLength(32).IsRequired();
        b.Property(x => x.LastError).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.SubscriptionId, x.EventId }).IsUnique()
            .HasDatabaseName("UX_Delivery_Org_Sub_Event");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Delivery_Org_Status");
        // M136: cross-org due poll (ListDueAcrossOrgsAsync) filters Status IN
        // (Pending, Failed) + NextAttemptUtc with no OrgId predicate, ordered by
        // CreatedAtUtc. IX_Delivery_Org_Status cannot serve it (OrgId leads).
        b.HasIndex(x => new { x.Status, x.NextAttemptUtc, x.CreatedAtUtc })
            .HasDatabaseName("IX_WebhookDelivery_Status_NextAttempt");
    }
}

public sealed class PartnerCallbackConfiguration : IEntityTypeConfiguration<PartnerCallbackLog>
{
    public void Configure(EntityTypeBuilder<PartnerCallbackLog> b)
    {
        b.ToTable("PartnerCallbacks", "integration");
        b.HasKey(x => x.CallbackId);
        b.Property(x => x.Kind).HasMaxLength(64).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        b.Property(x => x.ValidationResult).HasMaxLength(64).IsRequired();
        b.Property(x => x.Action).HasMaxLength(200);
        b.HasIndex(x => new { x.OrgId, x.PartnerId, x.IdempotencyKey }).IsUnique()
            .HasDatabaseName("UX_Callback_Org_Partner_Key");
    }
}

// Feature 46: per-attempt delivery history (append-only) and redacted
// operational integration activity (bounded reads, retention-pruned).
public sealed class WebhookDeliveryAttemptConfiguration : IEntityTypeConfiguration<WebhookDeliveryAttempt>
{
    public void Configure(EntityTypeBuilder<WebhookDeliveryAttempt> b)
    {
        b.ToTable("WebhookDeliveryAttempts", "integration");
        b.HasKey(x => x.AttemptId);
        b.Property(x => x.Outcome).HasMaxLength(16).IsRequired();
        b.Property(x => x.FailureCategory).HasMaxLength(32);
        b.Property(x => x.Error).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.DeliveryId, x.AttemptNumber }).IsUnique()
            .HasDatabaseName("UX_DeliveryAttempt_Delivery_Number");
        b.HasIndex(x => new { x.OrgId, x.DeliveryId }).HasDatabaseName("IX_DeliveryAttempt_Org_Delivery");
    }
}

public sealed class IntegrationActivityConfiguration : IEntityTypeConfiguration<IntegrationActivity>
{
    public void Configure(EntityTypeBuilder<IntegrationActivity> b)
    {
        b.ToTable("IntegrationActivities", "integration");
        b.HasKey(x => x.ActivityId);
        b.Property(x => x.Kind).HasMaxLength(32).IsRequired();
        b.Property(x => x.Endpoint).HasMaxLength(200);
        b.Property(x => x.Method).HasMaxLength(8);
        b.Property(x => x.Outcome).HasMaxLength(16).IsRequired();
        b.Property(x => x.ErrorCategory).HasMaxLength(32);
        b.Property(x => x.CorrelationId).HasMaxLength(64);
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc }).HasDatabaseName("IX_IntegrationActivity_Org_Time");
        b.HasIndex(x => new { x.OrgId, x.PartnerId, x.CreatedAtUtc }).HasDatabaseName("IX_IntegrationActivity_Org_Partner_Time");
    }
}
