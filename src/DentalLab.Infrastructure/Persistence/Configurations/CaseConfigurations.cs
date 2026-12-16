// M06: case mappings. Schema `cases`. No cross-schema FKs (ADR-0008):
// clinic/dentist/catalog links are Guid references checked by CaseService (ref-check pattern).

using DentalLab.Domain.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CaseConfiguration : IEntityTypeConfiguration<Case>
{
    public void Configure(EntityTypeBuilder<Case> b)
    {
        b.ToTable("Cases", "cases");
        b.HasKey(x => x.CaseId);
        b.Property(x => x.CaseNumber).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.PatientRef).HasMaxLength(100).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.NumberingSystem).HasMaxLength(16).IsRequired();
        b.Property(x => x.AcceptedSnapshotJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        // Intake idempotency keys are per-org unique (nulls excluded — keyless intakes repeat freely).
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey })
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("UX_Case_Org_Key");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseNumber }).IsUnique().HasDatabaseName("UX_Case_Org_Number");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Case_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).HasDatabaseName("IX_Case_Org_Clinic");
        b.HasIndex(x => new { x.OrgId, x.DueDate }).HasDatabaseName("IX_Case_Org_Due");
        b.HasIndex(x => new { x.OrgId, x.BranchId }).HasDatabaseName("IX_Case_Org_Branch");
    }
}

public sealed class CaseLineConfiguration : IEntityTypeConfiguration<CaseLine>
{
    public void Configure(EntityTypeBuilder<CaseLine> b)
    {
        b.ToTable("CaseLines", "cases");
        b.HasKey(x => x.CaseLineId);
        b.Property(x => x.Tooth).HasMaxLength(8).IsRequired();
        b.Property(x => x.Shade).HasMaxLength(50).IsRequired();
        b.Property(x => x.ShadeSystem).HasMaxLength(32);
        b.Property(x => x.Material).HasMaxLength(100);
        b.Property(x => x.ImplantSystem).HasMaxLength(100);
        b.Property(x => x.ImplantComponentRef).HasMaxLength(100);
        b.Property(x => x.UnitRole).HasMaxLength(32);
        b.HasIndex(x => new { x.OrgId, x.ProsthesisGroupId }).HasDatabaseName("IX_CaseLine_Org_Group");
        b.Property(x => x.SnapshotUnitPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.SnapshotCurrency).HasMaxLength(3);
        b.Property(x => x.SnapshotItemName).HasMaxLength(200);
        b.Property(x => x.SnapshotItemCode).HasMaxLength(32);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_CaseLine_Org_Case");
        // Domain rule "one active line per tooth + catalog item" enforced where races are decided:
        // cancelled lines may repeat a tooth+item, active ones may not (2601/2627 -> 409).
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Tooth, x.CatalogItemId })
            .IsUnique()
            .HasFilter("[Status] = 'Active'")
            .HasDatabaseName("UX_CaseLine_Org_Case_Tooth_Item_Active");
    }
}

public sealed class CaseRevisionConfiguration : IEntityTypeConfiguration<CaseRevision>
{
    public void Configure(EntityTypeBuilder<CaseRevision> b)
    {
        b.ToTable("CaseRevisions", "cases");
        b.HasKey(x => x.CaseRevisionId);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.DiffJson).HasColumnType("nvarchar(max)").IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.RevisionNumber }).IsUnique().HasDatabaseName("UX_CaseRevision_Org_Case_Number");
    }
}

public sealed class CaseEventConfiguration : IEntityTypeConfiguration<CaseEvent>
{
    public void Configure(EntityTypeBuilder<CaseEvent> b)
    {
        b.ToTable("CaseEvents", "cases");
        b.HasKey(x => x.CaseEventId);
        b.Property(x => x.Action).HasMaxLength(200).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.Detail).HasMaxLength(2000);
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_CaseEvent_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.Action, x.CreatedAtUtc })
            .HasDatabaseName("IX_CaseEvent_Org_Action_Time");
    }
}

public sealed class CaseNoteConfiguration : IEntityTypeConfiguration<CaseNote>
{
    public void Configure(EntityTypeBuilder<CaseNote> b)
    {
        b.ToTable("CaseNotes", "cases");
        b.HasKey(x => x.CaseNoteId);
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Kind).HasMaxLength(16).IsRequired().HasDefaultValue("Message");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CreatedAtUtc }).HasDatabaseName("IX_CaseNote_Org_Case_Time");
    }
}

public sealed class DesignApprovalConfiguration : IEntityTypeConfiguration<DesignApproval>
{
    public void Configure(EntityTypeBuilder<DesignApproval> b)
    {
        b.ToTable("DesignApprovals", "cases");
        b.HasKey(x => x.ApprovalId);
        b.Property(x => x.Decision).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CreatedAtUtc }).HasDatabaseName("IX_DesignApproval_Org_Case_Time");
    }
}

