// Module 10: advanced inventory & traceability mappings (same `inventory` schema;
// no cross-schema FKs per ADR-0008; every row carries OrgId for fail-closed filters).

using DentalLab.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class InventorySettingsConfiguration : IEntityTypeConfiguration<InventorySettings>
{
    public void Configure(EntityTypeBuilder<InventorySettings> b)
    {
        b.ToTable("InventorySettings", "inventory");
        b.HasKey(x => x.OrgId);
        b.Property(x => x.DefaultSelectionPolicy).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ValuationPolicy).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ValuationCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class InventoryWarehouseConfiguration : IEntityTypeConfiguration<InventoryWarehouse>
{
    public void Configure(EntityTypeBuilder<InventoryWarehouse> b)
    {
        b.ToTable("InventoryWarehouses", "inventory");
        b.HasKey(x => x.WarehouseId);
        b.Property(x => x.Code).HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.LocationReference).HasMaxLength(300);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.TimeZone).HasMaxLength(64);
        b.Property(x => x.DefaultStoragePolicy).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_InventoryWarehouse_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_InventoryWarehouse_Org_Status");
    }
}

public sealed class InventoryWarehouseMembershipConfiguration : IEntityTypeConfiguration<InventoryWarehouseMembership>
{
    public void Configure(EntityTypeBuilder<InventoryWarehouseMembership> b)
    {
        b.ToTable("InventoryWarehouseMemberships", "inventory");
        b.HasKey(x => x.WarehouseMembershipId);
        b.HasIndex(x => new { x.OrgId, x.WarehouseId, x.MembershipId }).IsUnique()
            .HasDatabaseName("UX_InventoryWarehouseMembership_Org_Wh_Member");
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_InventoryWarehouseMembership_Org_Member");
    }
}

public sealed class StorageLocationProfileConfiguration : IEntityTypeConfiguration<StorageLocationProfile>
{
    public void Configure(EntityTypeBuilder<StorageLocationProfile> b)
    {
        b.ToTable("StorageLocationProfiles", "inventory");
        b.HasKey(x => x.LocationId);
        b.Property(x => x.AllowedCategoriesJson).HasMaxLength(2000);
        b.Property(x => x.TempMinC).HasColumnType("decimal(9,3)");
        b.Property(x => x.TempMaxC).HasColumnType("decimal(9,3)");
        b.Property(x => x.HumidityMinPct).HasColumnType("decimal(9,3)");
        b.Property(x => x.HumidityMaxPct).HasColumnType("decimal(9,3)");
        b.Property(x => x.CapacityQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.CapacityUnit).HasMaxLength(16);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.LocationId }).HasDatabaseName("IX_StorageLocationProfile_Org_Loc");
    }
}

public sealed class MaterialInventoryProfileConfiguration : IEntityTypeConfiguration<MaterialInventoryProfile>
{
    public void Configure(EntityTypeBuilder<MaterialInventoryProfile> b)
    {
        b.ToTable("MaterialInventoryProfiles", "inventory");
        b.HasKey(x => x.ProfileId);
        b.Property(x => x.Classification).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.PurchaseUnit).HasMaxLength(16);
        b.Property(x => x.IssueUnit).HasMaxLength(16);
        b.Property(x => x.MinStock).HasColumnType("decimal(19,4)");
        b.Property(x => x.MaxStock).HasColumnType("decimal(19,4)");
        b.Property(x => x.ReorderPoint).HasColumnType("decimal(19,4)");
        b.Property(x => x.SafetyStock).HasColumnType("decimal(19,4)");
        b.Property(x => x.TempMinC).HasColumnType("decimal(9,3)");
        b.Property(x => x.TempMaxC).HasColumnType("decimal(9,3)");
        b.Property(x => x.HumidityMinPct).HasColumnType("decimal(9,3)");
        b.Property(x => x.HumidityMaxPct).HasColumnType("decimal(9,3)");
        b.Property(x => x.ContainerRequirement).HasMaxLength(500);
        b.Property(x => x.SpecialHandling).HasMaxLength(1000);
        b.Property(x => x.ManufacturerStorageInstructions).HasMaxLength(2000);
        b.Property(x => x.StorageSourceDocument).HasMaxLength(300);
        b.Property(x => x.ReturnPolicy).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ReservationPolicy).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ItemId }).IsUnique().HasDatabaseName("UX_MaterialInventoryProfile_Org_Item");
        b.HasIndex(x => new { x.OrgId, x.Classification }).HasDatabaseName("IX_MaterialInventoryProfile_Org_Class");
    }
}

public sealed class InventoryItemVariantConfiguration : IEntityTypeConfiguration<InventoryItemVariant>
{
    public void Configure(EntityTypeBuilder<InventoryItemVariant> b)
    {
        b.ToTable("InventoryItemVariants", "inventory");
        b.HasKey(x => x.VariantId);
        b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Manufacturer).HasMaxLength(100);
        b.Property(x => x.Model).HasMaxLength(100);
        b.Property(x => x.Shade).HasMaxLength(40);
        b.Property(x => x.Diameter).HasMaxLength(40);
        b.Property(x => x.Thickness).HasMaxLength(40);
        b.Property(x => x.AttributesJson).HasMaxLength(4000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.Code }).IsUnique()
            .HasDatabaseName("UX_InventoryItemVariant_Org_Item_Code");
    }
}

