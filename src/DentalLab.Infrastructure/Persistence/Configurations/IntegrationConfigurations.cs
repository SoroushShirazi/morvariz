// Batch86: integration mappings. Schema `integration`. No cross-schema FKs (ADR-0008):
// connector/case/asset links are Guid references checked by services.

using DentalLab.Domain.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ExternalSystemConfiguration : IEntityTypeConfiguration<ExternalSystem>
{
    public void Configure(EntityTypeBuilder<ExternalSystem> b)
    {
        b.ToTable("ExternalSystems", "integration");
        b.HasKey(x => x.ConnectorId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Vendor).HasMaxLength(200);
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ConnectorKind).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ConnectorVersion).HasMaxLength(32).IsRequired();
        b.Property(x => x.Capabilities).HasMaxLength(500).IsRequired();
        b.Property(x => x.ConfigJson).HasMaxLength(2000);
        b.Property(x => x.AuthMethod).HasMaxLength(32).IsRequired();
        b.Property(x => x.CredentialRef).HasMaxLength(200);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.LastError).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_ExternalSystem_Org_Name");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_ExternalSystem_Org_Status");
    }
}

public sealed class ExchangePackageConfiguration : IEntityTypeConfiguration<ExchangePackage>
{
    public void Configure(EntityTypeBuilder<ExchangePackage> b)
    {
        b.ToTable("ExchangePackages", "integration");
        b.HasKey(x => x.PackageId);
        b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(128).IsRequired();
        b.Property(x => x.ManifestJson).HasMaxLength(8000).IsRequired();
        b.Property(x => x.PackageVersion).HasMaxLength(16).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_ExchangePackage_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc }).HasDatabaseName("IX_ExchangePackage_Org_Created");
    }
}

public sealed class IntegrationJobConfiguration : IEntityTypeConfiguration<IntegrationJob>
{
    public void Configure(EntityTypeBuilder<IntegrationJob> b)
    {
        b.ToTable("IntegrationJobs", "integration");
        b.HasKey(x => x.JobId);
        b.Property(x => x.ConnectorVersion).HasMaxLength(32).IsRequired();
        b.Property(x => x.Operation).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.LastError).HasMaxLength(1000);
        b.Property(x => x.ExternalJobId).HasMaxLength(200);
        b.Property(x => x.ResultSummary).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_IntegrationJob_Org_Key");
        b.HasIndex(x => new { x.OrgId, x.ConnectorId }).HasDatabaseName("IX_IntegrationJob_Org_Connector");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_IntegrationJob_Org_Status");
    }
}
