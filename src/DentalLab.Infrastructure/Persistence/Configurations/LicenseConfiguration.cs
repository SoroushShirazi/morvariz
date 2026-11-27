// Licensing: one row per issued license (licensing schema, logical OrgId reference —
// no cross-schema FK by repo rule). LicenseId is unique; (OrgId, Status) serves the
// guard's effective-license lookup. RowVersion is a real rowversion for optimistic
// concurrency on renew/revoke/touch.

using DentalLab.Domain.Licensing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class LicenseConfiguration : IEntityTypeConfiguration<License>
{
    public void Configure(EntityTypeBuilder<License> b)
    {
        b.ToTable("Licenses", "licensing");
        b.HasKey(x => x.LicenseId);
        b.Property(x => x.LicenseId).ValueGeneratedNever();
        b.Property(x => x.DeviceId).HasMaxLength(200);
        b.Property(x => x.PlanCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.FeaturesJson).IsRequired();
        b.Property(x => x.Status).HasMaxLength(32).IsRequired();
        b.Property(x => x.Source).HasMaxLength(16).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.IssuedBy).HasMaxLength(200);
        b.Property(x => x.RevokeReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.LicenseId).IsUnique().HasDatabaseName("UX_License_LicenseId");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_License_Org_Status");
        b.HasIndex(x => x.ExpiresAtUtc).HasDatabaseName("IX_License_ExpiresAt");
    }
}
