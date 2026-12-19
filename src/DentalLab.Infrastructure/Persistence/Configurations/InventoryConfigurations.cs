// INV-1: inventory mappings. Schema `inventory`. No cross-schema FKs (ADR-0008):
// case/task links are Guid references checked by InventoryService (ref-check pattern).

using DentalLab.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItem>
{
    public void Configure(EntityTypeBuilder<InventoryItem> b)
    {
        b.ToTable("InventoryItems", "inventory");
        b.HasKey(x => x.ItemId);
        b.Property(x => x.Sku).HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.Category).HasMaxLength(100).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Supplier).HasMaxLength(200);
        b.Property(x => x.Manufacturer).HasMaxLength(100);
        b.Property(x => x.ManufacturerProductCode).HasMaxLength(50);
        b.Property(x => x.TrackingMode).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ItemStatus).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Barcode).HasMaxLength(64);
        b.Property(x => x.ReorderThreshold).HasColumnType("decimal(19,4)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Sku }).IsUnique().HasDatabaseName("UX_InventoryItem_Org_Sku");
        b.HasIndex(x => new { x.OrgId, x.Barcode }).IsUnique()
            .HasFilter("[Barcode] IS NOT NULL").HasDatabaseName("UX_InventoryItem_Org_Barcode");
        b.HasIndex(x => new { x.OrgId, x.Category }).HasDatabaseName("IX_InventoryItem_Org_Category");
        b.HasIndex(x => new { x.OrgId, x.TrackingMode }).HasDatabaseName("IX_InventoryItem_Org_Tracking");
    }
}

public sealed class StockLocationConfiguration : IEntityTypeConfiguration<StockLocation>
{
    public void Configure(EntityTypeBuilder<StockLocation> b)
    {
        b.ToTable("StockLocations", "inventory");
        b.HasKey(x => x.LocationId);
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Code).HasMaxLength(32);
        b.Property(x => x.WarehouseId);
        b.Property(x => x.LocationType).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.OrgId, x.WarehouseId }).HasDatabaseName("IX_StockLocation_Org_Warehouse");
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_StockLocation_Org_Name");
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_StockLocation_Org_Code").HasFilter("[Code] IS NOT NULL");
        b.HasIndex(x => new { x.OrgId, x.BranchId }).HasDatabaseName("IX_StockLocation_Org_Branch");
        b.HasIndex(x => new { x.OrgId, x.ParentLocationId }).HasDatabaseName("IX_StockLocation_Org_Parent");
        b.HasIndex(x => new { x.OrgId, x.IsQuarantine }).HasDatabaseName("IX_StockLocation_Org_Quarantine");
    }
}

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> b)
    {
        b.ToTable("StockMovements", "inventory");
        b.HasKey(x => x.MovementId);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.GoodsReceiptLineId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Lot).HasMaxLength(50);
        b.Property(x => x.EnteredQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.EnteredUnit).HasMaxLength(16);
        b.Property(x => x.ExpiryDate);
        b.Property(x => x.UnitCost).HasColumnType("decimal(19,4)");
        b.Property(x => x.Currency).HasMaxLength(3);
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.Reference).HasMaxLength(100);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.HasIndex(x => new { x.OrgId, x.LotId, x.CreatedAtUtc }).HasDatabaseName("IX_StockMovement_Org_Lot_Time");
        // Ledger rows are immutable: no update path exists in the stores (compensate, don't edit).
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.LocationId, x.CreatedAtUtc })
            .HasDatabaseName("IX_StockMovement_Org_Item_Loc_Time");
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_StockMovement_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.TaskId }).HasDatabaseName("IX_StockMovement_Org_Task");
        b.HasIndex(x => new { x.OrgId, x.OpKey })
            .IsUnique()
            .HasFilter("[OpKey] IS NOT NULL")
            .HasDatabaseName("UX_StockMovement_Org_OpKey");
    }
}

public sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> b)
    {
        b.ToTable("Reservations", "inventory");
        b.HasKey(x => x.ReservationId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.RemainingQty).HasColumnType("decimal(19,4)");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.Lot).HasMaxLength(50);
        b.Property(x => x.ExpiryDate);
        b.Property(x => x.ReleaseReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.LocationId, x.Status })
            .HasDatabaseName("IX_Reservation_Org_Item_Loc_Status");
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_Reservation_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.TaskId }).HasDatabaseName("IX_Reservation_Org_Task");
        b.HasIndex(x => new { x.OrgId, x.OpKey })
            .IsUnique()
            .HasFilter("[OpKey] IS NOT NULL")
            .HasDatabaseName("UX_Reservation_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.LotId, x.Status })
            .HasDatabaseName("IX_Reservation_Org_Item_Lot_Status");
    }
}

public sealed class InventoryUnitConversionConfiguration : IEntityTypeConfiguration<InventoryUnitConversion>
{
    public void Configure(EntityTypeBuilder<InventoryUnitConversion> b)
    {
        b.ToTable("InventoryUnitConversions", "inventory");
        b.HasKey(x => x.ConversionId);
        b.Property(x => x.FromUnit).HasMaxLength(16).IsRequired();
        b.Property(x => x.ToUnit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Factor).HasColumnType("decimal(19,6)");
        b.Property(x => x.Version).HasDefaultValue(1);
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.FromUnit, x.ToUnit, x.EffectiveFrom })
            .IsUnique().HasDatabaseName("UX_InventoryConversion_Org_Item_From_To_FromDate");
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.Approved, x.EffectiveFrom })
            .HasDatabaseName("IX_InventoryConversion_Org_Item_Approved");
    }
}

