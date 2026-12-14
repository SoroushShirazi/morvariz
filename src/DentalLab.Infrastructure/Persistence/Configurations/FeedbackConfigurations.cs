// G40: feedback table. Append-only by convention (no update/delete paths exist).

using DentalLab.Domain.Feedback;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CaseFeedbackConfiguration : IEntityTypeConfiguration<CaseFeedback>
{
    public void Configure(EntityTypeBuilder<CaseFeedback> b)
    {
        b.ToTable("CaseFeedbacks", "cases");
        b.HasKey(x => x.FeedbackId);
        b.Property(x => x.Comment).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_Feedback_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.Score }).HasDatabaseName("IX_Feedback_Org_Score");
    }
}
