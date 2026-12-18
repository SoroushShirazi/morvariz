// Module 08: CAPA persistence mappings (new `capa` schema). Every table carries
// OrgId and a fail-closed tenant filter in OperationsDbContext. Cross-module
// references are opaque Guid references (ADR-0008: no cross-schema FKs).

using DentalLab.Domain.Capa;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CapaSettingsConfiguration : IEntityTypeConfiguration<CapaSettings>
{
    public void Configure(EntityTypeBuilder<CapaSettings> b)
    {
        b.ToTable("CapaSettings", "capa");
        b.HasKey(x => x.OrgId);
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class CapaClassificationConfiguration : IEntityTypeConfiguration<CapaClassification>
{
    public void Configure(EntityTypeBuilder<CapaClassification> b)
    {
        b.ToTable("CapaClassifications", "capa");
        b.HasKey(x => x.ClassificationId);
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.DefaultPriority).HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_CapaClassification_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.IsActive, x.SortOrder }).HasDatabaseName("IX_CapaClassification_Org_Active_Sort");
    }
}

public sealed class CapaRiskModelConfiguration : IEntityTypeConfiguration<CapaRiskModel>
{
    public void Configure(EntityTypeBuilder<CapaRiskModel> b)
    {
        b.ToTable("CapaRiskModels", "capa");
        b.HasKey(x => x.RiskModelId);
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Method).HasMaxLength(32).IsRequired();
        b.Property(x => x.ConfigurationJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Limitations).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code, x.Version }).IsUnique().HasDatabaseName("UX_CapaRiskModel_Org_Code_Version");
        b.HasIndex(x => new { x.OrgId, x.IsActive }).HasDatabaseName("IX_CapaRiskModel_Org_Active");
    }
}

public sealed class CapaRecordConfiguration : IEntityTypeConfiguration<CapaRecord>
{
    public void Configure(EntityTypeBuilder<CapaRecord> b)
    {
        b.ToTable("CapaRecords", "capa");
        b.HasKey(x => x.CapaId);
        b.Property(x => x.Reference).HasMaxLength(40).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.ClassificationCode).HasMaxLength(64).IsRequired();
        b.Property(x => x.Status).HasMaxLength(32).IsRequired();
        b.Property(x => x.Priority).HasMaxLength(16).IsRequired();
        b.Property(x => x.PriorityReason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Severity).HasMaxLength(40);
        b.Property(x => x.Visibility).HasMaxLength(16).IsRequired();
        b.Property(x => x.InitialRiskCategory).HasMaxLength(16);
        b.Property(x => x.CurrentRiskCategory).HasMaxLength(16);
        b.Property(x => x.ResidualRiskCategory).HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Reference }).IsUnique().HasDatabaseName("UX_CapaRecord_Org_Reference");
        b.HasIndex(x => new { x.OrgId, x.Status, x.UpdatedAtUtc }).HasDatabaseName("IX_CapaRecord_Org_Status_Updated");
        b.HasIndex(x => new { x.OrgId, x.OwnerMembershipId, x.Status }).HasDatabaseName("IX_CapaRecord_Org_Owner_Status");
        b.HasIndex(x => new { x.OrgId, x.TargetCompletionDate }).HasDatabaseName("IX_CapaRecord_Org_TargetDate");
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_CapaRecord_Org_Case");
        b.HasIndex(x => new { x.OrgId, x.ClassificationCode }).HasDatabaseName("IX_CapaRecord_Org_Classification");
        b.HasIndex(x => new { x.OrgId, x.CreatedAtUtc }).HasDatabaseName("IX_CapaRecord_Org_Created");
    }
}

public sealed class CapaProblemStatementConfiguration : IEntityTypeConfiguration<CapaProblemStatement>
{
    public void Configure(EntityTypeBuilder<CapaProblemStatement> b)
    {
        b.ToTable("CapaProblemStatements", "capa");
        b.HasKey(x => x.StatementId);
        b.Property(x => x.WhatHappened).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ExpectedOutcome).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ActualOutcome).HasMaxLength(1000).IsRequired();
        b.Property(x => x.DetectedWhere).HasMaxLength(300).IsRequired();
        b.Property(x => x.DetectionMethod).HasMaxLength(200).IsRequired();
        b.Property(x => x.ProductProcessInvolved).HasMaxLength(300).IsRequired();
        b.Property(x => x.SupportingRecords).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ConfirmationNotes).HasMaxLength(1000);
        b.Property(x => x.ImmediateImpact).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Version }).IsUnique().HasDatabaseName("UX_CapaProblemStatement_Org_Capa_Version");
    }
}

