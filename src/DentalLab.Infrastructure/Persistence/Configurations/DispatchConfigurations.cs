// G36: dispatch schema. No cross-schema FKs, Guid refs checked by service.

using DentalLab.Domain.Dispatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> b)
    {
        b.ToTable("Shipments", "dispatch");
        b.HasKey(x => x.ShipmentId);
        b.Property(x => x.ShipmentNumber).HasMaxLength(32).IsRequired();
        b.Property(x => x.AddressSnapshot).HasMaxLength(500);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.TrackingRef).HasMaxLength(100);
        b.Property(x => x.ReceiverName).HasMaxLength(200);
        b.Property(x => x.ProofNote).HasMaxLength(1000);
        b.Property(x => x.FailureReason).HasMaxLength(1000);
        b.Property(x => x.ReturnReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ShipmentNumber }).IsUnique()
            .HasDatabaseName("UX_Shipment_Org_Number");
        // One live shipment per case (delivered/failed/returned are history).
        b.HasIndex(x => new { x.OrgId, x.CaseId }).IsUnique()
            .HasFilter("[Status] IN ('Draft', 'Ready', 'HandedOver')")
            .HasDatabaseName("UX_Shipment_Org_Case_Live");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Shipment_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).HasDatabaseName("IX_Shipment_Org_Clinic");
    }
}
