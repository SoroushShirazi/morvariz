// 2026-11-12: organizational structure persistence (schema `org`).

using DentalLab.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class OrgUnitConfiguration : IEntityTypeConfiguration<OrgUnit>
{
    public void Configure(EntityTypeBuilder<OrgUnit> b)
    {
        b.ToTable("OrgUnits", "org");
        b.HasKey(x => x.OrgUnitId);
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ParentId, x.SortOrder }).HasDatabaseName("IX_OrgUnit_Org_Parent_Order");
        b.HasIndex(x => new { x.OrgId, x.Kind, x.IsActive }).HasDatabaseName("IX_OrgUnit_Org_Kind_Active");
    }
}

public sealed class OrgUnitMemberConfiguration : IEntityTypeConfiguration<OrgUnitMember>
{
    public void Configure(EntityTypeBuilder<OrgUnitMember> b)
    {
        b.ToTable("OrgUnitMembers", "org");
        b.HasKey(x => x.OrgUnitMemberId);
        b.HasIndex(x => new { x.OrgId, x.OrgUnitId, x.MembershipId }).IsUnique()
            .HasDatabaseName("UX_OrgUnitMember_Org_Unit_Member");
        b.HasIndex(x => new { x.OrgId, x.MembershipId }).HasDatabaseName("IX_OrgUnitMember_Org_Member");
    }
}

public sealed class JobPositionConfiguration : IEntityTypeConfiguration<JobPosition>
{
    public void Configure(EntityTypeBuilder<JobPosition> b)
    {
        b.ToTable("JobPositions", "org");
        b.HasKey(x => x.JobPositionId);
        b.Property(x => x.Title).HasMaxLength(160).IsRequired();
        b.Property(x => x.Code).HasMaxLength(40);
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.IsActive }).HasDatabaseName("IX_JobPosition_Org_Active");
    }
}

public sealed class MembershipPositionConfiguration : IEntityTypeConfiguration<MembershipPosition>
{
    public void Configure(EntityTypeBuilder<MembershipPosition> b)
    {
        b.ToTable("MembershipPositions", "org");
        b.HasKey(x => x.MembershipPositionId);
        b.HasIndex(x => new { x.OrgId, x.MembershipId, x.EffectiveToUtc })
            .HasDatabaseName("IX_MembershipPosition_Org_Member_Active");
        b.HasIndex(x => new { x.OrgId, x.JobPositionId }).HasDatabaseName("IX_MembershipPosition_Org_Position");
    }
}