public sealed class InventoryUnitDefinitionConfiguration : IEntityTypeConfiguration<InventoryUnitDefinition>
{
    public void Configure(EntityTypeBuilder<InventoryUnitDefinition> b)
    {
        b.ToTable("InventoryUnitDefinitions", "inventory");
        b.HasKey(x => x.UnitId);
        b.Property(x => x.Code).HasMaxLength(16).IsRequired();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.Dimension).HasMaxLength(24).IsRequired();
        b.Property(x => x.Symbol).HasMaxLength(16).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_InventoryUnitDefinition_Org_Code");
    }
}

public sealed class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> b)
    {
        b.ToTable("GoodsReceipts", "inventory");
        b.HasKey(x => x.ReceiptId);
        b.Property(x => x.Reference).HasMaxLength(60).IsRequired();
        b.Property(x => x.SourceType).HasMaxLength(32).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(120);
        b.Property(x => x.SupplierReference).HasMaxLength(120);
        b.Property(x => x.DeliveryReference).HasMaxLength(120);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Reference }).IsUnique().HasDatabaseName("UX_GoodsReceipt_Org_Reference");
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL")
            .HasDatabaseName("UX_GoodsReceipt_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.Status, x.ReceiptDate }).HasDatabaseName("IX_GoodsReceipt_Org_Status_Date");
    }
}

public sealed class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> b)
    {
        b.ToTable("GoodsReceiptLines", "inventory");
        b.HasKey(x => x.LineId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.BaseQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.LotNumber).HasMaxLength(50);
        b.Property(x => x.SupplierLot).HasMaxLength(50);
        b.Property(x => x.ManufacturerLot).HasMaxLength(50);
        b.Property(x => x.UnitCost).HasColumnType("decimal(19,4)");
        b.Property(x => x.Currency).HasMaxLength(3);
        b.Property(x => x.InspectionState).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ReceivedQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.AcceptedQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.RejectedQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.InspectionReference).HasMaxLength(120);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ReceiptId, x.LineNumber }).IsUnique()
            .HasDatabaseName("UX_GoodsReceiptLine_Org_Receipt_Number");
        b.HasIndex(x => new { x.OrgId, x.LotId }).HasDatabaseName("IX_GoodsReceiptLine_Org_Lot");
    }
}

public sealed class LotGenealogyConfiguration : IEntityTypeConfiguration<LotGenealogy>
{
    public void Configure(EntityTypeBuilder<LotGenealogy> b)
    {
        b.ToTable("LotGenealogy", "inventory");
        b.HasKey(x => x.GenealogyId);
        b.Property(x => x.RelationType).HasMaxLength(24).IsRequired();
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.ParentLotId }).HasDatabaseName("IX_LotGenealogy_Org_Parent");
        b.HasIndex(x => new { x.OrgId, x.ChildLotId }).HasDatabaseName("IX_LotGenealogy_Org_Child");
    }
}

public sealed class StockQuarantineConfiguration : IEntityTypeConfiguration<StockQuarantine>
{
    public void Configure(EntityTypeBuilder<StockQuarantine> b)
    {
        b.ToTable("StockQuarantines", "inventory");
        b.HasKey(x => x.QuarantineId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.BaseQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.ReasonCategory).HasMaxLength(40).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.SourceEventType).HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(120);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.Status, x.LocationId })
            .HasDatabaseName("IX_StockQuarantine_Org_Item_Status_Loc");
        b.HasIndex(x => new { x.OrgId, x.LotId, x.Status }).HasDatabaseName("IX_StockQuarantine_Org_Lot_Status");
    }
}

public sealed class BatchRecallConfiguration : IEntityTypeConfiguration<BatchRecall>
{
    public void Configure(EntityTypeBuilder<BatchRecall> b)
    {
        b.ToTable("BatchRecalls", "inventory");
        b.HasKey(x => x.RecallId);
        b.Property(x => x.Reference).HasMaxLength(60).IsRequired();
        b.Property(x => x.ActionType).HasMaxLength(24).IsRequired();
        b.Property(x => x.ManufacturerLotLabel).HasMaxLength(50);
        b.Property(x => x.SourceType).HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(120);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Severity).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RequiredContainment).HasMaxLength(1000);
        b.Property(x => x.ImpactJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ReviewedNote).HasMaxLength(1000);
        b.Property(x => x.ClosureNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Reference }).IsUnique().HasDatabaseName("UX_BatchRecall_Org_Reference");
        b.HasIndex(x => new { x.OrgId, x.Status, x.InitiatedAtUtc }).HasDatabaseName("IX_BatchRecall_Org_Status_Time");
        b.HasIndex(x => new { x.OrgId, x.LotId }).HasDatabaseName("IX_BatchRecall_Org_Lot");
    }
}

