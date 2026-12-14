// Feature 40: organization branding mappings (branding schema).
// No cross-schema FKs (ADR-0008): OrgId/AssetId are Guid refs re-checked by
// the service. Domain hostname is globally unique (one owner per domain).

using DentalLab.Domain.Branding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class OrganizationBrandingConfiguration : IEntityTypeConfiguration<OrganizationBranding>
{
    public void Configure(EntityTypeBuilder<OrganizationBranding> b)
    {
        b.ToTable("OrganizationBrandings", "branding");
        b.HasKey(x => x.BrandingId);
        b.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
        b.Property(x => x.ShortName).HasMaxLength(24);
        b.Property(x => x.WelcomeText).HasMaxLength(500);
        b.Property(x => x.PrimaryColor).HasMaxLength(7);
        b.Property(x => x.SecondaryColor).HasMaxLength(7);
        b.Property(x => x.AccentColor).HasMaxLength(7);
        b.Property(x => x.ThemeMode).HasMaxLength(16).IsRequired();
        b.Property(x => x.EmailDisplayName).HasMaxLength(120);
        b.Property(x => x.EmailFooterText).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.OrgId).IsUnique()
            .HasDatabaseName("IX_OrganizationBranding_Org");
    }
}

public sealed class OrganizationBrandingPublicationConfiguration : IEntityTypeConfiguration<OrganizationBrandingPublication>
{
    public void Configure(EntityTypeBuilder<OrganizationBrandingPublication> b)
    {
        b.ToTable("OrganizationBrandingPublications", "branding");
        b.HasKey(x => x.PublicationId);
        b.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
        b.Property(x => x.ShortName).HasMaxLength(24);
        b.Property(x => x.WelcomeText).HasMaxLength(500);
        b.Property(x => x.PrimaryColor).HasMaxLength(7);
        b.Property(x => x.SecondaryColor).HasMaxLength(7);
        b.Property(x => x.AccentColor).HasMaxLength(7);
        b.Property(x => x.ThemeMode).HasMaxLength(16).IsRequired();
        b.Property(x => x.EmailDisplayName).HasMaxLength(120);
        b.Property(x => x.EmailFooterText).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.Version }).IsUnique()
            .HasDatabaseName("IX_BrandingPublication_Org_Version");
    }
}

public sealed class OrganizationDomainConfiguration : IEntityTypeConfiguration<OrganizationDomain>
{
    public void Configure(EntityTypeBuilder<OrganizationDomain> b)
    {
        b.ToTable("OrganizationDomains", "branding");
        b.HasKey(x => x.DomainId);
        b.Property(x => x.HostLower).HasMaxLength(253).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.ChallengeToken).HasMaxLength(128).IsRequired();
        b.Property(x => x.LastAttemptResult).HasMaxLength(64);
        b.Property(x => x.DisabledReason).HasMaxLength(200);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.HostLower).IsUnique()
            .HasDatabaseName("IX_OrganizationDomain_Host");
        b.HasIndex(x => new { x.OrgId, x.Status })
            .HasDatabaseName("IX_OrganizationDomain_Org_Status");
    }
}
