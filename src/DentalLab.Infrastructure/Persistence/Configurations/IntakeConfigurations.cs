using DentalLab.Domain.Intake;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CaseIntakeReviewConfiguration : IEntityTypeConfiguration<CaseIntakeReview>
{
    public void Configure(EntityTypeBuilder<CaseIntakeReview> b)
    {
        b.ToTable("CaseIntakeReviews", "cases");
        b.HasKey(x => x.CaseId);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_IntakeReview_Org_Status");
    }
}

public sealed class CaseIntakeDocumentConfiguration : IEntityTypeConfiguration<CaseIntakeDocument>
{
    public void Configure(EntityTypeBuilder<CaseIntakeDocument> b)
    {
        b.ToTable("CaseIntakeDocuments", "cases");
        b.HasKey(x => x.DocumentId);
        b.Property(x => x.FileName).HasMaxLength(300).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        b.Property(x => x.ProcessingStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.ExtractionMethod).HasMaxLength(64).IsRequired();
        b.Property(x => x.ExtractedText).HasColumnType("nvarchar(max)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.AssetId })
            .IsUnique().HasDatabaseName("UX_IntakeDocument_Org_Case_Asset");
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_IntakeDocument_Org_Case");
    }
}

public sealed class CaseIntakeCandidateConfiguration : IEntityTypeConfiguration<CaseIntakeCandidate>
{
    public void Configure(EntityTypeBuilder<CaseIntakeCandidate> b)
    {
        b.ToTable("CaseIntakeCandidates", "cases");
        b.HasKey(x => x.CandidateId);
        b.Property(x => x.FieldKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.SourceType).HasMaxLength(24).IsRequired();
        b.Property(x => x.SourceText).HasMaxLength(2000);
        b.Property(x => x.OriginalValue).HasMaxLength(300);
        b.Property(x => x.NormalizedValue).HasMaxLength(300);
        b.Property(x => x.ProposedValue).HasMaxLength(300);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ReviewNote).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CreatedAtUtc })
            .HasDatabaseName("IX_IntakeCandidate_Org_Case_Time");
    }
}

public sealed class CaseIntakeClarificationConfiguration : IEntityTypeConfiguration<CaseIntakeClarification>
{
    public void Configure(EntityTypeBuilder<CaseIntakeClarification> b)
    {
        b.ToTable("CaseIntakeClarifications", "cases");
        b.HasKey(x => x.ClarificationId);
        b.Property(x => x.FieldKeys).HasMaxLength(400).IsRequired();
        b.Property(x => x.Question).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Response).HasMaxLength(4000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.AskedAtUtc })
            .HasDatabaseName("IX_IntakeClarification_Org_Case_Time");
    }
}