public sealed class CaseDesignPinConfiguration : IEntityTypeConfiguration<CaseDesignPin>
{
    public void Configure(EntityTypeBuilder<CaseDesignPin> b)
    {
        b.ToTable("CaseDesignPins", "cases");
        b.HasKey(x => x.PinId);
        b.Property(x => x.RowVersion).IsRowVersion();
        // At most one pin per case: re-pin mutates this row, never adds a second.
        b.HasIndex(x => new { x.OrgId, x.CaseId }).IsUnique().HasDatabaseName("UX_CaseDesignPin_Case");
    }
}

public sealed class DesignRevisionRequestConfiguration : IEntityTypeConfiguration<DesignRevisionRequest>
{
    public void Configure(EntityTypeBuilder<DesignRevisionRequest> b)
    {
        b.ToTable("DesignRevisionRequests", "cases");
        b.HasKey(x => x.RequestId);
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Tooth).HasMaxLength(8);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired().HasDefaultValue("Open");
        b.Property(x => x.ResolutionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CreatedAtUtc }).HasDatabaseName("IX_DesignRevision_Org_Case_Time");
    }
}

public sealed class RestorationDesignConfiguration : IEntityTypeConfiguration<RestorationDesign>
{
    public void Configure(EntityTypeBuilder<RestorationDesign> b)
    {
        b.ToTable("RestorationDesigns", "cases");
        b.HasKey(x => x.DesignId);
        b.Property(x => x.Objective).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Constraints).HasMaxLength(2000).IsRequired();
        b.Property(x => x.HandoffNotes).HasMaxLength(1000).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        // Exactly one design brief per case.
        b.HasIndex(x => new { x.OrgId, x.CaseId }).IsUnique().HasDatabaseName("UX_RestorationDesign_Org_Case");
    }
}

public sealed class RestorationDesignRevisionConfiguration : IEntityTypeConfiguration<RestorationDesignRevision>
{
    public void Configure(EntityTypeBuilder<RestorationDesignRevision> b)
    {
        b.ToTable("RestorationDesignRevisions", "cases");
        b.HasKey(x => x.RevisionId);
        b.Property(x => x.Objective).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Constraints).HasMaxLength(2000).IsRequired();
        b.Property(x => x.HandoffNotes).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ChangeSummary).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.DesignId, x.RevisionNumber }).IsUnique()
            .HasDatabaseName("UX_RestorationDesignRevision_Org_Design_Number");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CreatedAtUtc })
            .HasDatabaseName("IX_RestorationDesignRevision_Org_Case_Time");
    }
}

public sealed class ProductionTaskConfiguration : IEntityTypeConfiguration<ProductionTask>
{
    public void Configure(EntityTypeBuilder<ProductionTask> b)
    {
        b.ToTable("ProductionTasks", "cases");
        b.HasKey(x => x.TaskId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ParentTaskId);
        b.HasIndex(x => new { x.OrgId, x.ParentTaskId }).HasDatabaseName("IX_ProductionTask_Org_Parent");
        b.Property(x => x.StatusNote).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status })
            .HasDatabaseName("IX_ProductionTask_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.AssignedMembershipId, x.Status })
            .HasDatabaseName("IX_ProductionTask_Org_Assignee_Status");
        b.HasIndex(x => new { x.OrgId, x.Status, x.CreatedAtUtc })
            .HasDatabaseName("IX_ProductionTask_Org_Status_Created");
        b.HasIndex(x => new { x.OrgId, x.CompletedAtUtc })
            .HasDatabaseName("IX_ProductionTask_Org_Completed");
    }
}

public sealed class TaskChecklistItemConfiguration : IEntityTypeConfiguration<TaskChecklistItem>
{
    public void Configure(EntityTypeBuilder<TaskChecklistItem> b)
    {
        b.ToTable("TaskChecklistItems", "cases");
        b.HasKey(x => x.ItemId);
        b.Property(x => x.Text).HasMaxLength(200).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.TaskId }).HasDatabaseName("IX_Checklist_Org_Task");
    }
}

public sealed class TaskDependencyConfiguration : IEntityTypeConfiguration<TaskDependency>
{
    public void Configure(EntityTypeBuilder<TaskDependency> b)
    {
        b.ToTable("TaskDependencies", "cases");
        b.HasKey(x => new { x.TaskId, x.DependsOnTaskId });
        b.HasIndex(x => new { x.OrgId, x.TaskId }).HasDatabaseName("IX_TaskDependency_Org_Task");
        b.HasIndex(x => new { x.OrgId, x.DependsOnTaskId }).HasDatabaseName("IX_TaskDependency_Org_DependsOn");
    }
}

public sealed class TaskCommentConfiguration : IEntityTypeConfiguration<TaskComment>
{
    public void Configure(EntityTypeBuilder<TaskComment> b)
    {
        b.ToTable("TaskComments", "cases");
        b.HasKey(x => x.CommentId);
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.TaskId }).HasDatabaseName("IX_TaskComment_Org_Task");
    }
}

