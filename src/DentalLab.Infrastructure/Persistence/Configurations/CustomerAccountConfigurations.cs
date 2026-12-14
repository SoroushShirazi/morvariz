// Phase 36: customer account reads/new entity mappings (crm schema).

using DentalLab.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CustomerAccountConfiguration : IEntityTypeConfiguration<CustomerAccount>
{
    public void Configure(EntityTypeBuilder<CustomerAccount> b)
    {
        b.ToTable("CustomerAccounts", "crm");
        b.HasKey(x => x.AccountId);
        b.Property(x => x.AccountType).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.VerificationState).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.CustomerCode).HasMaxLength(40);
        b.Property(x => x.RowVersion).IsRowVersion();
        // The clinic master is the customer identity; one account profile per clinic.
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).IsUnique()
            .HasDatabaseName("UX_CustomerAccount_Org_Clinic");
        // Customer code is optional; the filtered unique index allows many nulls.
        b.HasIndex(x => new { x.OrgId, x.CustomerCode }).IsUnique()
            .HasFilter("[CustomerCode] IS NOT NULL")
            .HasDatabaseName("UX_CustomerAccount_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_CustomerAccount_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.OwnerMembershipId })
            .HasDatabaseName("IX_CustomerAccount_Org_Owner");
    }
}

public sealed class CustomerAccountEventConfiguration : IEntityTypeConfiguration<CustomerAccountEvent>
{
    public void Configure(EntityTypeBuilder<CustomerAccountEvent> b)
    {
        b.ToTable("CustomerAccountEvents", "crm");
        b.HasKey(x => x.EventId);
        b.Property(x => x.EventType).HasMaxLength(40).IsRequired();
        b.Property(x => x.FromValue).HasMaxLength(40);
        b.Property(x => x.ToValue).HasMaxLength(40);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.AccountId, x.CreatedAtUtc })
            .HasDatabaseName("IX_CustomerAccountEvent_Org_Account_Time");
    }
}
