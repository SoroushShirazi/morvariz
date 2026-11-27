// G27: procurement schema. No cross-schema FKs, Guid refs checked by service.

using DentalLab.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> b)
    {
        b.ToTable("Suppliers", "procurement");
        b.HasKey(x => x.SupplierId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContactName).HasMaxLength(200);
        b.Property(x => x.Email).HasMaxLength(200);
        b.Property(x => x.Phone).HasMaxLength(50);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.Code).HasMaxLength(32);
        b.Property(x => x.Category).HasMaxLength(32);
        b.Property(x => x.ApprovalStatus).HasMaxLength(16).IsRequired();
        b.Property(x => x.ApprovalEvidence).HasMaxLength(1000);
        b.Property(x => x.ApprovalScope).HasMaxLength(200);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_Supplier_Org_Name");
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_Supplier_Org_Code")
            .HasFilter("[Code] IS NOT NULL");
    }
}

public sealed class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
{
    public void Configure(EntityTypeBuilder<PurchaseRequest> b)
    {
        b.ToTable("PurchaseRequests", "procurement");
        b.HasKey(x => x.RequestId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ReviewNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_PurchaseRequest_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.ItemId }).HasDatabaseName("IX_PurchaseRequest_Org_Item");
    }
}

public sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> b)
    {
        b.ToTable("PurchaseOrders", "procurement");
        b.HasKey(x => x.OrderId);
        b.Property(x => x.OrderNumber).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.CancelReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OrderNumber }).IsUnique().HasDatabaseName("UX_PurchaseOrder_Org_Number");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_PurchaseOrder_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.SupplierId }).HasDatabaseName("IX_PurchaseOrder_Org_Supplier");
    }
}

public sealed class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> b)
    {
        b.ToTable("PurchaseOrderLines", "procurement");
        b.HasKey(x => x.LineId);
        b.Property(x => x.QuantityOrdered).HasColumnType("decimal(19,4)");
        b.Property(x => x.QuantityReceived).HasColumnType("decimal(19,4)");
        b.Property(x => x.UnitPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.Currency).HasMaxLength(3);
        b.HasIndex(x => new { x.OrgId, x.OrderId }).HasDatabaseName("IX_POLine_Org_Order");
    }
}

public sealed class PurchaseOrderReceiptConfiguration : IEntityTypeConfiguration<PurchaseOrderReceipt>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderReceipt> b)
    {
        b.ToTable("PurchaseOrderReceipts", "procurement");
        b.HasKey(x => x.ReceiptId);
        b.Property(x => x.Quantity).HasColumnType("decimal(19,4)");
        b.Property(x => x.Note).HasMaxLength(500);
        // One movement matches at most one line: double-matching is impossible.
        b.HasIndex(x => new { x.OrgId, x.MovementId }).IsUnique().HasDatabaseName("UX_POReceipt_Org_Movement");
        b.HasIndex(x => new { x.OrgId, x.LineId }).HasDatabaseName("IX_POReceipt_Org_Line");
    }
}