public sealed class CapaSourceReferenceConfiguration : IEntityTypeConfiguration<CapaSourceReference>
{
    public void Configure(EntityTypeBuilder<CapaSourceReference> b)
    {
        b.ToTable("CapaSourceReferences", "capa");
        b.HasKey(x => x.SourceRefId);
        b.Property(x => x.SourceType).HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(200).IsRequired();
        b.Property(x => x.SourceTitle).HasMaxLength(300).IsRequired();
        b.Property(x => x.SourceSnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Relationship).HasMaxLength(16).IsRequired();
        b.Property(x => x.Rationale).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.SourceType }).HasDatabaseName("IX_CapaSource_Org_Capa_Type");
        b.HasIndex(x => new { x.OrgId, x.SourceType, x.SourceId }).HasDatabaseName("IX_CapaSource_Org_Source");
    }
}

public sealed class CapaRelatedIncidentConfiguration : IEntityTypeConfiguration<CapaRelatedIncident>
{
    public void Configure(EntityTypeBuilder<CapaRelatedIncident> b)
    {
        b.ToTable("CapaRelatedIncidents", "capa");
        b.HasKey(x => x.RelationId);
        b.Property(x => x.SourceType).HasMaxLength(40).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(200).IsRequired();
        b.Property(x => x.SourceTitle).HasMaxLength(300).IsRequired();
        b.Property(x => x.State).HasMaxLength(32).IsRequired();
        b.Property(x => x.MatchedDimensionsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Rationale).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.State }).HasDatabaseName("IX_CapaRelatedIncident_Org_Capa_State");
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.SourceType, x.SourceId }).HasDatabaseName("IX_CapaRelatedIncident_Org_Capa_Source");
    }
}

public sealed class CapaStatusHistoryConfiguration : IEntityTypeConfiguration<CapaStatusHistory>
{
    public void Configure(EntityTypeBuilder<CapaStatusHistory> b)
    {
        b.ToTable("CapaStatusHistories", "capa");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.FromStatus).HasMaxLength(32);
        b.Property(x => x.ToStatus).HasMaxLength(32).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        b.Property(x => x.LinkedRecordType).HasMaxLength(60);
        b.Property(x => x.MetadataJson).HasColumnType("nvarchar(max)");
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.OccurredAtUtc }).HasDatabaseName("IX_CapaStatusHistory_Org_Capa_Time");
    }
}

public sealed class CapaScopeAssessmentConfiguration : IEntityTypeConfiguration<CapaScopeAssessment>
{
    public void Configure(EntityTypeBuilder<CapaScopeAssessment> b)
    {
        b.ToTable("CapaScopeAssessments", "capa");
        b.HasKey(x => x.ScopeId);
        b.Property(x => x.ScopeType).HasMaxLength(40).IsRequired();
        b.Property(x => x.ScopeDescription).HasMaxLength(2000).IsRequired();
        b.Property(x => x.KnownAffectedJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.PotentiallyAffectedJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.InspectedJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ExcludedJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ExclusionReasons).HasMaxLength(2000).IsRequired();
        b.Property(x => x.RemainingUncertainties).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Version }).IsUnique().HasDatabaseName("UX_CapaScope_Org_Capa_Version");
    }
}

public sealed class CapaImpactAssessmentConfiguration : IEntityTypeConfiguration<CapaImpactAssessment>
{
    public void Configure(EntityTypeBuilder<CapaImpactAssessment> b)
    {
        b.ToTable("CapaImpactAssessments", "capa");
        b.HasKey(x => x.ImpactId);
        b.Property(x => x.AffectedProducts).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ProductionDelays).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Rework).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Scrap).HasMaxLength(2000).IsRequired();
        b.Property(x => x.AdditionalInspection).HasMaxLength(2000).IsRequired();
        b.Property(x => x.DeliveryDelays).HasMaxLength(2000).IsRequired();
        b.Property(x => x.MaterialWaste).HasMaxLength(2000).IsRequired();
        b.Property(x => x.EquipmentDowntime).HasMaxLength(2000).IsRequired();
        b.Property(x => x.CustomerDissatisfaction).HasMaxLength(2000).IsRequired();
        b.Property(x => x.OperationalDisruption).HasMaxLength(2000).IsRequired();
        b.Property(x => x.OtherImpacts).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000).IsRequired();
        b.Property(x => x.AdditionalCostAmount).HasPrecision(18, 2);
        b.Property(x => x.AdditionalCostCurrency).HasMaxLength(3);
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Version }).IsUnique().HasDatabaseName("UX_CapaImpact_Org_Capa_Version");
    }
}

