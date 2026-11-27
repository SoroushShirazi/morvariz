// M05: catalog/pricing mappings. Schema `catalog`. No cross-schema FKs (ADR-0008):
// item↔list↔clinic links are Guid references checked by services (ref-check pattern).

using DentalLab.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CatalogItemConfiguration : IEntityTypeConfiguration<CatalogItem>
{
    public void Configure(EntityTypeBuilder<CatalogItem> b)
    {
        b.ToTable("CatalogItems", "catalog");
        b.HasKey(x => x.ItemId);
        b.Property(x => x.Code).HasMaxLength(32).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Category).HasMaxLength(100).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(32).IsRequired();
        b.Property(x => x.BasePrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_CatalogItem_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.Category }).HasDatabaseName("IX_CatalogItem_Org_Category");
    }
}

public sealed class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> b)
    {
        b.ToTable("PriceLists", "catalog");
        b.HasKey(x => x.ListId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ValidFrom, x.ValidTo }).HasDatabaseName("IX_PriceList_Org_Window");
    }
}

public sealed class PriceListItemConfiguration : IEntityTypeConfiguration<PriceListItem>
{
    public void Configure(EntityTypeBuilder<PriceListItem> b)
    {
        b.ToTable("PriceListItems", "catalog");
        b.HasKey(x => new { x.ListId, x.ItemId });
        b.Property(x => x.UnitPrice).HasColumnType("decimal(19,4)");
    }
}

public sealed class ClinicPriceOverrideConfiguration : IEntityTypeConfiguration<ClinicPriceOverride>
{
    public void Configure(EntityTypeBuilder<ClinicPriceOverride> b)
    {
        b.ToTable("ClinicPriceOverrides", "catalog");
        b.HasKey(x => new { x.ClinicId, x.ItemId });
        b.Property(x => x.UnitPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasIndex(x => x.OrgId).HasDatabaseName("IX_Override_Org");
    }
}
