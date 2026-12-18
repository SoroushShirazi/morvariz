// Module 07: Advanced Quality Plans persistence (existing `quality` schema).
// Every root/row carries OrgId and a fail-closed tenant filter (see
// OperationsDbContext). Cross-schema references are Guid ids only (ADR-0008).

using DentalLab.Domain.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class QualityProgramSettingsConfiguration : IEntityTypeConfiguration<QualityProgramSettings>
{
    public void Configure(EntityTypeBuilder<QualityProgramSettings> b)
    {
        b.ToTable("QualityProgramSettings", "quality");
        b.HasKey(x => x.OrgId);
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class QualityStageConfiguration : IEntityTypeConfiguration<QualityStage>
{
    public void Configure(EntityTypeBuilder<QualityStage> b)
    {
        b.ToTable("QualityStages", "quality");
        b.HasKey(x => x.StageId);
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.ProductCategory).HasMaxLength(100);
        b.Property(x => x.ProcessKey).HasMaxLength(100);
        b.Property(x => x.GateBehavior).HasMaxLength(32).IsRequired();
        b.Property(x => x.RequiredPermission).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_QualityStage_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.IsActive, x.Sequence }).HasDatabaseName("IX_QualityStage_Org_Active_Seq");
    }
}

public sealed class QualityStageDependencyConfiguration : IEntityTypeConfiguration<QualityStageDependency>
{
    public void Configure(EntityTypeBuilder<QualityStageDependency> b)
    {
        b.ToTable("QualityStageDependencies", "quality");
        b.HasKey(x => x.DependencyId);
        b.HasIndex(x => new { x.OrgId, x.StageId, x.PrerequisiteStageId }).IsUnique()
            .HasDatabaseName("UX_QualityStageDependency_Org_Stage_Prereq");
    }
}

public sealed class QualityPlanConfiguration : IEntityTypeConfiguration<QualityPlan>
{
    public void Configure(EntityTypeBuilder<QualityPlan> b)
    {
        b.ToTable("QualityPlans", "quality");
        b.HasKey(x => x.PlanId);
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_QualityPlan_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_QualityPlan_Org_Status");
    }
}

public sealed class QualityPlanVersionConfiguration : IEntityTypeConfiguration<QualityPlanVersion>
{
    public void Configure(EntityTypeBuilder<QualityPlanVersion> b)
    {
        b.ToTable("QualityPlanVersions", "quality");
        b.HasKey(x => x.PlanVersionId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ChangeReason).HasMaxLength(1000);
        b.Property(x => x.DefinitionJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.PlanId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_QualityPlanVersion_Org_Plan_Number");
        b.HasIndex(x => new { x.OrgId, x.Status, x.Priority }).HasDatabaseName("IX_QualityPlanVersion_Org_Status_Priority");
    }
}

public sealed class QualityPlanApplicabilityRuleConfiguration : IEntityTypeConfiguration<QualityPlanApplicabilityRule>
{
    public void Configure(EntityTypeBuilder<QualityPlanApplicabilityRule> b)
    {
        b.ToTable("QualityPlanApplicabilityRules", "quality");
        b.HasKey(x => x.RuleId);
        b.Property(x => x.RuleKind).HasMaxLength(32).IsRequired();
        b.Property(x => x.MatchValue).HasMaxLength(200);
        b.HasIndex(x => new { x.OrgId, x.PlanVersionId }).HasDatabaseName("IX_QualityPlanRule_Org_Version");
        b.HasIndex(x => new { x.OrgId, x.RuleKind }).HasDatabaseName("IX_QualityPlanRule_Org_Kind");
    }
}

public sealed class QualityInspectionTemplateConfiguration : IEntityTypeConfiguration<QualityInspectionTemplate>
{
    public void Configure(EntityTypeBuilder<QualityInspectionTemplate> b)
    {
        b.ToTable("QualityInspectionTemplates", "quality");
        b.HasKey(x => x.TemplateId);
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Category).HasMaxLength(100);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_QualityPlanTemplate_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_QualityPlanTemplate_Org_Status");
    }
}

public sealed class QualityInspectionTemplateVersionConfiguration : IEntityTypeConfiguration<QualityInspectionTemplateVersion>
{
    public void Configure(EntityTypeBuilder<QualityInspectionTemplateVersion> b)
    {
        b.ToTable("QualityInspectionTemplateVersions", "quality");
        b.HasKey(x => x.TemplateVersionId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.ChangeReason).HasMaxLength(1000);
        b.Property(x => x.SchemaJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.TemplateId, x.VersionNumber }).IsUnique()
            .HasDatabaseName("UX_QualityPlanTemplateVersion_Org_Template_Number");
    }
}

