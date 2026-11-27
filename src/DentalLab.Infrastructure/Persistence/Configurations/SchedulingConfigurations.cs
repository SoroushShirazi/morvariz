// Phase 30: scheduling persistence. Plans own versions; versions own immutable
// published allocation snapshots.

using DentalLab.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class SchedulePlanConfiguration : IEntityTypeConfiguration<SchedulePlan>
{
    public void Configure(EntityTypeBuilder<SchedulePlan> b)
    {
        b.ToTable("SchedulePlans", "scheduling");
        b.HasKey(x => x.PlanId);
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.UpdatedAtUtc }).HasDatabaseName("IX_SchedulePlan_Org_Updated");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_SchedulePlan_Org_Status");
    }
}

public sealed class ScheduleVersionConfiguration : IEntityTypeConfiguration<ScheduleVersion>
{
    public void Configure(EntityTypeBuilder<ScheduleVersion> b)
    {
        b.ToTable("ScheduleVersions", "scheduling");
        b.HasKey(x => x.VersionId);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Workdays).HasMaxLength(20).IsRequired();
        b.Property(x => x.SolverStatus).HasMaxLength(40).IsRequired();
        b.Property(x => x.AlgorithmVersion).HasMaxLength(60).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.ResultJson).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.PlanId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_ScheduleVersion_Org_Plan_Number");
    }
}

public sealed class ScheduleAllocationConfiguration : IEntityTypeConfiguration<ScheduleAllocation>
{
    public void Configure(EntityTypeBuilder<ScheduleAllocation> b)
    {
        b.ToTable("ScheduleAllocations", "scheduling");
        b.HasKey(x => x.AllocationId);
        b.Property(x => x.WorkcellName).HasMaxLength(120).IsRequired();
        b.Property(x => x.DurationSource).HasMaxLength(40).IsRequired();
        b.Property(x => x.ManualReason).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.VersionId, x.StartUtc })
            .HasDatabaseName("IX_ScheduleAllocation_Org_Version_Start");
        b.HasIndex(x => new { x.OrgId, x.WorkcellId, x.StartUtc, x.EndUtc })
            .HasDatabaseName("IX_ScheduleAllocation_Org_Cell_Interval");
    }
}
