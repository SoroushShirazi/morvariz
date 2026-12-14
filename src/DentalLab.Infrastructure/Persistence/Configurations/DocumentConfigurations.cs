// MP24: additive `documents` schema. No file bytes live here; every row keeps
// OrgId and the source asset id. Unique keys protect retry/idempotency edges.

using DentalLab.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class DocumentProfileConfiguration : IEntityTypeConfiguration<DocumentProfile>
{
    public void Configure(EntityTypeBuilder<DocumentProfile> b)
    {
        b.ToTable("DocumentProfiles", "documents");
        b.HasKey(x => x.DocumentId);
        b.Property(x => x.Title).HasMaxLength(300).IsRequired();
        b.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.Family).HasConversion<string>().HasMaxLength(40);
        b.Property(x => x.Subtype).HasConversion<string>().HasMaxLength(40);
        b.Property(x => x.ClassificationSource).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ProcessingState).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.VerificationState).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.DeclaredRevision).HasMaxLength(80);
        b.Property(x => x.DocumentNumber).HasMaxLength(100);
        b.Property(x => x.ManufacturerName).HasMaxLength(200);
        b.Property(x => x.ProductName).HasMaxLength(200);
        b.Property(x => x.LanguageCode).HasMaxLength(16);
        b.Property(x => x.LanguageBasis).HasMaxLength(120);
        b.Property(x => x.ExtractionMethod).HasMaxLength(60);
        b.Property(x => x.ProcessingVersion).HasMaxLength(120);
        b.Property(x => x.SummaryMethod).HasMaxLength(60);
        b.Property(x => x.SummaryText).HasMaxLength(4000);
        b.Property(x => x.FailureCategory).HasMaxLength(60);
        b.Property(x => x.FailureDetail).HasMaxLength(500);
        b.Property(x => x.QualityStatus).HasMaxLength(24);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.AssetId }).IsUnique()
            .HasDatabaseName("UX_DocumentProfile_Org_Asset");
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc })
            .HasDatabaseName("IX_DocumentProfile_Org_Created");
        b.HasIndex(x => new { x.OrgId, x.ProcessingState })
            .HasDatabaseName("IX_DocumentProfile_Org_Processing");
        b.HasIndex(x => new { x.OrgId, x.VerificationState })
            .HasDatabaseName("IX_DocumentProfile_Org_Verification");
        b.HasIndex(x => new { x.OrgId, x.Family })
            .HasDatabaseName("IX_DocumentProfile_Org_Family");
        b.HasIndex(x => new { x.OrgId, x.DocumentNumber })
            .HasDatabaseName("IX_DocumentProfile_Org_DocumentNumber");
        b.HasIndex(x => new { x.OrgId, x.ContentHash })
            .HasDatabaseName("IX_DocumentProfile_Org_ContentHash");
        b.HasIndex(x => new { x.OrgId, x.ManufacturerId })
            .HasDatabaseName("IX_DocumentProfile_Org_Manufacturer");
        b.HasIndex(x => new { x.OrgId, x.ProductId })
            .HasDatabaseName("IX_DocumentProfile_Org_Product");
    }
}

public sealed class DocumentProcessingRunConfiguration : IEntityTypeConfiguration<DocumentProcessingRun>
{
    public void Configure(EntityTypeBuilder<DocumentProcessingRun> b)
    {
        b.ToTable("DocumentProcessingRuns", "documents");
        b.HasKey(x => x.RunId);
        b.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Stage).HasMaxLength(60).IsRequired();
        b.Property(x => x.Method).HasMaxLength(60);
        b.Property(x => x.Engine).HasMaxLength(80);
        b.Property(x => x.EngineVersion).HasMaxLength(80);
        b.Property(x => x.PolicyVersion).HasMaxLength(60);
        b.Property(x => x.ResultCode).HasMaxLength(60);
        b.Property(x => x.ErrorCategory).HasMaxLength(60);
        b.Property(x => x.ErrorMessage).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.DocumentId, x.AttemptNumber }).IsUnique()
            .HasDatabaseName("UX_DocumentRun_Org_Document_Attempt");
        b.HasIndex(x => new { x.OrgId, x.State, x.CreatedAtUtc })
            .HasDatabaseName("IX_DocumentRun_Org_State_Created");
    }
}

public sealed class DocumentTextBlockConfiguration : IEntityTypeConfiguration<DocumentTextBlock>
{
    public void Configure(EntityTypeBuilder<DocumentTextBlock> b)
    {
        b.ToTable("DocumentTextBlocks", "documents");
        b.HasKey(x => x.BlockId);
        b.Property(x => x.Kind).HasMaxLength(24).IsRequired();
        b.Property(x => x.SectionTitle).HasMaxLength(200);
        b.Property(x => x.Text).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.DocumentId, x.RunId, x.PageNumber, x.Ordinal })
            .HasDatabaseName("IX_DocumentBlock_Org_Document_Run_Page_Ordinal");
    }
}