public sealed class QualityPlanInspectionConfiguration : IEntityTypeConfiguration<QualityPlanInspection>
{
    public void Configure(EntityTypeBuilder<QualityPlanInspection> b)
    {
        b.ToTable("QualityPlanInspections", "quality");
        b.HasKey(x => x.InspectionId);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.StageCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.StageName).HasMaxLength(150).IsRequired();
        b.Property(x => x.OperationKey).HasMaxLength(100);
        b.Property(x => x.DecisionOutcome).HasMaxLength(32).IsRequired();
        b.Property(x => x.DecisionSummary).HasMaxLength(2000);
        b.Property(x => x.DecisionJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ResultValuesJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.SnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ReviewNote).HasMaxLength(2000);
        b.Property(x => x.EvidenceNote).HasMaxLength(2000);
        b.Property(x => x.Priority).HasMaxLength(16);
        b.Property(x => x.ConditionalRestrictions).HasMaxLength(1000);
        b.Property(x => x.ConditionalReason).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(200);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_QualityPlanInspection_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.Status, x.DueDateUtc }).HasDatabaseName("IX_QualityPlanInspection_Org_Status_Due");
        b.HasIndex(x => new { x.OrgId, x.PlanVersionId, x.StageCode }).HasDatabaseName("IX_QualityPlanInspection_Org_Plan_Stage");
        b.HasIndex(x => new { x.OrgId, x.AssignedInspectorMembershipId, x.Status }).HasDatabaseName("IX_QualityPlanInspection_Org_Inspector_Status");
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL")
            .HasDatabaseName("UX_QualityPlanInspection_Org_OpKey");
    }
}

public sealed class QualityPlanInspectionResultConfiguration : IEntityTypeConfiguration<QualityPlanInspectionResult>
{
    public void Configure(EntityTypeBuilder<QualityPlanInspectionResult> b)
    {
        b.ToTable("QualityPlanInspectionResults", "quality");
        b.HasKey(x => x.ResultId);
        b.Property(x => x.FieldCode).HasMaxLength(80).IsRequired();
        b.Property(x => x.FieldLabel).HasMaxLength(200).IsRequired();
        b.Property(x => x.FieldType).HasMaxLength(40).IsRequired();
        b.Property(x => x.RawValue).HasMaxLength(2000);
        b.Property(x => x.EnteredUnit).HasMaxLength(32);
        b.Property(x => x.NormalizedUnit).HasMaxLength(32);
        b.Property(x => x.NumericValue).HasPrecision(28, 10);
        b.Property(x => x.NormalizedValue).HasPrecision(28, 10);
        b.Property(x => x.MinSnapshot).HasPrecision(28, 10);
        b.Property(x => x.MaxSnapshot).HasPrecision(28, 10);
        b.Property(x => x.Status).HasMaxLength(24);
        b.Property(x => x.Message).HasMaxLength(1000);
        b.Property(x => x.Criticality).HasMaxLength(16);
        b.Property(x => x.EvaluationJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.InspectionId, x.FieldCode }).IsUnique()
            .HasDatabaseName("UX_QualityPlanInspectionResult_Org_Inspection_Field");
    }
}

public sealed class QualityPlanInspectionEvidenceConfiguration : IEntityTypeConfiguration<QualityPlanInspectionEvidence>
{
    public void Configure(EntityTypeBuilder<QualityPlanInspectionEvidence> b)
    {
        b.ToTable("QualityPlanInspectionEvidence", "quality");
        b.HasKey(x => x.EvidenceId);
        b.Property(x => x.FieldCode).HasMaxLength(80);
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.InspectionId, x.CreatedAtUtc }).HasDatabaseName("IX_QualityPlanEvidence_Org_Inspection_Time");
    }
}

public sealed class QualityInspectionAssignmentHistoryConfiguration : IEntityTypeConfiguration<QualityInspectionAssignmentHistory>
{
    public void Configure(EntityTypeBuilder<QualityInspectionAssignmentHistory> b)
    {
        b.ToTable("QualityInspectionAssignmentHistories", "quality");
        b.HasKey(x => x.AssignmentId);
        b.Property(x => x.Role).HasMaxLength(16).IsRequired();
        b.Property(x => x.Action).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.InspectionId, x.OccurredAtUtc }).HasDatabaseName("IX_QualityInspectionAssignment_Org_Inspection_Time");
    }
}

public sealed class QualityPlanNonconformanceConfiguration : IEntityTypeConfiguration<QualityPlanNonconformance>
{
    public void Configure(EntityTypeBuilder<QualityPlanNonconformance> b)
    {
        b.ToTable("QualityPlanNonconformances", "quality");
        b.HasKey(x => x.NcrId);
        b.Property(x => x.FailedCriteriaJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.Category).HasMaxLength(64).IsRequired();
        b.Property(x => x.Severity).HasMaxLength(16).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Disposition).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.DispositionNote).HasMaxLength(1000);
        b.Property(x => x.ResolutionNote).HasMaxLength(2000);
        b.Property(x => x.OpKey).HasMaxLength(200);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_QualityPlanNcr_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.InspectionId }).HasDatabaseName("IX_QualityPlanNcr_Org_Inspection");
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL")
            .HasDatabaseName("UX_QualityPlanNcr_Org_OpKey");
    }
}

public sealed class QualityPlanHoldConfiguration : IEntityTypeConfiguration<QualityPlanHold>
{
    public void Configure(EntityTypeBuilder<QualityPlanHold> b)
    {
        b.ToTable("QualityPlanHolds", "quality");
        b.HasKey(x => x.HoldId);
        b.Property(x => x.ScopeKind).HasMaxLength(24).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Trigger).HasMaxLength(100).IsRequired();
        b.Property(x => x.RequiredAction).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.ReleaseNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_QualityPlanHold_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.InspectionId }).HasDatabaseName("IX_QualityPlanHold_Org_Inspection");
    }
}