public sealed class CapaContainmentActionConfiguration : IEntityTypeConfiguration<CapaContainmentAction>
{
    public void Configure(EntityTypeBuilder<CapaContainmentAction> b)
    {
        b.ToTable("CapaContainmentActions", "capa");
        b.HasKey(x => x.ContainmentId);
        b.Property(x => x.Reference).HasMaxLength(80).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.TargetScope).HasMaxLength(500).IsRequired();
        b.Property(x => x.AffectedRecordIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Priority).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(32).IsRequired();
        b.Property(x => x.IntegrationType).HasMaxLength(40).IsRequired();
        b.Property(x => x.EvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.CompletionNote).HasMaxLength(1000);
        b.Property(x => x.LastReviewNote).HasMaxLength(1000);
        b.Property(x => x.ReleaseReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Status }).HasDatabaseName("IX_CapaContainment_Org_Capa_Status");
        b.HasIndex(x => new { x.OrgId, x.Status, x.NextReviewDate }).HasDatabaseName("IX_CapaContainment_Org_Status_Review");
        b.HasIndex(x => new { x.OrgId, x.LinkedQualityHoldId }).HasDatabaseName("IX_CapaContainment_Org_QualityHold");
    }
}

public sealed class CapaRiskAssessmentConfiguration : IEntityTypeConfiguration<CapaRiskAssessment>
{
    public void Configure(EntityTypeBuilder<CapaRiskAssessment> b)
    {
        b.ToTable("CapaRiskAssessments", "capa");
        b.HasKey(x => x.AssessmentId);
        b.Property(x => x.Kind).HasMaxLength(24).IsRequired();
        b.Property(x => x.InputsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Score).HasPrecision(18, 4);
        b.Property(x => x.Category).HasMaxLength(16).IsRequired();
        b.Property(x => x.Rationale).HasMaxLength(2000).IsRequired();
        b.Property(x => x.EvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.ReviewNote).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Kind, x.Status }).HasDatabaseName("IX_CapaRiskAssessment_Org_Capa_Kind_Status");
    }
}

public sealed class CapaInvestigationConfiguration : IEntityTypeConfiguration<CapaInvestigation>
{
    public void Configure(EntityTypeBuilder<CapaInvestigation> b)
    {
        b.ToTable("CapaInvestigations", "capa");
        b.HasKey(x => x.InvestigationId);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.Objective).HasMaxLength(2000).IsRequired();
        b.Property(x => x.MainQuestionsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ScopeSummary).HasMaxLength(2000).IsRequired();
        b.Property(x => x.RequiredEvidence).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ConclusionOutcome).HasMaxLength(16);
        b.Property(x => x.ConfirmedProblem).HasMaxLength(3000);
        b.Property(x => x.ScopeConclusion).HasMaxLength(2000);
        b.Property(x => x.ImpactConclusion).HasMaxLength(2000);
        b.Property(x => x.VerifiedRootCauseSummary).HasMaxLength(3000);
        b.Property(x => x.ContributingFactorsSummary).HasMaxLength(3000);
        b.Property(x => x.UnresolvedUncertainties).HasMaxLength(2000);
        b.Property(x => x.SupportingEvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ContradictoryEvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.RecommendedActionAreas).HasMaxLength(2000);
        b.Property(x => x.ReviewNote).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Status }).HasDatabaseName("IX_CapaInvestigation_Org_Capa_Status");
        b.HasIndex(x => new { x.OrgId, x.LeadInvestigatorMembershipId }).HasDatabaseName("IX_CapaInvestigation_Org_Lead");
    }
}

public sealed class CapaInvestigationParticipantConfiguration : IEntityTypeConfiguration<CapaInvestigationParticipant>
{
    public void Configure(EntityTypeBuilder<CapaInvestigationParticipant> b)
    {
        b.ToTable("CapaInvestigationParticipants", "capa");
        b.HasKey(x => x.ParticipantId);
        b.Property(x => x.Role).HasMaxLength(32).IsRequired();
        b.Property(x => x.Responsibility).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.InvestigationId, x.MembershipId }).IsUnique()
            .HasDatabaseName("UX_CapaInvestigationParticipant_Org_Investigation_Member");
    }
}