public sealed class DocumentMetadataCandidateConfiguration
    : IEntityTypeConfiguration<DocumentMetadataCandidate>
{
    public void Configure(EntityTypeBuilder<DocumentMetadataCandidate> b)
    {
        b.ToTable("DocumentMetadataCandidates", "documents");
        b.HasKey(x => x.CandidateId);
        b.Property(x => x.FieldKey).HasMaxLength(40).IsRequired();
        b.Property(x => x.OriginalValue).HasMaxLength(300);
        b.Property(x => x.NormalizedValue).HasMaxLength(300);
        b.Property(x => x.SourceText).HasMaxLength(500);
        b.Property(x => x.Method).HasMaxLength(60).IsRequired();
        b.Property(x => x.SourceKind).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ReviewNote).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.DocumentId, x.FieldKey })
            .HasDatabaseName("IX_DocumentCandidate_Org_Document_Field");
        b.HasIndex(x => new { x.OrgId, x.DocumentId, x.Status })
            .HasDatabaseName("IX_DocumentCandidate_Org_Document_Status");
    }
}

public sealed class DocumentRelationshipConfiguration : IEntityTypeConfiguration<DocumentRelationship>
{
    public void Configure(EntityTypeBuilder<DocumentRelationship> b)
    {
        b.ToTable("DocumentRelationships", "documents");
        b.HasKey(x => x.RelationshipId);
        b.Property(x => x.RelationshipType).HasMaxLength(40).IsRequired();
        b.Property(x => x.TargetKind).HasMaxLength(32).IsRequired();
        b.Property(x => x.TargetLabel).HasMaxLength(200).IsRequired();
        b.Property(x => x.Confidence).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.EvidenceText).HasMaxLength(500);
        b.Property(x => x.Method).HasMaxLength(60);
        b.HasIndex(x => new { x.OrgId, x.DocumentId, x.RelationshipType, x.TargetKind, x.TargetId })
            .IsUnique().HasDatabaseName("UX_DocumentRelationship_Org_Document_Target");
        b.HasIndex(x => new { x.OrgId, x.TargetKind, x.TargetId })
            .HasDatabaseName("IX_DocumentRelationship_Org_Target");
    }
}

public sealed class DocumentVerificationConfiguration : IEntityTypeConfiguration<DocumentVerification>
{
    public void Configure(EntityTypeBuilder<DocumentVerification> b)
    {
        b.ToTable("DocumentVerifications", "documents");
        b.HasKey(x => x.VerificationId);
        b.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.DeclaredRevision).HasMaxLength(80);
        b.Property(x => x.Decision).HasMaxLength(24).IsRequired();
        b.Property(x => x.Scope).HasMaxLength(80).IsRequired();
        b.Property(x => x.Note).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.DocumentId, x.CreatedAtUtc })
            .HasDatabaseName("IX_DocumentVerification_Org_Document_Time");
    }
}

public sealed class DocumentClassificationReviewConfiguration
    : IEntityTypeConfiguration<DocumentClassificationReview>
{
    public void Configure(EntityTypeBuilder<DocumentClassificationReview> b)
    {
        b.ToTable("DocumentClassificationReviews", "documents");
        b.HasKey(x => x.ReviewId);
        b.Property(x => x.ProposedFamily).HasMaxLength(40);
        b.Property(x => x.ProposedSubtype).HasMaxLength(40);
        b.Property(x => x.Source).HasMaxLength(32);
        b.Property(x => x.Decision).HasMaxLength(24).IsRequired();
        b.Property(x => x.FinalFamily).HasConversion<string>().HasMaxLength(40);
        b.Property(x => x.FinalSubtype).HasConversion<string>().HasMaxLength(40);
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.DocumentId, x.CreatedAtUtc })
            .HasDatabaseName("IX_DocumentClassificationReview_Org_Document_Time");
    }
}

public sealed class DocumentQualityCheckConfiguration : IEntityTypeConfiguration<DocumentQualityCheck>
{
    public void Configure(EntityTypeBuilder<DocumentQualityCheck> b)
    {
        b.ToTable("DocumentQualityChecks", "documents");
        b.HasKey(x => x.CheckId);
        b.Property(x => x.CheckKey).HasMaxLength(40).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Detail).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.DocumentId, x.RunId, x.CheckKey })
            .IsUnique().HasDatabaseName("UX_DocumentQuality_Org_Document_Run_Check");
    }
}