public sealed class BatchRecallActionConfiguration : IEntityTypeConfiguration<BatchRecallAction>
{
    public void Configure(EntityTypeBuilder<BatchRecallAction> b)
    {
        b.ToTable("BatchRecallActions", "inventory");
        b.HasKey(x => x.ActionId);
        b.Property(x => x.ActionType).HasMaxLength(60).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.TargetReference).HasMaxLength(160);
        b.Property(x => x.DetailsJson).HasMaxLength(2000);
        b.HasIndex(x => new { x.OrgId, x.RecallId, x.PerformedAtUtc })
            .HasDatabaseName("IX_BatchRecallAction_Org_Recall_Time");
    }
}

public sealed class StockTransferRecordConfiguration : IEntityTypeConfiguration<StockTransferRecord>
{
    public void Configure(EntityTypeBuilder<StockTransferRecord> b)
    {
        b.ToTable("StockTransfers", "inventory");
        b.HasKey(x => x.TransferId);
        b.Property(x => x.Reference).HasMaxLength(60).IsRequired();
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.ReceivedQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.DiscrepancyNote).HasMaxLength(1000);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Reference }).IsUnique().HasDatabaseName("UX_StockTransfer_Org_Reference");
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL")
            .HasDatabaseName("UX_StockTransfer_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.Status, x.RequestedAtUtc }).HasDatabaseName("IX_StockTransfer_Org_Status_Time");
    }
}

public sealed class StockAdjustmentRecordConfiguration : IEntityTypeConfiguration<StockAdjustmentRecord>
{
    public void Configure(EntityTypeBuilder<StockAdjustmentRecord> b)
    {
        b.ToTable("StockAdjustments", "inventory");
        b.HasKey(x => x.AdjustmentId);
        b.Property(x => x.Reference).HasMaxLength(60).IsRequired();
        b.Property(x => x.PreviousQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.NewQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.QuantityDifference).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.ReasonCategory).HasMaxLength(40).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.EvidenceReference).HasMaxLength(300);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Reference }).IsUnique().HasDatabaseName("UX_StockAdjustment_Org_Reference");
        b.HasIndex(x => new { x.OrgId, x.Status, x.RequestedAtUtc }).HasDatabaseName("IX_StockAdjustment_Org_Status_Time");
    }
}

public sealed class StorageReadingConfiguration : IEntityTypeConfiguration<StorageReading>
{
    public void Configure(EntityTypeBuilder<StorageReading> b)
    {
        b.ToTable("StorageReadings", "inventory");
        b.HasKey(x => x.ReadingId);
        b.Property(x => x.MeasurementType).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Value).HasColumnType("decimal(12,3)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Source).HasMaxLength(24).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.AlertState).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.OrgId, x.LocationId, x.RecordedAtUtc })
            .HasDatabaseName("IX_StorageReading_Org_Loc_Time");
    }
}

public sealed class StorageDeviationRecordConfiguration : IEntityTypeConfiguration<StorageDeviationRecord>
{
    public void Configure(EntityTypeBuilder<StorageDeviationRecord> b)
    {
        b.ToTable("StorageDeviations", "inventory");
        b.HasKey(x => x.DeviationId);
        b.Property(x => x.MeasurementType).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ObservedValue).HasColumnType("decimal(12,3)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.AllowedMin).HasColumnType("decimal(12,3)");
        b.Property(x => x.AllowedMax).HasColumnType("decimal(12,3)");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.AffectedLotsJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ResolutionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.LocationId, x.Status }).HasDatabaseName("IX_StorageDeviation_Org_Loc_Status");
    }
}

public sealed class MaterialReservationRequestConfiguration : IEntityTypeConfiguration<MaterialReservationRequest>
{
    public void Configure(EntityTypeBuilder<MaterialReservationRequest> b)
    {
        b.ToTable("MaterialReservationRequests", "inventory");
        b.HasKey(x => x.ReservationRequestId);
        b.Property(x => x.Reference).HasMaxLength(60).IsRequired();
        b.Property(x => x.RequiredQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.BaseQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.AllocatedQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.ShortageQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.SelectionPolicy).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Reference }).IsUnique().HasDatabaseName("UX_MaterialReservation_Org_Reference");
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL")
            .HasDatabaseName("UX_MaterialReservation_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.Status }).HasDatabaseName("IX_MaterialReservation_Org_Item_Status");
    }
}

public sealed class MaterialReservationAllocationConfiguration : IEntityTypeConfiguration<MaterialReservationAllocation>
{
    public void Configure(EntityTypeBuilder<MaterialReservationAllocation> b)
    {
        b.ToTable("MaterialReservationAllocations", "inventory");
        b.HasKey(x => x.AllocationId);
        b.Property(x => x.LotNumber).HasMaxLength(50);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.AppliedPolicy).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.SelectionReason).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.ReservationRequestId }).HasDatabaseName("IX_MaterialReservationAlloc_Org_Request");
        b.HasIndex(x => new { x.OrgId, x.ReservationId }).HasDatabaseName("IX_MaterialReservationAlloc_Org_Reservation");
    }
}
