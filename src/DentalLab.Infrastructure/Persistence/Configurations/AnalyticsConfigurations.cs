// Batch94: analytics tables (analytics schema, same tenant boundary).

using DentalLab.Domain.Analytics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class SavedReportConfiguration : IEntityTypeConfiguration<SavedReport>
{
    public void Configure(EntityTypeBuilder<SavedReport> b)
    {
        b.ToTable("SavedReports", "analytics");
        b.HasKey(x => x.ReportId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.ReportType).HasMaxLength(32).IsRequired();
        b.Property(x => x.Dimension).HasMaxLength(32);
        b.Property(x => x.FiltersJson).HasMaxLength(2000).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OwnerMembershipId }).HasDatabaseName("IX_SavedReport_Org_Owner");
    }
}

// Feature 44: execution artifacts + schedules (schema `analytics`, additive).
public sealed class ReportRunConfiguration : IEntityTypeConfiguration<ReportRun>
{
    public void Configure(EntityTypeBuilder<ReportRun> b)
    {
        b.ToTable("ReportRuns", "analytics");
        b.HasKey(x => x.RunId);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.Error).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ReportId, x.CreatedAtUtc })
            .HasDatabaseName("IX_ReportRun_Org_Report_Time");
    }
}

public sealed class ReportScheduleConfiguration : IEntityTypeConfiguration<ReportSchedule>
{
    public void Configure(EntityTypeBuilder<ReportSchedule> b)
    {
        b.ToTable("ReportSchedules", "analytics");
        b.HasKey(x => x.ScheduleId);
        b.Property(x => x.Frequency).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.Enabled, x.NextRunAtUtc })
            .HasDatabaseName("IX_ReportSchedule_Enabled_NextRun");
        b.HasIndex(x => new { x.OrgId, x.ReportId })
            .HasDatabaseName("IX_ReportSchedule_Org_Report");
        // Feature 44b single-flight: one subscription per (report, owner).
        // The unique index turns a double-POST race into a catchable
        // conflict; the loser re-reads and updates the winner row.
        b.HasIndex(x => new { x.ReportId, x.OwnerMembershipId })
            .IsUnique()
            .HasDatabaseName("UX_ReportSchedule_Report_Owner");
    }
}