public sealed class InventoryLotConfiguration : IEntityTypeConfiguration<InventoryLot>
{
    public void Configure(EntityTypeBuilder<InventoryLot> b)
    {
        b.ToTable("InventoryLots", "inventory");
        b.HasKey(x => x.LotId);
        b.Property(x => x.LotNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.SupplierLot).HasMaxLength(50);
        b.Property(x => x.ManufacturerLot).HasMaxLength(50);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.VariantId);
        b.Property(x => x.ParentLotId);
        b.Property(x => x.SourceReceiptLineId);
        b.Property(x => x.OpenedAtUtc);
        b.Property(x => x.OpenedByMembershipId);
        b.Property(x => x.PostOpeningExpiryDays);
        b.Property(x => x.UsableUntilDate);
        b.Property(x => x.OpenedPolicyNote).HasMaxLength(500);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.LotNumber }).IsUnique()
            .HasDatabaseName("UX_InventoryLot_Org_Item_Lot");
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.Status, x.ExpiryDate })
            .HasDatabaseName("IX_InventoryLot_Org_Item_Status_Expiry");
        b.HasIndex(x => new { x.OrgId, x.SupplierId }).HasDatabaseName("IX_InventoryLot_Org_Supplier");
        b.HasIndex(x => new { x.OrgId, x.PurchaseOrderId }).HasDatabaseName("IX_InventoryLot_Org_PurchaseOrder");
        b.HasIndex(x => new { x.OrgId, x.ParentLotId }).HasDatabaseName("IX_InventoryLot_Org_ParentLot");
    }
}

public sealed class MaterialIssueConfiguration : IEntityTypeConfiguration<MaterialIssue>
{
    public void Configure(EntityTypeBuilder<MaterialIssue> b)
    {
        b.ToTable("MaterialIssues", "inventory");
        b.HasKey(x => x.IssueId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reference).HasMaxLength(100);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.IssuedAtUtc })
            .HasDatabaseName("IX_MaterialIssue_Org_Item_Issued");
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique()
            .HasFilter("[OpKey] IS NOT NULL").HasDatabaseName("UX_MaterialIssue_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.LotId, x.Status }).HasDatabaseName("IX_MaterialIssue_Org_Lot_Status");
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_MaterialIssue_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.TaskId }).HasDatabaseName("IX_MaterialIssue_Org_Task");
        b.HasIndex(x => new { x.OrgId, x.ReservationId }).HasDatabaseName("IX_MaterialIssue_Org_Reservation");
    }
}

public sealed class MaterialIssueTransactionConfiguration : IEntityTypeConfiguration<MaterialIssueTransaction>
{
    public void Configure(EntityTypeBuilder<MaterialIssueTransaction> b)
    {
        b.ToTable("MaterialIssueTransactions", "inventory");
        b.HasKey(x => x.TransactionId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.Source).HasMaxLength(24).IsRequired();
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.HasIndex(x => new { x.OrgId, x.IssueId, x.CreatedAtUtc })
            .HasDatabaseName("IX_MaterialIssueTx_Org_Issue_At");
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique()
            .HasFilter("[OpKey] IS NOT NULL").HasDatabaseName("UX_MaterialIssueTx_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.MovementId }).HasDatabaseName("IX_MaterialIssueTx_Org_Movement");
    }
}

public sealed class InventoryCountSessionConfiguration : IEntityTypeConfiguration<InventoryCountSession>
{
    public void Configure(EntityTypeBuilder<InventoryCountSession> b)
    {
        b.ToTable("InventoryCounts", "inventory");
        b.HasKey(x => x.CountId);
        b.Property(x => x.Scope).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status, x.CreatedAtUtc })
            .HasDatabaseName("IX_InventoryCount_Org_Status_Created");
        b.HasIndex(x => new { x.OrgId, x.LocationId })
            .HasDatabaseName("IX_InventoryCount_Org_Location");
    }
}

public sealed class InventoryCountLineConfiguration : IEntityTypeConfiguration<InventoryCountLine>
{
    public void Configure(EntityTypeBuilder<InventoryCountLine> b)
    {
        b.ToTable("InventoryCountLines", "inventory");
        b.HasKey(x => x.LineId);
        b.Property(x => x.ExpectedQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.CountedQuantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Variance).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CountId })
            .HasDatabaseName("IX_InventoryCountLine_Org_Count");
        b.HasIndex(x => new { x.OrgId, x.CountId, x.ItemId, x.LotId })
            .HasDatabaseName("IX_InventoryCountLine_Org_Count_Item_Lot");
    }
}

public sealed class InventoryDisposalConfiguration : IEntityTypeConfiguration<InventoryDisposal>
{
    public void Configure(EntityTypeBuilder<InventoryDisposal> b)
    {
        b.ToTable("InventoryDisposals", "inventory");
        b.HasKey(x => x.DisposalId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ProcessReference).HasMaxLength(100);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique()
            .HasFilter("[OpKey] IS NOT NULL").HasDatabaseName("UX_InventoryDisposal_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.LotId, x.CreatedAtUtc })
            .HasDatabaseName("IX_InventoryDisposal_Org_Lot_Created");
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.LocationId })
            .HasDatabaseName("IX_InventoryDisposal_Org_Item_Location");
    }
}