public sealed class CapaInvestigationActivityConfiguration : IEntityTypeConfiguration<CapaInvestigationActivity>
{
    public void Configure(EntityTypeBuilder<CapaInvestigationActivity> b)
    {
        b.ToTable("CapaInvestigationActivities", "capa");
        b.HasKey(x => x.ActivityId);
        b.Property(x => x.Kind).HasMaxLength(40).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.RecordsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Outcome).HasMaxLength(1000);
        b.HasIndex(x => new { x.OrgId, x.InvestigationId, x.PerformedAtUtc }).HasDatabaseName("IX_CapaActivity_Org_Investigation_Time");
    }
}

public sealed class CapaEvidenceConfiguration : IEntityTypeConfiguration<CapaEvidence>
{
    public void Configure(EntityTypeBuilder<CapaEvidence> b)
    {
        b.ToTable("CapaEvidence", "capa");
        b.HasKey(x => x.EvidenceId);
        b.Property(x => x.Category).HasMaxLength(24).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.SourceReference).HasMaxLength(300);
        b.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.UploadedAtUtc }).HasDatabaseName("IX_CapaEvidence_Org_Capa_Time");
        b.HasIndex(x => new { x.OrgId, x.ActionId }).HasDatabaseName("IX_CapaEvidence_Org_Action");
    }
}

public sealed class CapaFindingConfiguration : IEntityTypeConfiguration<CapaFinding>
{
    public void Configure(EntityTypeBuilder<CapaFinding> b)
    {
        b.ToTable("CapaFindings", "capa");
        b.HasKey(x => x.FindingId);
        b.Property(x => x.Reference).HasMaxLength(80).IsRequired();
        b.Property(x => x.Description).HasMaxLength(3000).IsRequired();
        b.Property(x => x.Category).HasMaxLength(60).IsRequired();
        b.Property(x => x.Confidence).HasMaxLength(80);
        b.Property(x => x.EvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.SourceRecordsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ReviewNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Status }).HasDatabaseName("IX_CapaFinding_Org_Capa_Status");
        b.HasIndex(x => new { x.OrgId, x.InvestigationId }).HasDatabaseName("IX_CapaFinding_Org_Investigation");
    }
}

public sealed class CapaRcaAnalysisConfiguration : IEntityTypeConfiguration<CapaRcaAnalysis>
{
    public void Configure(EntityTypeBuilder<CapaRcaAnalysis> b)
    {
        b.ToTable("CapaRcaAnalyses", "capa");
        b.HasKey(x => x.AnalysisId);
        b.Property(x => x.Method).HasMaxLength(32).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.DataJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.InvestigationId, x.Method }).HasDatabaseName("IX_CapaRcaAnalysis_Org_Investigation_Method");
    }
}

public sealed class CapaRootCauseConfiguration : IEntityTypeConfiguration<CapaRootCause>
{
    public void Configure(EntityTypeBuilder<CapaRootCause> b)
    {
        b.ToTable("CapaRootCauses", "capa");
        b.HasKey(x => x.RootCauseId);
        b.Property(x => x.Reference).HasMaxLength(80).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Category).HasMaxLength(32).IsRequired();
        b.Property(x => x.ProcessReference).HasMaxLength(300);
        b.Property(x => x.MaterialReference).HasMaxLength(300);
        b.Property(x => x.ProductionOperation).HasMaxLength(300);
        b.Property(x => x.CompetencyReference).HasMaxLength(300);
        b.Property(x => x.HowItExplains).HasMaxLength(3000).IsRequired();
        b.Property(x => x.SupportingEvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ContradictoryEvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.AlternativeExplanations).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ReproductionTestingNotes).HasMaxLength(2000);
        b.Property(x => x.NecessaryContributingFactors).HasMaxLength(2000);
        b.Property(x => x.SufficientJustification).HasMaxLength(3000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ValidationNote).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Status }).HasDatabaseName("IX_CapaRootCause_Org_Capa_Status");
        b.HasIndex(x => new { x.OrgId, x.InvestigationId }).HasDatabaseName("IX_CapaRootCause_Org_Investigation");
    }
}

