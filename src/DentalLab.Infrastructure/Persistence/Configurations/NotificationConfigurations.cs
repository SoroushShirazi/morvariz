// B68: notification mappings. Dedicated schema, no cross-schema FKs (ADR-0008).
// The dedupe unique index is the duplicate-delivery backstop; the recipient/time
// index serves the inbox list (newest first per recipient).

using DentalLab.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("Notifications", "notifications");
        b.HasKey(x => x.NotificationId);
        b.Property(x => x.EventType).HasMaxLength(60).IsRequired();
        b.Property(x => x.Category).HasMaxLength(30).IsRequired();
        b.Property(x => x.ResourceType).HasMaxLength(30);
        b.Property(x => x.DedupeKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.DedupeKey })
            .IsUnique().HasDatabaseName("UX_Notification_Org_Dedupe");
        b.HasIndex(x => new { x.OrgId, x.RecipientUserId, x.CreatedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_Notification_Recipient_Time");
        b.HasIndex(x => new { x.OrgId, x.RecipientUserId, x.ReadAtUtc, x.CreatedAtUtc })
            .HasDatabaseName("IX_Notification_Recipient_Read_Time");
    }
}
