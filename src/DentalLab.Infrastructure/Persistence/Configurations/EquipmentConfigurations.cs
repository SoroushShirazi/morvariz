// G14-S1 equipment mappings + Phase 32 Equipment Intelligence Center.
// Schema `equipment`. No cross-schema FKs (ADR-0008): all links are Guid
// references re-checked per organization by application services.

using DentalLab.Domain.Equipment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class EquipmentConfiguration : IEntityTypeConfiguration<DomainEquipment>
{
    public void Configure(EntityTypeBuilder<DomainEquipment> b)
    {
        b.ToTable("Equipment", "equipment");
        b.HasKey(x => x.EquipmentId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Model).HasMaxLength(100);
        b.Property(x => x.Serial).HasMaxLength(100).IsRequired();
        b.Property(x => x.Location).HasMaxLength(200);
        b.Property(x => x.Category).HasMaxLength(80);
        b.Property(x => x.Manufacturer).HasMaxLength(120);
        b.Property(x => x.AssetTag).HasMaxLength(64);
        b.Property(x => x.Vendor).HasMaxLength(120);
        b.Property(x => x.CalibrationNote).HasMaxLength(500);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.StatusReason).HasMaxLength(1000);
        b.Property(x => x.Lifecycle).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Criticality).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CalibrationApplicability).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Serial }).IsUnique().HasDatabaseName("UX_Equipment_Org_Serial");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Equipment_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.BranchId }).HasDatabaseName("IX_Equipment_Org_Branch");
        b.HasIndex(x => new { x.OrgId, x.Lifecycle }).HasDatabaseName("IX_Equipment_Org_Lifecycle");
        b.HasIndex(x => new { x.OrgId, x.AssetTag }).IsUnique()
            .HasFilter("[AssetTag] IS NOT NULL").HasDatabaseName("UX_Equipment_Org_AssetTag");
    }
}

public sealed class MaintenanceOrderConfiguration : IEntityTypeConfiguration<MaintenanceOrder>
{
    public void Configure(EntityTypeBuilder<MaintenanceOrder> b)
    {
        b.ToTable("MaintenanceOrders", "equipment");
        b.HasKey(x => x.OrderId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.PolicySource).HasMaxLength(300);
        b.Property(x => x.WorkPerformed).HasMaxLength(4000);
        b.Property(x => x.BlockedReason).HasMaxLength(1000);
        b.Property(x => x.CloseNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.DueDate }).HasDatabaseName("IX_Maintenance_Org_Equipment_Due");
        b.HasIndex(x => new { x.OrgId, x.Status, x.DueDate }).HasDatabaseName("IX_Maintenance_Org_Status_Due");
        b.HasIndex(x => new { x.OrgId, x.AssignedMembershipId }).HasDatabaseName("IX_Maintenance_Org_Assignee");
    }
}

public sealed class EquipmentAssetLinkConfiguration : IEntityTypeConfiguration<EquipmentAssetLink>
{
    public void Configure(EntityTypeBuilder<EquipmentAssetLink> b)
    {
        b.ToTable("EquipmentAssetLinks", "equipment");
        b.HasKey(x => x.EquipmentAssetLinkId);
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.AssetId }).IsUnique()
            .HasDatabaseName("UX_EquipmentAsset_Org_Equipment_Asset");
        b.HasIndex(x => new { x.OrgId, x.AssetId }).HasDatabaseName("IX_EquipmentAsset_Org_Asset");
    }
}

public sealed class EquipmentLocationHistoryConfiguration : IEntityTypeConfiguration<EquipmentLocationHistory>
{
    public void Configure(EntityTypeBuilder<EquipmentLocationHistory> b)
    {
        b.ToTable("EquipmentLocationHistory", "equipment");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.Location).HasMaxLength(200);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.RecordedAtUtc })
            .HasDatabaseName("IX_EquipLocation_Org_Equipment_At");
    }
}

public sealed class EquipmentCapabilityConfiguration : IEntityTypeConfiguration<EquipmentCapability>
{
    public void Configure(EntityTypeBuilder<EquipmentCapability> b)
    {
        b.ToTable("EquipmentCapabilities", "equipment");
        b.HasKey(x => x.CapabilityId);
        b.Property(x => x.OperationCode).HasMaxLength(100).IsRequired();
        b.Property(x => x.Source).HasMaxLength(200).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(500);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.OperationCode })
            .HasDatabaseName("IX_EquipCapability_Org_Equipment_Operation");
        b.HasIndex(x => new { x.OrgId, x.EffectiveFrom, x.EffectiveTo })
            .HasDatabaseName("IX_EquipCapability_Org_Effective");
    }
}

public sealed class EquipmentIncidentConfiguration : IEntityTypeConfiguration<EquipmentIncident>
{
    public void Configure(EntityTypeBuilder<EquipmentIncident> b)
    {
        b.ToTable("EquipmentIncidents", "equipment");
        b.HasKey(x => x.IncidentId);
        b.Property(x => x.SymptomCategory).HasMaxLength(80).IsRequired();
        b.Property(x => x.Description).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Severity).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Diagnosis).HasMaxLength(4000);
        b.Property(x => x.ConfirmedCause).HasMaxLength(4000);
        b.Property(x => x.Resolution).HasMaxLength(4000);
        b.Property(x => x.ResolutionNote).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.ReportedAtUtc })
            .HasDatabaseName("IX_EquipIncident_Org_Equipment_Reported");
        b.HasIndex(x => new { x.OrgId, x.Status, x.Severity })
            .HasDatabaseName("IX_EquipIncident_Org_Status_Severity");
    }
}

