// MP25: additive forecasting persistence in the existing cases schema.

using DentalLab.Domain.Forecasting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ForecastRunConfiguration : IEntityTypeConfiguration<ForecastRun>
{
    public void Configure(EntityTypeBuilder<ForecastRun> b)
    {
        b.ToTable("ForecastRuns", "cases");
        b.HasKey(x => x.RunId);
        b.Property(x => x.TargetKey).HasMaxLength(40).IsRequired();
        b.Property(x => x.ScopeKind).HasMaxLength(24).IsRequired();
        b.Property(x => x.ModelKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.ModelVersion).HasMaxLength(40).IsRequired();
        b.Property(x => x.Readiness).HasMaxLength(40).IsRequired();
        b.Property(x => x.Method).HasMaxLength(80).IsRequired();
        b.Property(x => x.MetricsJson).HasMaxLength(2000);
        b.Property(x => x.LimitationsJson).HasMaxLength(2000);
        b.Property(x => x.DedupeKey).HasMaxLength(180).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.DedupeKey }).IsUnique()
            .HasDatabaseName("UX_ForecastRun_Org_Dedupe");
        b.HasIndex(x => new { x.OrgId, x.TargetKey, x.GeneratedAtUtc })
            .HasDatabaseName("IX_ForecastRun_Org_Target_Time");
        b.HasIndex(x => new { x.OrgId, x.ScopeKind, x.ScopeId, x.GeneratedAtUtc })
            .HasDatabaseName("IX_ForecastRun_Org_Scope_Time");
    }
}

public sealed class ForecastPointConfiguration : IEntityTypeConfiguration<ForecastPoint>
{
    public void Configure(EntityTypeBuilder<ForecastPoint> b)
    {
        b.ToTable("ForecastPoints", "cases");
        b.HasKey(x => x.PointId);
        b.Property(x => x.SeriesKey).HasMaxLength(80).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(24).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.RunId, x.Ordinal }).IsUnique()
            .HasDatabaseName("UX_ForecastPoint_Org_Run_Ordinal");
        b.HasOne<ForecastRun>().WithMany().HasForeignKey(x => x.RunId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ForecastPoint_ForecastRun");
    }
}

public sealed class ForecastScenarioConfiguration : IEntityTypeConfiguration<ForecastScenario>
{
    public void Configure(EntityTypeBuilder<ForecastScenario> b)
    {
        b.ToTable("ForecastScenarios", "cases");
        b.HasKey(x => x.ScenarioId);
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.InputsJson).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ResultJson).HasMaxLength(12000).IsRequired();
        b.Property(x => x.ModelVersion).HasMaxLength(40).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc })
            .HasDatabaseName("IX_ForecastScenario_Org_Time");
    }
}

public sealed class ForecastFeedbackConfiguration : IEntityTypeConfiguration<ForecastFeedback>
{
    public void Configure(EntityTypeBuilder<ForecastFeedback> b)
    {
        b.ToTable("ForecastFeedback", "cases");
        b.HasKey(x => x.FeedbackId);
        b.Property(x => x.TargetKey).HasMaxLength(40).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc })
            .HasDatabaseName("IX_ForecastFeedback_Org_Time");
    }
}
