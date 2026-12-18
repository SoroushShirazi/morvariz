// Module 05: advanced production optimization persistence. All tables live in
// the existing "scheduling" schema; planning metadata is keyed to existing
// production tasks and never duplicates them.

using DentalLab.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ProductionRoutingConfiguration : IEntityTypeConfiguration<ProductionRouting>
{
    public void Configure(EntityTypeBuilder<ProductionRouting> b)
    {
        b.ToTable("ProductionRoutings", "scheduling");
        b.HasKey(x => x.RoutingId);
        b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProductCategory).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique()
            .HasDatabaseName("UX_ProductionRouting_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.Status, x.UpdatedAtUtc })
            .HasDatabaseName("IX_ProductionRouting_Org_Status_Updated");
    }
}

public sealed class ProductionRoutingVersionConfiguration : IEntityTypeConfiguration<ProductionRoutingVersion>
{
    public void Configure(EntityTypeBuilder<ProductionRoutingVersion> b)
    {
        b.ToTable("ProductionRoutingVersions", "scheduling");
        b.HasKey(x => x.VersionId);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.OperationsJson).IsRequired();
        b.Property(x => x.SnapshotHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.VersionNotes).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.RoutingId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_ProductionRoutingVersion_Org_Routing_Number");
        b.HasIndex(x => new { x.OrgId, x.RoutingId, x.Status })
            .HasDatabaseName("IX_ProductionRoutingVersion_Org_Routing_Status");
    }
}

public sealed class CaseRoutingSnapshotConfiguration : IEntityTypeConfiguration<CaseRoutingSnapshot>
{
    public void Configure(EntityTypeBuilder<CaseRoutingSnapshot> b)
    {
        b.ToTable("CaseRoutingSnapshots", "scheduling");
        b.HasKey(x => x.SnapshotId);
        b.Property(x => x.RoutingCode).HasMaxLength(40).IsRequired();
        b.Property(x => x.RoutingName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProductCategory).HasMaxLength(100).IsRequired();
        b.Property(x => x.SnapshotJson).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId }).IsUnique()
            .HasDatabaseName("UX_CaseRoutingSnapshot_Org_Case");
    }
}

public sealed class TaskPlanningDetailConfiguration : IEntityTypeConfiguration<TaskPlanningDetail>
{
    public void Configure(EntityTypeBuilder<TaskPlanningDetail> b)
    {
        b.ToTable("TaskPlanningDetails", "scheduling");
        b.HasKey(x => x.TaskId);
        b.Property(x => x.OperationKey).HasMaxLength(40);
        b.Property(x => x.OperationName).HasMaxLength(200);
        b.Property(x => x.RequiredWorkcellCategory).HasMaxLength(80);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId })
            .HasDatabaseName("IX_TaskPlanningDetail_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.RoutingVersionId })
            .HasDatabaseName("IX_TaskPlanningDetail_Org_RoutingVersion");
    }
}

public sealed class ProductionCalendarConfiguration : IEntityTypeConfiguration<ProductionCalendar>
{
    public void Configure(EntityTypeBuilder<ProductionCalendar> b)
    {
        b.ToTable("ProductionCalendars", "scheduling");
        b.HasKey(x => x.CalendarId);
        b.Property(x => x.ScopeKind).HasMaxLength(24).IsRequired();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.TimeZoneId).HasMaxLength(64).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ScopeKind, x.ScopeId })
            .HasDatabaseName("IX_ProductionCalendar_Org_Scope");
        b.HasIndex(x => new { x.OrgId, x.IsActive })
            .HasDatabaseName("IX_ProductionCalendar_Org_Active");
    }
}

public sealed class CalendarShiftConfiguration : IEntityTypeConfiguration<CalendarShift>
{
    public void Configure(EntityTypeBuilder<CalendarShift> b)
    {
        b.ToTable("CalendarShifts", "scheduling");
        b.HasKey(x => x.ShiftId);
        b.HasIndex(x => new { x.OrgId, x.CalendarId, x.DayOfWeek })
            .HasDatabaseName("IX_CalendarShift_Org_Calendar_Day");
    }
}

public sealed class CalendarExceptionConfiguration : IEntityTypeConfiguration<CalendarException>
{
    public void Configure(EntityTypeBuilder<CalendarException> b)
    {
        b.ToTable("CalendarExceptions", "scheduling");
        b.HasKey(x => x.ExceptionId);
        b.Property(x => x.Kind).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(200);
        b.HasIndex(x => new { x.OrgId, x.CalendarId, x.Date }).IsUnique()
            .HasDatabaseName("UX_CalendarException_Org_Calendar_Date");
    }
}

public sealed class ResourceUnavailabilityConfiguration : IEntityTypeConfiguration<ResourceUnavailability>
{
    public void Configure(EntityTypeBuilder<ResourceUnavailability> b)
    {
        b.ToTable("ResourceUnavailability", "scheduling");
        b.HasKey(x => x.BlockId);
        b.Property(x => x.ResourceKind).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ResourceKind, x.ResourceId, x.StartUtc })
            .HasDatabaseName("IX_ResourceUnavailability_Org_Resource_Start");
    }
}

public sealed class WorkcellProfileConfiguration : IEntityTypeConfiguration<WorkcellProfile>
{
    public void Configure(EntityTypeBuilder<WorkcellProfile> b)
    {
        b.ToTable("WorkcellProfiles", "scheduling");
        b.HasKey(x => x.WorkcellId);
        b.Property(x => x.CapacityUnit).HasMaxLength(40).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class OptimizationRunConfiguration : IEntityTypeConfiguration<OptimizationRun>
{
    public void Configure(EntityTypeBuilder<OptimizationRun> b)
    {
        b.ToTable("OptimizationRuns", "scheduling");
        b.HasKey(x => x.RunId);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.AlgorithmName).HasMaxLength(80).IsRequired();
        b.Property(x => x.AlgorithmVersion).HasMaxLength(40).IsRequired();
        b.Property(x => x.PriorityPolicy).HasMaxLength(32).IsRequired();
        b.Property(x => x.InputHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.InputJson).IsRequired();
        b.Property(x => x.ConstraintsJson).IsRequired();
        b.Property(x => x.WeightsJson).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        b.Property(x => x.ErrorCode).HasMaxLength(64);
        b.Property(x => x.ErrorMessage).HasMaxLength(1000);
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc })
            .HasDatabaseName("IX_OptimizationRun_Org_Created");
        b.HasIndex(x => new { x.OrgId, x.Status })
            .HasDatabaseName("IX_OptimizationRun_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey })
            .IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("UX_OptimizationRun_Org_Idempotency");
    }
}

public sealed class ProductionScheduleActivationConfiguration : IEntityTypeConfiguration<ProductionScheduleActivation>
{
    public void Configure(EntityTypeBuilder<ProductionScheduleActivation> b)
    {
        b.ToTable("ProductionScheduleActivations", "scheduling");
        b.HasKey(x => new { x.OrgId, x.BranchKey });
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class OptimizationSimulationConfiguration : IEntityTypeConfiguration<OptimizationSimulation>
{
    public void Configure(EntityTypeBuilder<OptimizationSimulation> b)
    {
        b.ToTable("OptimizationSimulations", "scheduling");
        b.HasKey(x => x.SimulationId);
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.ScenarioType).HasMaxLength(40).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.InputHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ScenarioJson).IsRequired();
        b.Property(x => x.InputJson).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc })
            .HasDatabaseName("IX_OptimizationSimulation_Org_Created");
    }
}
