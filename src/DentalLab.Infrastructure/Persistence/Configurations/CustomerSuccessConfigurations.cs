// Feature 41: customer-success segment history mapping (analytics schema,
// additive). Append-only rows; one assignment per clinic per evaluation date.

using DentalLab.Domain.Analytics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CustomerSegmentAssignmentConfiguration : IEntityTypeConfiguration<CustomerSegmentAssignment>
{
    public void Configure(EntityTypeBuilder<CustomerSegmentAssignment> b)
    {
        b.ToTable("CustomerSegmentAssignments", "analytics");
        b.HasKey(x => x.AssignmentId);
        b.Property(x => x.Segment).HasMaxLength(32).IsRequired();
        b.Property(x => x.ReasonFlags).HasMaxLength(200);
        b.HasIndex(x => new { x.OrgId, x.ClinicId, x.EvaluationDateUtc }).IsUnique()
            .HasDatabaseName("IX_CustomerSegment_Org_Clinic_Date");
        b.HasIndex(x => new { x.OrgId, x.Segment })
            .HasDatabaseName("IX_CustomerSegment_Org_Segment");
    }
}