public sealed class EquipmentDowntimeIntervalConfiguration : IEntityTypeConfiguration<EquipmentDowntimeInterval>
{
    public void Configure(EntityTypeBuilder<EquipmentDowntimeInterval> b)
    {
        b.ToTable("EquipmentDowntimeIntervals", "equipment");
        b.HasKey(x => x.DowntimeId);
        b.Property(x => x.StartSource).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.EndNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.StartedAtUtc })
            .HasDatabaseName("IX_EquipDowntime_Org_Equipment_Start");
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.EndedAtUtc })
            .HasDatabaseName("IX_EquipDowntime_Org_Equipment_End");
    }
}

public sealed class EquipmentDowntimeAdjustmentConfiguration : IEntityTypeConfiguration<EquipmentDowntimeAdjustment>
{
    public void Configure(EntityTypeBuilder<EquipmentDowntimeAdjustment> b)
    {
        b.ToTable("EquipmentDowntimeAdjustments", "equipment");
        b.HasKey(x => x.AdjustmentId);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.DowntimeId, x.RecordedAtUtc })
            .HasDatabaseName("IX_EquipDowntimeAdj_Org_Downtime_At");
    }
}

public sealed class EquipmentCalibrationRecordConfiguration : IEntityTypeConfiguration<EquipmentCalibrationRecord>
{
    public void Configure(EntityTypeBuilder<EquipmentCalibrationRecord> b)
    {
        b.ToTable("EquipmentCalibrationRecords", "equipment");
        b.HasKey(x => x.CalibrationId);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.PerformedBy).HasMaxLength(200).IsRequired();
        b.Property(x => x.Provider).HasMaxLength(200);
        b.Property(x => x.CertificateReference).HasMaxLength(200);
        b.Property(x => x.Measurements).HasMaxLength(4000);
        b.Property(x => x.AcceptanceCriteriaReference).HasMaxLength(300);
        b.Property(x => x.ProcedureVersion).HasMaxLength(100);
        b.Property(x => x.Deviations).HasMaxLength(2000);
        b.Property(x => x.Result).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ReviewStatus).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ReviewNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.PerformedAtUtc })
            .HasDatabaseName("IX_EquipCalibration_Org_Equipment_Performed");
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.ReviewStatus, x.DueAt })
            .HasDatabaseName("IX_EquipCalibration_Org_Equipment_Review_Due");
    }
}

public sealed class EquipmentRestrictionConfiguration : IEntityTypeConfiguration<EquipmentRestriction>
{
    public void Configure(EntityTypeBuilder<EquipmentRestriction> b)
    {
        b.ToTable("EquipmentRestrictions", "equipment");
        b.HasKey(x => x.RestrictionId);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(300);
        b.Property(x => x.ReleaseNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.IsActive })
            .HasDatabaseName("IX_EquipRestriction_Org_Equipment_Active");
    }
}

public sealed class EquipmentReturnToServiceDecisionConfiguration : IEntityTypeConfiguration<EquipmentReturnToServiceDecision>
{
    public void Configure(EntityTypeBuilder<EquipmentReturnToServiceDecision> b)
    {
        b.ToTable("EquipmentReturnToServiceDecisions", "equipment");
        b.HasKey(x => x.DecisionId);
        b.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Restrictions).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.DecidedAtUtc })
            .HasDatabaseName("IX_EquipRts_Org_Equipment_Decided");
    }
}

public sealed class EquipmentMaintenanceChecklistItemConfiguration : IEntityTypeConfiguration<EquipmentMaintenanceChecklistItem>
{
    public void Configure(EntityTypeBuilder<EquipmentMaintenanceChecklistItem> b)
    {
        b.ToTable("EquipmentMaintenanceChecklistItems", "equipment");
        b.HasKey(x => x.ChecklistItemId);
        b.Property(x => x.Instruction).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ProcedureReference).HasMaxLength(300).IsRequired();
        b.Property(x => x.Result).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Observation).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OrderId, x.Sequence })
            .HasDatabaseName("IX_EquipChecklist_Org_Order_Sequence");
    }
}

public sealed class EquipmentMaintenancePartConfiguration : IEntityTypeConfiguration<EquipmentMaintenancePart>
{
    public void Configure(EntityTypeBuilder<EquipmentMaintenancePart> b)
    {
        b.ToTable("EquipmentMaintenanceParts", "equipment");
        b.HasKey(x => x.PartUsageId);
        b.Property(x => x.Quantity).HasPrecision(19, 4);
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Lot).HasMaxLength(50);
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.OrderId, x.StockMovementId }).IsUnique()
            .HasDatabaseName("UX_EquipPart_Org_Order_Movement");
        b.HasIndex(x => new { x.OrgId, x.ItemId }).HasDatabaseName("IX_EquipPart_Org_Item");
    }
}