public sealed class TaskSavedViewConfiguration : IEntityTypeConfiguration<TaskSavedView>
{
    public void Configure(EntityTypeBuilder<TaskSavedView> b)
    {
        b.ToTable("TaskSavedViews", "cases");
        b.HasKey(x => x.ViewId);
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.FiltersJson).HasMaxLength(500).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OwnerMembershipId }).HasDatabaseName("IX_TaskSavedView_Org_Owner");
    }
}

public sealed class QualityInspectionConfiguration : IEntityTypeConfiguration<QualityInspection>
{
    public void Configure(EntityTypeBuilder<QualityInspection> b)
    {
        b.ToTable("QualityInspections", "cases");
        b.HasKey(x => x.InspectionId);
        b.Property(x => x.Verdict).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.ReviewStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ReviewNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CreatedAtUtc })
            .HasDatabaseName("IX_QualityInspection_Org_Case_Time");
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc })
            .HasDatabaseName("IX_QualityInspection_Org_Time");
        b.HasIndex(x => new { x.OrgId, x.ReviewStatus, x.CreatedAtUtc })
            .HasDatabaseName("IX_QualityInspection_Org_Review_Time");
    }
}

// Batch82: durable design→production transfer record. Filtered unique index
// enforces at most one ACTIVE handoff per exact (case, asset, version) —
// duplicate-submit protection at the database level.
public sealed class DesignHandoffConfiguration : IEntityTypeConfiguration<DesignHandoff>
{
    public void Configure(EntityTypeBuilder<DesignHandoff> b)
    {
        b.ToTable("DesignHandoffs", "cases");
        b.HasKey(x => x.HandoffId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Note).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_DesignHandoff_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.TaskId }).HasDatabaseName("IX_DesignHandoff_Org_Task");
        b.HasIndex(x => new { x.OrgId, x.Status, x.CreatedAtUtc })
            .HasDatabaseName("IX_DesignHandoff_Org_Status_Created");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.AssetId, x.AssetVersion })
            .HasDatabaseName("UX_DesignHandoff_Active_Version")
            .IsUnique()
            .HasFilter("[Status] = 'Active'");
    }
}

// Batch84: manufacturing traveler rows.
public sealed class ProductionOperationConfiguration : IEntityTypeConfiguration<ProductionOperation>
{
    public void Configure(EntityTypeBuilder<ProductionOperation> b)
    {
        b.ToTable("ProductionOperations", "cases");
        b.HasKey(x => x.OperationId);
        b.Property(x => x.Type).HasMaxLength(64).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Outcome).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.TaskId }).HasDatabaseName("IX_ProductionOperation_Org_Task");
        b.HasIndex(x => new { x.OrgId, x.EquipmentId }).HasDatabaseName("IX_ProductionOperation_Org_Equipment");
        b.HasIndex(x => new { x.OrgId, x.Status, x.CompletedAtUtc })
            .HasDatabaseName("IX_ProductionOperation_Org_Status_Completed");
    }
}

// Batch84: append-only QC observations (no updates/deletes by design).
public sealed class InspectionObservationConfiguration : IEntityTypeConfiguration<InspectionObservation>
{
    public void Configure(EntityTypeBuilder<InspectionObservation> b)
    {
        b.ToTable("InspectionObservations", "cases");
        b.HasKey(x => x.ObservationId);
        b.Property(x => x.Item).HasMaxLength(120).IsRequired();
        b.Property(x => x.ObservedValue).HasMaxLength(200).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(16);
        b.Property(x => x.Reference).HasMaxLength(200);
        b.Property(x => x.Result).HasMaxLength(16);
        b.HasIndex(x => new { x.OrgId, x.InspectionId }).HasDatabaseName("IX_InspectionObservation_Org_Inspection");
    }
}

// Phase 34: planned material requirements owned by production/planning. One
// active requirement per task/item; cancellation preserves the row.
public sealed class ProductionMaterialRequirementConfiguration
    : IEntityTypeConfiguration<ProductionMaterialRequirement>
{
    public void Configure(EntityTypeBuilder<ProductionMaterialRequirement> b)
    {
        b.ToTable("ProductionMaterialRequirements", "cases");
        b.HasKey(x => x.RequirementId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.LotPolicy).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.CancelReason).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.TaskId, x.Status })
            .HasDatabaseName("IX_ProductionMaterialRequirement_Org_Task_Status");
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.Status })
            .HasDatabaseName("IX_ProductionMaterialRequirement_Org_Item_Status");
        b.HasIndex(x => new { x.OrgId, x.TaskId, x.ItemId })
            .IsUnique()
            .HasFilter("[Status] = 'Active'")
            .HasDatabaseName("UX_ProductionMaterialRequirement_Org_Task_Item_Active");
    }
}

public sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> b)
    {
        b.ToTable("SupportTickets", "cases");
        b.HasKey(x => x.TicketId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.StatusNote).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_SupportTicket_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.ClinicId, x.Status }).HasDatabaseName("IX_SupportTicket_Org_Clinic_Status");
        b.HasIndex(x => new { x.OrgId, x.OwnerMembershipId, x.Status })
            .HasDatabaseName("IX_SupportTicket_Org_Owner_Status");
    }
}
