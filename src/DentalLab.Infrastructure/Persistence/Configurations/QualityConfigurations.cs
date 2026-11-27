// Batch87: quality mappings. Schema `quality`. No cross-schema FKs (ADR-0008):
// case/task/asset links are Guid references checked by services.

using DentalLab.Domain.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class QualityTemplateConfiguration : IEntityTypeConfiguration<QualityTemplate>
{
    public void Configure(EntityTypeBuilder<QualityTemplate> b)
    {
        b.ToTable("QualityTemplates", "quality");
        b.HasKey(x => x.TemplateId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Category).HasMaxLength(64).IsRequired();
        b.Property(x => x.Stage).HasMaxLength(64);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Title }).IsUnique().HasDatabaseName("UX_QualityTemplate_Org_Title");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_QualityTemplate_Org_Status");
    }
}

public sealed class QualityTemplateRevisionConfiguration : IEntityTypeConfiguration<QualityTemplateRevision>
{
    public void Configure(EntityTypeBuilder<QualityTemplateRevision> b)
    {
        b.ToTable("QualityTemplateRevisions", "quality");
        b.HasKey(x => x.RevisionId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.ItemsJson).HasMaxLength(8000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.TemplateId, x.RevisionNumber }).IsUnique().HasDatabaseName("UX_QualityTemplateRevision_Org_Template_Number");
    }
}

public sealed class NonconformanceConfiguration : IEntityTypeConfiguration<Nonconformance>
{
    public void Configure(EntityTypeBuilder<Nonconformance> b)
    {
        b.ToTable("Nonconformances", "quality");
        b.HasKey(x => x.NcrId);
        b.Property(x => x.Category).HasMaxLength(64).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ResolutionNote).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(100);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_Nonconformance_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Nonconformance_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.InspectionId }).HasDatabaseName("IX_Nonconformance_Org_Inspection");
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL").HasDatabaseName("UX_Nonconformance_Org_OpKey");
    }
}

public sealed class QualityInvestigationConfiguration : IEntityTypeConfiguration<QualityInvestigation>
{
    public void Configure(EntityTypeBuilder<QualityInvestigation> b)
    {
        b.ToTable("QualityInvestigations", "quality");
        b.HasKey(x => x.InvestigationId);
        b.Property(x => x.Findings).HasMaxLength(2000);
        b.Property(x => x.Cause).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CauseStatus).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.NcrId }).IsUnique().HasDatabaseName("UX_QualityInvestigation_Org_Ncr");
    }
}

public sealed class CorrectiveActionConfiguration : IEntityTypeConfiguration<CorrectiveAction>
{
    public void Configure(EntityTypeBuilder<CorrectiveAction> b)
    {
        b.ToTable("CorrectiveActions", "quality");
        b.HasKey(x => x.ActionId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.CompletionNote).HasMaxLength(1000);
        b.Property(x => x.VerificationResult).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.EffectivenessResult).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.InvestigationId }).HasDatabaseName("IX_CorrectiveAction_Org_Investigation");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_CorrectiveAction_Org_Status");
    }
}

// Phase 35: append-only effectiveness history. The CorrectiveAction row keeps
// only the latest judgement for fast release gating; prior reviews stay here.
public sealed class CapaEffectivenessReviewConfiguration : IEntityTypeConfiguration<CapaEffectivenessReview>
{
    public void Configure(EntityTypeBuilder<CapaEffectivenessReview> b)
    {
        b.ToTable("CapaEffectivenessReviews", "quality");
        b.HasKey(x => x.ReviewId);
        b.Property(x => x.Method).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Note).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Result).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ActionId, x.ReviewedAtUtc })
            .HasDatabaseName("IX_CapaEffectiveness_Org_Action_Time");
    }
}

// Phase 35: product quality release record. A new row is added for each
// release decision; restrictions preserve the prior approval row.
public sealed class QualityReleaseConfiguration : IEntityTypeConfiguration<QualityRelease>
{
    public void Configure(EntityTypeBuilder<QualityRelease> b)
    {
        b.ToTable("QualityReleases", "quality");
        b.HasKey(x => x.ReleaseId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RequestNote).HasMaxLength(1000);
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.RestrictionReason).HasMaxLength(1000);
        b.Property(x => x.RequestSnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.DecisionSnapshotJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status })
            .HasDatabaseName("IX_QualityRelease_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.RequestedAtUtc })
            .HasDatabaseName("IX_QualityRelease_Org_Case_Time");
    }
}

public sealed class QualityHoldConfiguration : IEntityTypeConfiguration<QualityHold>
{
    public void Configure(EntityTypeBuilder<QualityHold> b)
    {
        b.ToTable("QualityHolds", "quality");
        b.HasKey(x => x.HoldId);
        b.Property(x => x.ScopeKind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ReleaseNote).HasMaxLength(1000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ScopeKind, x.ScopeId, x.Status }).HasDatabaseName("IX_QualityHold_Org_Scope_Status");
    }
}
