// Batch88: enterprise mappings. New tables live in their module schemas
// (equipment/cases/crm); extended columns reuse existing tables. No
// cross-schema FKs (ADR-0008): all links are Guid references checked by services.

using DentalLab.Domain.Cases;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Equipment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class WorkcellConfiguration : IEntityTypeConfiguration<Workcell>
{
    public void Configure(EntityTypeBuilder<Workcell> b)
    {
        b.ToTable("Workcells", "equipment");
        b.HasKey(x => x.WorkcellId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Code).HasMaxLength(32);
        b.Property(x => x.Category).HasMaxLength(64);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_Workcell_Org_Name");
        b.HasIndex(x => new { x.OrgId, x.BranchId }).HasDatabaseName("IX_Workcell_Org_Branch");
    }
}

public sealed class WorkcellEquipmentLinkConfiguration : IEntityTypeConfiguration<WorkcellEquipmentLink>
{
    public void Configure(EntityTypeBuilder<WorkcellEquipmentLink> b)
    {
        b.ToTable("WorkcellEquipmentLinks", "equipment");
        b.HasKey(x => x.WorkcellEquipmentLinkId);
        b.HasIndex(x => new { x.OrgId, x.WorkcellId, x.EquipmentId }).IsUnique()
            .HasDatabaseName("UX_WorkcellEquipment_Org_Cell_Equipment");
        b.HasIndex(x => new { x.OrgId, x.EquipmentId }).HasDatabaseName("IX_WorkcellEquipment_Org_Equipment");
    }
}

public sealed class CaseBranchTransferConfiguration : IEntityTypeConfiguration<CaseBranchTransfer>
{
    public void Configure(EntityTypeBuilder<CaseBranchTransfer> b)
    {
        b.ToTable("CaseBranchTransfers", "cases");
        b.HasKey(x => x.TransferId);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_CaseBranchTransfer_Org_Case");
    }
}

public sealed class ClinicAgreementConfiguration : IEntityTypeConfiguration<ClinicAgreement>
{
    public void Configure(EntityTypeBuilder<ClinicAgreement> b)
    {
        b.ToTable("ClinicAgreements", "crm");
        b.HasKey(x => x.AgreementId);
        b.Property(x => x.Reference).HasMaxLength(200).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).HasDatabaseName("IX_ClinicAgreement_Org_Clinic");
    }
}
