using DentalLab.Domain.Workflows;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class WorkflowInsightReviewConfiguration
    : IEntityTypeConfiguration<WorkflowInsightReview>
{
    public void Configure(EntityTypeBuilder<WorkflowInsightReview> b)
    {
        b.ToTable("WorkflowInsightReviews", "cases");
        b.HasKey(x => x.ReviewId);
        b.Property(x => x.InsightKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.WorkflowKey).HasMaxLength(40).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Note).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.InsightKey, x.CreatedAtUtc })
            .HasDatabaseName("IX_WorkflowInsightReview_Org_Key_Time");
        b.HasIndex(x => new { x.OrgId, x.WorkflowKey, x.CreatedAtUtc })
            .HasDatabaseName("IX_WorkflowInsightReview_Org_Workflow_Time");
    }
}
