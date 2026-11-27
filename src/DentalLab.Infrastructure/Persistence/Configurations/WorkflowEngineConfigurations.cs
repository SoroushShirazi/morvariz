// 2026-11-12: workflow engine persistence. Schema `workflow`, tenant-owned rows,
// no cross-schema FKs (ADR-0008); references are re-checked by the service.

using DentalLab.Domain.Workflows;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class WorkflowDefinitionConfiguration : IEntityTypeConfiguration<WorkflowDefinition>
{
    public void Configure(EntityTypeBuilder<WorkflowDefinition> b)
    {
        b.ToTable("WorkflowDefinitions", "workflow");
        b.HasKey(x => x.WorkflowDefinitionId);
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Category).HasMaxLength(64).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_WorkflowDefinition_Org_Name");
        b.HasIndex(x => new { x.OrgId, x.IsActive, x.UpdatedAtUtc }).HasDatabaseName("IX_WorkflowDefinition_Org_Active_Updated");
    }
}

public sealed class WorkflowVersionConfiguration : IEntityTypeConfiguration<WorkflowVersion>
{
    public void Configure(EntityTypeBuilder<WorkflowVersion> b)
    {
        b.ToTable("WorkflowVersions", "workflow");
        b.HasKey(x => x.WorkflowVersionId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ChangeSummary).HasMaxLength(400);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.WorkflowDefinitionId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_WorkflowVersion_Org_Definition_Number");
        b.HasIndex(x => new { x.OrgId, x.WorkflowDefinitionId, x.Status })
            .HasDatabaseName("IX_WorkflowVersion_Org_Definition_Status");
    }
}

public sealed class WorkflowStageConfiguration : IEntityTypeConfiguration<WorkflowStage>
{
    public void Configure(EntityTypeBuilder<WorkflowStage> b)
    {
        b.ToTable("WorkflowStages", "workflow");
        b.HasKey(x => x.WorkflowStageId);
        b.Property(x => x.StageKey).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.StageType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.AssignmentMode).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.FormSchemaJson).IsRequired();
        b.Property(x => x.ChecklistJson).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.WorkflowVersionId, x.StageKey }).IsUnique()
            .HasDatabaseName("UX_WorkflowStage_Org_Version_Key");
        b.HasIndex(x => new { x.OrgId, x.WorkflowVersionId, x.SortOrder })
            .HasDatabaseName("IX_WorkflowStage_Org_Version_Order");
    }
}

public sealed class WorkflowTransitionConfiguration : IEntityTypeConfiguration<WorkflowTransition>
{
    public void Configure(EntityTypeBuilder<WorkflowTransition> b)
    {
        b.ToTable("WorkflowTransitions", "workflow");
        b.HasKey(x => x.WorkflowTransitionId);
        b.Property(x => x.Label).HasMaxLength(160);
        b.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ConditionJson).HasMaxLength(2000);
        b.HasIndex(x => new { x.OrgId, x.WorkflowVersionId, x.FromStageId })
            .HasDatabaseName("IX_WorkflowTransition_Org_Version_From");
        b.HasIndex(x => new { x.OrgId, x.WorkflowVersionId, x.ToStageId })
            .HasDatabaseName("IX_WorkflowTransition_Org_Version_To");
    }
}

public sealed class WorkflowInstanceConfiguration : IEntityTypeConfiguration<WorkflowInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowInstance> b)
    {
        b.ToTable("WorkflowInstances", "workflow");
        b.HasKey(x => x.WorkflowInstanceId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CancelReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_WorkflowInstance_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.Status, x.StartedAtUtc }).HasDatabaseName("IX_WorkflowInstance_Org_Status_Started");
        b.HasIndex(x => new { x.OrgId, x.WorkflowVersionId }).HasDatabaseName("IX_WorkflowInstance_Org_Version");
    }
}

public sealed class WorkflowStageInstanceConfiguration : IEntityTypeConfiguration<WorkflowStageInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowStageInstance> b)
    {
        b.ToTable("WorkflowStageInstances", "workflow");
        b.HasKey(x => x.WorkflowStageInstanceId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Outcome).HasMaxLength(40);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.WorkflowInstanceId, x.Status })
            .HasDatabaseName("IX_WorkflowStageInstance_Org_Instance_Status");
        b.HasIndex(x => new { x.OrgId, x.ForkStageInstanceId })
            .HasDatabaseName("IX_WorkflowStageInstance_Org_Fork");
    }
}

public sealed class WorkflowTaskConfiguration : IEntityTypeConfiguration<WorkflowTask>
{
    public void Configure(EntityTypeBuilder<WorkflowTask> b)
    {
        b.ToTable("WorkflowTasks", "workflow");
        b.HasKey(x => x.WorkflowTaskId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.AssignmentMode).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Outcome).HasMaxLength(40);
        b.Property(x => x.BlockReason).HasMaxLength(1000);
        b.Property(x => x.FormDataJson).IsRequired();
        b.Property(x => x.ChecklistStateJson).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.AssignedMembershipId, x.Status, x.DueAtUtc })
            .HasDatabaseName("IX_WorkflowTask_Org_Assignee_Status_Due");
        b.HasIndex(x => new { x.OrgId, x.AssignedOrgUnitId, x.Status })
            .HasDatabaseName("IX_WorkflowTask_Org_Unit_Status");
        b.HasIndex(x => new { x.OrgId, x.WorkflowInstanceId })
            .HasDatabaseName("IX_WorkflowTask_Org_Instance");
        b.HasIndex(x => new { x.OrgId, x.Status, x.DueAtUtc })
            .HasDatabaseName("IX_WorkflowTask_Org_Status_Due");
    }
}

public sealed class WorkflowTaskAssignmentConfiguration : IEntityTypeConfiguration<WorkflowTaskAssignment>
{
    public void Configure(EntityTypeBuilder<WorkflowTaskAssignment> b)
    {
        b.ToTable("WorkflowTaskAssignments", "workflow");
        b.HasKey(x => x.WorkflowTaskAssignmentId);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.WorkflowTaskId, x.AssignedAtUtc })
            .HasDatabaseName("IX_WorkflowTaskAssignment_Org_Task_At");
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.UnassignedAtUtc })
            .HasDatabaseName("IX_WorkflowTaskAssignment_Org_Member_Active");
    }
}

public sealed class WorkflowTransitionHistoryConfiguration : IEntityTypeConfiguration<WorkflowTransitionHistory>
{
    public void Configure(EntityTypeBuilder<WorkflowTransitionHistory> b)
    {
        b.ToTable("WorkflowTransitionHistories", "workflow");
        b.HasKey(x => x.WorkflowTransitionHistoryId);
        b.Property(x => x.Action).HasMaxLength(40).IsRequired();
        b.Property(x => x.Outcome).HasMaxLength(40);
        b.Property(x => x.Note).HasMaxLength(2000);
        b.HasIndex(x => new { x.OrgId, x.WorkflowInstanceId, x.CreatedAtUtc })
            .HasDatabaseName("IX_WorkflowTransitionHistory_Org_Instance_At");
    }
}
