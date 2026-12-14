// Studio: measurement mappings. Schema `studio`. No cross-schema FKs (ADR-0008): case, asset and
// membership links are Guid references re-checked by StudioService.
// Index supports the only hot query: measurements for one case (optionally one asset).

using DentalLab.Domain.Studio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CaseMeasurementConfiguration : IEntityTypeConfiguration<CaseMeasurement>
{
    public void Configure(EntityTypeBuilder<CaseMeasurement> b)
    {
        b.ToTable("CaseMeasurements", "studio");
        b.HasKey(x => x.CaseMeasurementId);
        b.Property(x => x.Label).HasMaxLength(80).IsRequired();
        b.Property(x => x.Tooth).HasMaxLength(8);
        b.Property(x => x.Type).HasMaxLength(20).IsRequired().HasDefaultValue(MeasurementTypes.Distance);
        b.Property(x => x.Method).HasMaxLength(40).IsRequired().HasDefaultValue(MeasurementMethods.Euclidean3D);
        b.Property(x => x.SourceSha256).HasMaxLength(64);
        b.Property(x => x.CoordinateSpace).HasMaxLength(30).IsRequired().HasDefaultValue(MeasurementScopes.MeshLocal);
        b.Property(x => x.UnitState).HasMaxLength(20).IsRequired().HasDefaultValue(MeasurementUnitStates.Unknown);
        b.Property(x => x.UnitLabel).HasMaxLength(40).IsRequired().HasDefaultValue(MeasurementAlgorithm.UnverifiedUnitLabel);
        b.Property(x => x.AnchorsJson).HasMaxLength(4000);
        b.Property(x => x.ResultDetailJson).HasMaxLength(2000);
        b.Property(x => x.PathJson);
        b.Property(x => x.AlgorithmVersion).HasMaxLength(30);
        b.Property(x => x.FeatureKey).HasMaxLength(80);
        b.Property(x => x.Note).HasMaxLength(2000);
        b.Property(x => x.ArchivedAtUtc);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.AssetId, x.CreatedAtUtc })
            .HasDatabaseName("IX_CaseMeasurement_Org_Case_Asset_Time");
    }
}

public sealed class MeasurementUnitDeclarationConfiguration : IEntityTypeConfiguration<MeasurementUnitDeclaration>
{
    public void Configure(EntityTypeBuilder<MeasurementUnitDeclaration> b)
    {
        b.ToTable("MeasurementUnitDeclarations", "studio");
        b.HasKey(x => x.DeclarationId);
        b.Property(x => x.SourceSha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(8).IsRequired();
        b.Property(x => x.UnitState).HasMaxLength(20).IsRequired();
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.AssetId, x.AssetVersion, x.SourceSha256 })
            .IsUnique().HasDatabaseName("IX_MeasurementUnit_Org_Asset_Version_Sha");
    }
}