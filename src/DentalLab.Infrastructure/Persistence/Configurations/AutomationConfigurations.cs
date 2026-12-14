// Phase 28: automation persistence. All tables are tenant-owned; no cross-schema
// foreign keys, consistent with ADR-0008.

using DentalLab.Domain.Automation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class AutomationDefinitionConfiguration : IEntityTypeConfiguration<AutomationDefinition>
{
    public void Configure(EntityTypeBuilder<AutomationDefinition> b)
    {
        b.ToTable("AutomationDefinitions", "automation");
        b.HasKey(x => x.AutomationId);
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Category).HasMaxLength(64).IsRequired();
        b.Property(x => x.Activation).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.UpdatedAtUtc }).HasDatabaseName("IX_AutomationDefinition_Org_Updated");
        b.HasIndex(x => new { x.OrgId, x.Activation }).HasDatabaseName("IX_AutomationDefinition_Org_Activation");
    }
}

public sealed class AutomationVersionConfiguration : IEntityTypeConfiguration<AutomationVersion>
{
    public void Configure(EntityTypeBuilder<AutomationVersion> b)
    {
        b.ToTable("AutomationVersions", "automation");
        b.HasKey(x => x.VersionId);
        b.Property(x => x.TriggerKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.GraphJson).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ChangeSummary).HasMaxLength(400);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.AutomationId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_AutomationVersion_Org_Automation_Number");
        b.HasIndex(x => new { x.OrgId, x.AutomationId, x.Status }).HasDatabaseName("IX_AutomationVersion_Org_Status");
    }
}

public sealed class AutomationApprovalConfiguration : IEntityTypeConfiguration<AutomationApproval>
{
    public void Configure(EntityTypeBuilder<AutomationApproval> b)
    {
        b.ToTable("AutomationApprovals", "automation");
        b.HasKey(x => x.ApprovalId);
        b.Property(x => x.Decision).HasMaxLength(16).IsRequired();
        b.Property(x => x.Note).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.AutomationId, x.CreatedAtUtc }).HasDatabaseName("IX_AutomationApproval_Org_Automation");
    }
}

public sealed class AutomationExecutionConfiguration : IEntityTypeConfiguration<AutomationExecution>
{
    public void Configure(EntityTypeBuilder<AutomationExecution> b)
    {
        b.ToTable("AutomationExecutions", "automation");
        b.HasKey(x => x.ExecutionId);
        b.Property(x => x.TriggerKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.TriggerKind).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.ErrorCategory).HasMaxLength(40);
        b.Property(x => x.ErrorMessage).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_AutomationExecution_Org_Key");
        b.HasIndex(x => new { x.OrgId, x.AutomationId, x.StartedAtUtc }).HasDatabaseName("IX_AutomationExecution_Org_Automation_Started");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_AutomationExecution_Org_Status");
    }
}

public sealed class AutomationNodeExecutionConfiguration : IEntityTypeConfiguration<AutomationNodeExecution>
{
    public void Configure(EntityTypeBuilder<AutomationNodeExecution> b)
    {
        b.ToTable("AutomationNodeExecutions", "automation");
        b.HasKey(x => x.NodeExecutionId);
        b.Property(x => x.NodeId).HasMaxLength(80).IsRequired();
        b.Property(x => x.NodeType).HasMaxLength(24).IsRequired();
        b.Property(x => x.NodeKey).HasMaxLength(80);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ErrorCategory).HasMaxLength(40);
        b.Property(x => x.ErrorMessage).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.ExecutionId, x.StartedAtUtc }).HasDatabaseName("IX_AutomationNodeExecution_Org_Execution");
    }
}

public sealed class AutomationScheduleConfiguration : IEntityTypeConfiguration<AutomationSchedule>
{
    public void Configure(EntityTypeBuilder<AutomationSchedule> b)
    {
        b.ToTable("AutomationSchedules", "automation");
        b.HasKey(x => x.ScheduleId);
        b.Property(x => x.Recurrence).HasMaxLength(16).IsRequired();
        b.Property(x => x.TimeOfDay).HasMaxLength(5).IsRequired();
        b.Property(x => x.Weekday).HasMaxLength(12);
        b.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.Enabled, x.NextRunUtc }).HasDatabaseName("IX_AutomationSchedule_Due");
        b.HasIndex(x => new { x.OrgId, x.AutomationId }).HasDatabaseName("IX_AutomationSchedule_Org_Automation");
    }
}
