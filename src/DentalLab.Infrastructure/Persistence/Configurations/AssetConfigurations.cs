// M07: asset mappings. Schema `files`. No cross-schema FKs (ADR-0008): case/organization links
// are Guid references re-checked by DigitalAssetService. StorageKey is unique because it is
// generated per upload (tenant-prefixed) — a duplicate would mean two rows for one object.

using DentalLab.Domain.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class DigitalAssetConfiguration : IEntityTypeConfiguration<DigitalAsset>
{
    public void Configure(EntityTypeBuilder<DigitalAsset> b)
    {
        b.ToTable("DigitalAssets", "files");
        b.HasKey(x => x.AssetId);
        b.Property(x => x.FileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(150).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(400).IsRequired();
        b.Property(x => x.Version).IsRequired().HasDefaultValue(1);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.StorageKey).IsUnique().HasDatabaseName("UX_DigitalAsset_StorageKey");
        // G09-S1: chain links — at most one successor per asset. Filtered so
        // original uploads (NULL) never collide with each other.
        b.HasIndex(x => x.SupersedesAssetId).IsUnique()
            .HasFilter("[SupersedesAssetId] IS NOT NULL")
            .HasDatabaseName("UX_DigitalAsset_Supersedes");
        b.HasIndex(x => new { x.OrgId, x.IsDeleted, x.CreatedAtUtc })
            .HasDatabaseName("IX_DigitalAsset_Org_State_Time");
    }
}

public sealed class CaseAssetLinkConfiguration : IEntityTypeConfiguration<CaseAssetLink>
{
    public void Configure(EntityTypeBuilder<CaseAssetLink> b)
    {
        b.ToTable("CaseAssetLinks", "files");
        b.HasKey(x => x.CaseAssetLinkId);
        b.Property(x => x.Role).HasMaxLength(32);
        // Feature 37 (M115): portal visibility is an explicit, default-hidden decision.
        b.Property(x => x.PortalVisible).HasDefaultValue(false);
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.AssetId })
            .IsUnique().HasDatabaseName("UX_CaseAssetLink_Org_Case_Asset");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.PortalVisible })
            .HasDatabaseName("IX_CaseAssetLink_Org_Case_Portal");
        b.HasIndex(x => new { x.OrgId, x.AssetId }).HasDatabaseName("IX_CaseAssetLink_Org_Asset");
    }
}

public sealed class MeshAnalysisConfiguration : IEntityTypeConfiguration<MeshAnalysis>
{
    public void Configure(EntityTypeBuilder<MeshAnalysis> b)
    {
        b.ToTable("MeshAnalyses", "files");
        b.HasKey(x => x.AnalysisId);
        b.Property(x => x.FileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.DetectedFormat).HasMaxLength(40).IsRequired();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.AnalyzerVersion).HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceSha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.ErrorCode).HasMaxLength(64);
        b.Property(x => x.ErrorMessage).HasMaxLength(1000);
        b.Property(x => x.MetricsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ChecksJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.MetadataJson).HasColumnType("nvarchar(max)").IsRequired();
        // One successful/unsupported result per exact version + algorithm + source hash.
        b.HasIndex(x => new { x.OrgId, x.AssetId, x.AssetVersion, x.AnalyzerVersion, x.SourceSha256 })
            .IsUnique()
            .HasFilter("[Status] IN ('Completed', 'Unsupported')")
            .HasDatabaseName("UX_MeshAnalysis_Org_Asset_Version_Analyzer_Hash");
        b.HasIndex(x => new { x.OrgId, x.AssetId, x.CreatedAtUtc })
            .HasDatabaseName("IX_MeshAnalysis_Org_Asset_Time");
    }
}

public sealed class MeshAnalysisFindingConfiguration : IEntityTypeConfiguration<MeshAnalysisFinding>
{
    public void Configure(EntityTypeBuilder<MeshAnalysisFinding> b)
    {
        b.ToTable("MeshAnalysisFindings", "files");
        b.HasKey(x => x.FindingId);
        b.Property(x => x.Code).HasMaxLength(80).IsRequired();
        b.Property(x => x.Category).HasMaxLength(40).IsRequired();
        b.Property(x => x.Severity).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Detail).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Evidence).HasMaxLength(1000);
        b.Property(x => x.Disposition).HasMaxLength(20).IsRequired().HasDefaultValue("Open");
        b.Property(x => x.ReviewNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.AnalysisId }).HasDatabaseName("IX_MeshFinding_Org_Analysis");
    }
}

public sealed class MeshDerivedAssetConfiguration : IEntityTypeConfiguration<MeshDerivedAsset>
{
    public void Configure(EntityTypeBuilder<MeshDerivedAsset> b)
    {
        b.ToTable("MeshDerivedAssets", "files");
        b.HasKey(x => x.DerivedId);
        b.Property(x => x.Operation).HasMaxLength(60).IsRequired();
        b.Property(x => x.AlgorithmVersion).HasMaxLength(40).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.AnalysisId }).HasDatabaseName("IX_MeshDerived_Org_Analysis");
        b.HasIndex(x => new { x.OrgId, x.SourceAssetId }).HasDatabaseName("IX_MeshDerived_Org_Source");
    }
}

public sealed class MeshComparisonConfiguration : IEntityTypeConfiguration<MeshComparison>
{
    public void Configure(EntityTypeBuilder<MeshComparison> b)
    {
        b.ToTable("MeshComparisons", "files");
        b.HasKey(x => x.ComparisonId);
        b.Property(x => x.ReferenceSha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.TargetSha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.ReferenceFileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.TargetFileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.Status).HasMaxLength(30).IsRequired();
        b.Property(x => x.Compatibility).HasMaxLength(40).IsRequired();
        b.Property(x => x.AlgorithmVersion).HasMaxLength(30).IsRequired();
        b.Property(x => x.ConfigurationHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ConfigurationJson).HasMaxLength(4000).IsRequired();
        b.Property(x => x.FileJson);
        b.Property(x => x.MetadataJson);
        b.Property(x => x.StructureJson);
        b.Property(x => x.GeometryJson);
        b.Property(x => x.FindingsJson);
        b.Property(x => x.ErrorCode).HasMaxLength(80);
        b.Property(x => x.ErrorMessage).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.TargetAssetId, x.CreatedAtUtc })
            .HasDatabaseName("IX_MeshComparison_Org_Target_Time");
        b.HasIndex(x => new { x.OrgId, x.ReferenceAssetId, x.TargetAssetId, x.ReferenceSha256, x.TargetSha256, x.AlgorithmVersion, x.ConfigurationHash })
            .HasDatabaseName("IX_MeshComparison_Reuse");
    }
}