// Batch90: supplier code/category/approval + product maps + discrepancies.

using DentalLab.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class SupplierProductConfiguration : IEntityTypeConfiguration<SupplierProduct>
{
    public void Configure(EntityTypeBuilder<SupplierProduct> b)
    {
        b.ToTable("SupplierProducts", "procurement");
        b.HasKey(x => x.SupplierProductId);
        b.Property(x => x.SupplierCode).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.OrderingUnit).HasMaxLength(16);
        b.Property(x => x.PackSize).HasMaxLength(100);
        b.Property(x => x.Currency).HasMaxLength(3);
        b.Property(x => x.LastPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.SupplierId, x.SupplierCode }).IsUnique()
            .HasDatabaseName("UX_SupplierProduct_Org_Supplier_Code");
        b.HasIndex(x => new { x.OrgId, x.ItemId }).HasDatabaseName("IX_SupplierProduct_Org_Item");
    }
}

public sealed class ReceivingDiscrepancyConfiguration : IEntityTypeConfiguration<ReceivingDiscrepancy>
{
    public void Configure(EntityTypeBuilder<ReceivingDiscrepancy> b)
    {
        b.ToTable("ReceivingDiscrepancies", "procurement");
        b.HasKey(x => x.DiscrepancyId);
        b.Property(x => x.Kind).HasMaxLength(32).IsRequired();
        b.Property(x => x.Observed).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Expected).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.OrderId }).HasDatabaseName("IX_Discrepancy_Org_Order");
        b.HasIndex(x => new { x.OrgId, x.LineId }).HasDatabaseName("IX_Discrepancy_Org_Line");
    }
}