public sealed class CapaContributingFactorConfiguration : IEntityTypeConfiguration<CapaContributingFactor>
{
    public void Configure(EntityTypeBuilder<CapaContributingFactor> b)
    {
        b.ToTable("CapaContributingFactors", "capa");
        b.HasKey(x => x.FactorId);
        b.Property(x => x.Category).HasMaxLength(32).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000).IsRequired();
        b.Property(x => x.EvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Status }).HasDatabaseName("IX_CapaContributingFactor_Org_Capa_Status");
    }
}

public sealed class CapaActionConfiguration : IEntityTypeConfiguration<CapaAction>
{
    public void Configure(EntityTypeBuilder<CapaAction> b)
    {
        b.ToTable("CapaActions", "capa");
        b.HasKey(x => x.ActionId);
        b.Property(x => x.Type).HasMaxLength(16).IsRequired();
        b.Property(x => x.Category).HasMaxLength(40).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ExpectedOutcome).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Rationale).HasMaxLength(1500).IsRequired();
        b.Property(x => x.TargetScope).HasMaxLength(300).IsRequired();
        b.Property(x => x.AffectedRecordIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Priority).HasMaxLength(16).IsRequired();
        b.Property(x => x.CompletionNote).HasMaxLength(2000);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.BlockedReason).HasMaxLength(1000);
        b.Property(x => x.ChangeType).HasMaxLength(40).IsRequired();
        b.Property(x => x.ChangeTargetReference).HasMaxLength(300);
        b.Property(x => x.ChangePlanJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ChangeStatus).HasMaxLength(24).IsRequired();
        b.Property(x => x.ChangeFailureReason).HasMaxLength(1000);
        b.Property(x => x.PreventiveCoverageJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Type, x.Status }).HasDatabaseName("IX_CapaAction_Org_Capa_Type_Status");
        b.HasIndex(x => new { x.OrgId, x.OwnerMembershipId, x.Status, x.DueDate }).HasDatabaseName("IX_CapaAction_Org_Owner_Status_Due");
        b.HasIndex(x => new { x.OrgId, x.Status, x.DueDate }).HasDatabaseName("IX_CapaAction_Org_Status_Due");
    }
}

public sealed class CapaActionApprovalConfiguration : IEntityTypeConfiguration<CapaActionApproval>
{
    public void Configure(EntityTypeBuilder<CapaActionApproval> b)
    {
        b.ToTable("CapaActionApprovals", "capa");
        b.HasKey(x => x.ApprovalId);
        b.Property(x => x.Decision).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ActionStatusSnapshot).HasMaxLength(24).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.ActionId, x.DecidedAtUtc }).HasDatabaseName("IX_CapaActionApproval_Org_Action_Time");
    }
}

public sealed class CapaActionDependencyConfiguration : IEntityTypeConfiguration<CapaActionDependency>
{
    public void Configure(EntityTypeBuilder<CapaActionDependency> b)
    {
        b.ToTable("CapaActionDependencies", "capa");
        b.HasKey(x => x.DependencyId);
        b.HasIndex(x => new { x.OrgId, x.ActionId, x.DependsOnActionId }).IsUnique()
            .HasDatabaseName("UX_CapaActionDependency_Org_Action_Depends");
        b.HasIndex(x => new { x.OrgId, x.DependsOnActionId }).HasDatabaseName("IX_CapaActionDependency_Org_Depends");
    }
}

public sealed class CapaActionHistoryConfiguration : IEntityTypeConfiguration<CapaActionHistory>
{
    public void Configure(EntityTypeBuilder<CapaActionHistory> b)
    {
        b.ToTable("CapaActionHistories", "capa");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.Action).HasMaxLength(60).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(2000);
        b.Property(x => x.DetailsJson).HasColumnType("nvarchar(max)");
        b.HasIndex(x => new { x.OrgId, x.ActionId, x.OccurredAtUtc }).HasDatabaseName("IX_CapaActionHistory_Org_Action_Time");
    }
}

public sealed class CapaDeadlineExtensionConfiguration : IEntityTypeConfiguration<CapaDeadlineExtension>
{
    public void Configure(EntityTypeBuilder<CapaDeadlineExtension> b)
    {
        b.ToTable("CapaDeadlineExtensions", "capa");
        b.HasKey(x => x.ExtensionId);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ActionId, x.RequestedAtUtc }).HasDatabaseName("IX_CapaDeadlineExtension_Org_Action_Time");
    }
}

