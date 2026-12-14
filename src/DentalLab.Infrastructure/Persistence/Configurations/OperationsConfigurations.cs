// M03 foundation: EF mappings. Sequential Guids (A1), UTC datetime2, tenant predicate support,
// filtered indexes for relay/runner polling. No cross-schema FKs exist (ADR-0008) — grep-tested.

using DentalLab.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> b)
    {
        b.ToTable("OutboxMessages", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.EventName).HasMaxLength(200).IsRequired();
        b.Property(x => x.EventClrType).HasMaxLength(500).IsRequired();
        b.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.LastError).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.EventId).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.DispatchedAtUtc, x.NextAttemptUtc, x.CreatedAtUtc })
            .HasFilter("[DispatchedAtUtc] IS NULL AND [IsDeadLetter] = 0")
            .HasDatabaseName("IX_Outbox_Pending");
    }
}

public sealed class JobQueueItemConfiguration : IEntityTypeConfiguration<JobQueueItem>
{
    public void Configure(EntityTypeBuilder<JobQueueItem> b)
    {
        b.ToTable("JobQueueItems", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.JobType).HasMaxLength(200).IsRequired();
        b.Property(x => x.PayloadJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ActorKind).HasMaxLength(50).IsRequired();
        b.Property(x => x.ActorId).HasMaxLength(200);
        b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.LastError).HasMaxLength(2000);
        b.Property(x => x.Priority).HasDefaultValue(DeliveryQueueDefaults.Priority);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.State, x.NextAttemptUtc, x.NotBeforeUtc })
            .HasDatabaseName("IX_Jobs_Due");
        b.HasIndex(x => new { x.TenantId, x.State, x.Priority, x.CreatedAtUtc })
            .HasDatabaseName("IX_Jobs_Priority");
    }
}

/// <summary>Shared default so every producer (delivery or operational) drains
/// in the same neutral band unless it opts into Critical/Bulk explicitly.</summary>
public static class DeliveryQueueDefaults
{
    public const int Priority = 50;
}

public sealed class DeliveryLogConfiguration : IEntityTypeConfiguration<DeliveryLog>
{
    public void Configure(EntityTypeBuilder<DeliveryLog> b)
    {
        b.ToTable("DeliveryLogs", "platform");
        b.HasKey(x => x.MessageId);
        b.Property(x => x.Channel).HasMaxLength(16).IsRequired();
        b.Property(x => x.TemplateKey).HasMaxLength(64).IsRequired();
        b.Property(x => x.RecipientHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.Outcome).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.Channel, x.RecipientHash, x.SentAtUtc })
            .HasDatabaseName("IX_Delivery_Throttle");
        b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc })
            .HasDatabaseName("IX_Delivery_Tenant_Created");
    }
}

/// <summary>Current state of one send intent. The job row remains the durable
/// work item; this row is the business-readable state machine (and survives
/// payload redaction, which erases secrets from the job row).</summary>
public sealed class DeliveryMessageConfiguration : IEntityTypeConfiguration<DeliveryMessage>
{
    public void Configure(EntityTypeBuilder<DeliveryMessage> b)
    {
        b.ToTable("DeliveryMessages", "platform");
        b.HasKey(x => x.MessageId);
        b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.TemplateKey).HasMaxLength(64).IsRequired();
        b.Property(x => x.RecipientHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.Provider).HasMaxLength(32);
        b.Property(x => x.ProviderMessageId).HasMaxLength(128);
        b.Property(x => x.FailureCode).HasMaxLength(64);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc })
            .HasDatabaseName("IX_DeliveryMessages_Tenant_Created");
        b.HasIndex(x => new { x.State, x.UpdatedAtUtc })
            .HasDatabaseName("IX_DeliveryMessages_State_Updated");
        b.HasIndex(x => new { x.Provider, x.ProviderMessageId })
            .HasFilter("[ProviderMessageId] IS NOT NULL")
            .HasDatabaseName("IX_DeliveryMessages_Provider_Message");
    }
}

/// <summary>Append-only provider receipt; unique per provider event so a
/// webhook retry can never double-apply a bounce or complaint.</summary>
public sealed class DeliveryReceiptConfiguration : IEntityTypeConfiguration<DeliveryReceipt>
{
    public void Configure(EntityTypeBuilder<DeliveryReceipt> b)
    {
        b.ToTable("DeliveryReceipts", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        b.Property(x => x.ProviderEventId).HasMaxLength(128).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.ReasonCode).HasMaxLength(64);
        b.HasIndex(x => new { x.Provider, x.ProviderEventId }).IsUnique()
            .HasDatabaseName("IX_DeliveryReceipts_Provider_Event");
        b.HasIndex(x => new { x.MessageId, x.OccurredAtUtc })
            .HasDatabaseName("IX_DeliveryReceipts_Message_Occurred");
    }
}

/// <summary>Global channel+recipient-hash suppression. No raw address is
/// stored; the hash matches DeliveryMessages/DeliveryLogs.</summary>
public sealed class DeliverySuppressionConfiguration : IEntityTypeConfiguration<DeliverySuppression>
{
    public void Configure(EntityTypeBuilder<DeliverySuppression> b)
    {
        b.ToTable("DeliverySuppressions", "platform");
        b.HasKey(x => x.Id);
        b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.RecipientHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ReasonCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.Channel, x.RecipientHash }).IsUnique()
            .HasDatabaseName("IX_DeliverySuppressions_Channel_Recipient");
        b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc })
            .HasDatabaseName("IX_DeliverySuppressions_Tenant_Created");
    }
}
