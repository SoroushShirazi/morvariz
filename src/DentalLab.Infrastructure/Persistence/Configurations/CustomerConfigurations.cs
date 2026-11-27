// Batch89: customer tables (crm schema, no cross-schema FKs).

using DentalLab.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ClinicContactConfiguration : IEntityTypeConfiguration<ClinicContact>
{
    public void Configure(EntityTypeBuilder<ClinicContact> b)
    {
        b.ToTable("ClinicContacts", "crm");
        b.HasKey(x => x.ContactId);
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Category).HasMaxLength(32).IsRequired();
        b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.Phone).HasMaxLength(50);
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).HasDatabaseName("IX_ClinicContact_Org_Clinic");
    }
}

public sealed class ClinicNoteConfiguration : IEntityTypeConfiguration<ClinicNote>
{
    public void Configure(EntityTypeBuilder<ClinicNote> b)
    {
        b.ToTable("ClinicNotes", "crm");
        b.HasKey(x => x.NoteId);
        b.Property(x => x.Category).HasMaxLength(32).IsRequired();
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).HasDatabaseName("IX_ClinicNote_Org_Clinic");
    }
}
