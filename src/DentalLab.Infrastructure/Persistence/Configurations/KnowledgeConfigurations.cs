// Batch85: knowledge mappings. Schema `knowledge`. No cross-schema FKs (ADR-0008):
// manufacturer/product/doc links are Guid references checked by services.

using DentalLab.Domain.Knowledge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ManufacturerConfiguration : IEntityTypeConfiguration<Manufacturer>
{
    public void Configure(EntityTypeBuilder<Manufacturer> b)
    {
        b.ToTable("Manufacturers", "knowledge");
        b.HasKey(x => x.ManufacturerId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.TradingName).HasMaxLength(200);
        b.Property(x => x.Country).HasMaxLength(100);
        b.Property(x => x.Website).HasMaxLength(500);
        b.Property(x => x.SupportChannel).HasMaxLength(500);
        b.Property(x => x.ExternalId).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Name }).IsUnique().HasDatabaseName("UX_Manufacturer_Org_Name");
    }
}

public sealed class KnowledgeProductConfiguration : IEntityTypeConfiguration<KnowledgeProduct>
{
    public void Configure(EntityTypeBuilder<KnowledgeProduct> b)
    {
        b.ToTable("KnowledgeProducts", "knowledge");
        b.HasKey(x => x.ProductId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Family).HasMaxLength(200);
        b.Property(x => x.ProductCode).HasMaxLength(100);
        b.Property(x => x.CatalogNumber).HasMaxLength(100);
        b.Property(x => x.Category).HasMaxLength(64).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.DeclaredForm).HasMaxLength(200);
        b.Property(x => x.DeclaredDimensions).HasMaxLength(200);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ManufacturerId }).HasDatabaseName("IX_KnowledgeProduct_Org_Manufacturer");
        b.HasIndex(x => new { x.OrgId, x.ManufacturerId, x.Name }).IsUnique().HasDatabaseName("UX_KnowledgeProduct_Org_Manufacturer_Name");
        b.HasIndex(x => new { x.OrgId, x.ProductCode }).HasDatabaseName("IX_KnowledgeProduct_Org_Code");
    }
}

public sealed class TechDocumentConfiguration : IEntityTypeConfiguration<TechDocument>
{
    public void Configure(EntityTypeBuilder<TechDocument> b)
    {
        b.ToTable("TechDocuments", "knowledge");
        b.HasKey(x => x.DocId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Access).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_TechDoc_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.Type }).HasDatabaseName("IX_TechDoc_Org_Type");
        b.HasIndex(x => new { x.OrgId, x.Title, x.Type }).IsUnique().HasDatabaseName("UX_TechDoc_Org_Title_Type");
    }
}

public sealed class TechDocRevisionConfiguration : IEntityTypeConfiguration<TechDocRevision>
{
    public void Configure(EntityTypeBuilder<TechDocRevision> b)
    {
        b.ToTable("TechDocRevisions", "knowledge");
        b.HasKey(x => x.RevisionId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.ExternalUrl).HasMaxLength(2000);
        b.Property(x => x.SourceUrl).HasMaxLength(2000);
        b.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Language).HasMaxLength(16);
        b.Property(x => x.Verification).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.LicenseNote).HasMaxLength(500);
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.DocId, x.RevisionNumber }).IsUnique().HasDatabaseName("UX_TechDocRevision_Org_Doc_Number");
        b.HasIndex(x => new { x.OrgId, x.AssetId }).HasDatabaseName("IX_TechDocRevision_Org_Asset");
    }
}

public sealed class TechDocStepConfiguration : IEntityTypeConfiguration<TechDocStep>
{
    public void Configure(EntityTypeBuilder<TechDocStep> b)
    {
        b.ToTable("TechDocSteps", "knowledge");
        b.HasKey(x => x.StepId);
        b.Property(x => x.Text).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.RevisionId, x.Position }).IsUnique().HasDatabaseName("UX_TechDocStep_Org_Revision_Position");
    }
}

public sealed class TechDocLinkConfiguration : IEntityTypeConfiguration<TechDocLink>
{
    public void Configure(EntityTypeBuilder<TechDocLink> b)
    {
        b.ToTable("TechDocLinks", "knowledge");
        b.HasKey(x => x.LinkId);
        b.Property(x => x.TargetKind).HasConversion<string>().HasMaxLength(32);
        b.HasIndex(x => new { x.OrgId, x.DocId }).HasDatabaseName("IX_TechDocLink_Org_Doc");
        b.HasIndex(x => new { x.OrgId, x.TargetKind, x.TargetId }).HasDatabaseName("IX_TechDocLink_Org_Target");
        b.HasIndex(x => new { x.OrgId, x.DocId, x.TargetKind, x.TargetId }).IsUnique().HasDatabaseName("UX_TechDocLink_Org_Doc_Target");
    }
}

public sealed class KnowledgeAnswerFeedbackConfiguration
    : IEntityTypeConfiguration<KnowledgeAnswerFeedback>
{
    public void Configure(EntityTypeBuilder<KnowledgeAnswerFeedback> b)
    {
        b.ToTable("KnowledgeAnswerFeedbacks", "knowledge");
        b.HasKey(x => x.FeedbackId);
        b.Property(x => x.QueryText).HasMaxLength(500).IsRequired();
        b.Property(x => x.AnswerStatus).HasMaxLength(40).IsRequired();
        b.Property(x => x.Category).HasMaxLength(40).IsRequired();
        b.Property(x => x.Comment).HasMaxLength(1000);
        b.Property(x => x.CitationIdsJson).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc })
            .HasDatabaseName("IX_KnowledgeAnswerFeedback_Org_Created");
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.CreatedAtUtc })
            .HasDatabaseName("IX_KnowledgeAnswerFeedback_Org_Member_Created");
    }
}
