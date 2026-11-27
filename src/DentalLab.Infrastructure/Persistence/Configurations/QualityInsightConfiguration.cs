// MP26: persisted insight review state only. No quality source record is
// copied or mutated; evidence is a bounded id snapshot.

using DentalLab.Domain.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class QualityInsightConfiguration : IEntityTypeConfiguration<QualityInsight>
{
    public void Configure(EntityTypeBuilder<QualityInsight> b)
    {
        b.ToTable("QualityInsights", "quality");
        b.HasKey(x => x.InsightId);
        b.Property(x => x.InsightKey).HasMaxLength(220).IsRequired();
        b.Property(x => x.Kind).HasMaxLength(40).IsRequired();
        b.Property(x => x.ScopeLabel).HasMaxLength(200).IsRequired();
        b.Property(x => x.MethodVersion).HasMaxLength(40).IsRequired();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Note).HasMaxLength(2000);
        b.Property(x => x.EvidenceJson).HasMaxLength(8000).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.InsightKey }).IsUnique()
            .HasDatabaseName("UX_QualityInsight_Org_Key");
        b.HasIndex(x => new { x.OrgId, x.State, x.UpdatedAtUtc })
            .HasDatabaseName("IX_QualityInsight_Org_State_Updated");
    }
}
