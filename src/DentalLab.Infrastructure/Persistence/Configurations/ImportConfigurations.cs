// G44: import job table. File bytes never persist (hash + name + size only).

using DentalLab.Domain.Import;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class ImportJobConfiguration : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> b)
    {
        b.ToTable("ImportJobs", "import");
        b.HasKey(x => x.JobId);
        b.Property(x => x.Entity).HasMaxLength(32).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(200).IsRequired();
        b.Property(x => x.FileHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.MappingJson).HasMaxLength(2000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RowsJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.PreviewJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ResultsJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc }).HasDatabaseName("IX_ImportJob_Org_Created");
    }
}