public sealed class CapaEffectivenessPlanConfiguration : IEntityTypeConfiguration<CapaEffectivenessPlan>
{
    public void Configure(EntityTypeBuilder<CapaEffectivenessPlan> b)
    {
        b.ToTable("CapaEffectivenessPlans", "capa");
        b.HasKey(x => x.PlanId);
        b.Property(x => x.ExpectedOutcome).HasMaxLength(2000).IsRequired();
        b.Property(x => x.CriteriaJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.BaselineJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ReviewFrequency).HasMaxLength(24).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.ApprovalNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Status }).HasDatabaseName("IX_CapaEffectivenessPlan_Org_Capa_Status");
    }
}

public sealed class CapaEffectivenessCheckConfiguration : IEntityTypeConfiguration<CapaEffectivenessCheck>
{
    public void Configure(EntityTypeBuilder<CapaEffectivenessCheck> b)
    {
        b.ToTable("CapaEffectivenessChecks", "capa");
        b.HasKey(x => x.CheckId);
        b.Property(x => x.MeasurementsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.DataSources).HasMaxLength(1000).IsRequired();
        b.Property(x => x.EvidenceIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.EvaluationJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ComputedResult).HasMaxLength(32).IsRequired();
        b.Property(x => x.Result).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.ReviewNote).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Status }).HasDatabaseName("IX_CapaEffectivenessCheck_Org_Capa_Status");
        b.HasIndex(x => new { x.OrgId, x.PlanId, x.SubmittedAtUtc }).HasDatabaseName("IX_CapaEffectivenessCheck_Org_Plan_Time");
    }
}

public sealed class CapaRecurrenceMonitorConfiguration : IEntityTypeConfiguration<CapaRecurrenceMonitor>
{
    public void Configure(EntityTypeBuilder<CapaRecurrenceMonitor> b)
    {
        b.ToTable("CapaRecurrenceMonitors", "capa");
        b.HasKey(x => x.MonitorId);
        b.Property(x => x.Scope).HasMaxLength(1000).IsRequired();
        b.Property(x => x.IndicatorsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.LastCheckSummary).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Status }).HasDatabaseName("IX_CapaRecurrenceMonitor_Org_Capa_Status");
        b.HasIndex(x => new { x.OrgId, x.Status, x.EndDate }).HasDatabaseName("IX_CapaRecurrenceMonitor_Org_Status_End");
    }
}

public sealed class CapaClosureDecisionConfiguration : IEntityTypeConfiguration<CapaClosureDecision>
{
    public void Configure(EntityTypeBuilder<CapaClosureDecision> b)
    {
        b.ToTable("CapaClosureDecisions", "capa");
        b.HasKey(x => x.DecisionId);
        b.Property(x => x.Decision).HasMaxLength(16).IsRequired();
        b.Property(x => x.PreviousStatus).HasMaxLength(32).IsRequired();
        b.Property(x => x.RequestSummary).HasMaxLength(2000).IsRequired();
        b.Property(x => x.EffectivenessSummary).HasMaxLength(2000).IsRequired();
        b.Property(x => x.UnresolvedLimitations).HasMaxLength(2000).IsRequired();
        b.Property(x => x.PostClosureMonitoring).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ReviewNote).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.Decision }).HasDatabaseName("IX_CapaClosureDecision_Org_Capa_Decision");
    }
}

public sealed class CapaReopeningRecordConfiguration : IEntityTypeConfiguration<CapaReopeningRecord>
{
    public void Configure(EntityTypeBuilder<CapaReopeningRecord> b)
    {
        b.ToTable("CapaReopeningRecords", "capa");
        b.HasKey(x => x.ReopenId);
        b.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        b.Property(x => x.NewScope).HasMaxLength(2000);
        b.Property(x => x.UpdatedActionRequirements).HasMaxLength(2000);
        b.HasIndex(x => new { x.OrgId, x.CapaId, x.ReopenedAtUtc }).HasDatabaseName("IX_CapaReopening_Org_Capa_Time");
    }
}

public sealed class CapaCollaborationLinkConfiguration : IEntityTypeConfiguration<CapaCollaborationLink>
{
    public void Configure(EntityTypeBuilder<CapaCollaborationLink> b)
    {
        b.ToTable("CapaCollaborationLinks", "capa");
        b.HasKey(x => x.LinkId);
        b.HasIndex(x => new { x.OrgId, x.CapaId }).HasDatabaseName("IX_CapaCollaborationLink_Org_Capa");
        b.HasIndex(x => new { x.OrgId, x.ConversationId }).IsUnique().HasDatabaseName("UX_CapaCollaborationLink_Org_Conversation");
    }
}
