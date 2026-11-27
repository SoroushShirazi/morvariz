// M05: CRM mappings. Schema `crm` (clinics + dentists). No cross-schema FKs (ADR-0008):
// clinic↔dentist is a Guid reference checked by services (ref-check pattern).

using DentalLab.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ClinicConfiguration : IEntityTypeConfiguration<Clinic>
{
    public void Configure(EntityTypeBuilder<Clinic> b)
    {
        b.ToTable("Clinics", "crm");
        b.HasKey(x => x.ClinicId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContactName).HasMaxLength(200);
        b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.Phone).HasMaxLength(50);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.Preferences).HasMaxLength(1000);
        b.Property(x => x.PreferredChannel).HasMaxLength(50);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_Clinic_Org_Name");
        b.HasIndex(x => new { x.OrgId, x.IsActive }).HasDatabaseName("IX_Clinic_Org_Active");
    }
}

public sealed class DentistConfiguration : IEntityTypeConfiguration<Dentist>
{
    public void Configure(EntityTypeBuilder<Dentist> b)
    {
        b.ToTable("Dentists", "crm");
        b.HasKey(x => x.DentistId);
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.Phone).HasMaxLength(50);
        b.Property(x => x.Specialty).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).HasDatabaseName("IX_Dentist_Org_Clinic");
        b.HasIndex(x => new { x.OrgId, x.FullName }).HasDatabaseName("IX_Dentist_Org_Name");
    }
}
