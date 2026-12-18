// Module 09: EF Core mappings for the `costing` schema. Every table is
// tenant-scoped by OrgId with fail-closed query filters in OperationsDbContext.
// Amounts/quantities use explicit decimal precisions; optimistic concurrency uses
// SQL Server rowversion. No cross-schema foreign keys (ADR-0008).

using DentalLab.Domain.Costing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class CostingSettingsConfiguration : IEntityTypeConfiguration<CostingSettings>
{
    public void Configure(EntityTypeBuilder<CostingSettings> b)
    {
        b.ToTable("CostingSettings", "costing");
        b.HasKey(x => x.OrgId);
        b.Property(x => x.ReportingCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.RevenueBasis).HasMaxLength(32).IsRequired();
        b.Property(x => x.TargetGrossMarginPercent).HasPrecision(9, 4);
        b.Property(x => x.LowMarginThresholdPercent).HasPrecision(9, 4);
        b.Property(x => x.VarianceTolerancePercent).HasPrecision(9, 4);
        b.Property(x => x.RequiredCostCategoriesJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.MaterialCategoryRulesJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class CostCategoryConfiguration : IEntityTypeConfiguration<CostCategory>
{
    public void Configure(EntityTypeBuilder<CostCategory> b)
    {
        b.ToTable("CostCategories", "costing");
        b.HasKey(x => x.CategoryId);
        b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.Classification).HasMaxLength(16).IsRequired();
        b.Property(x => x.Kind).HasMaxLength(32).IsRequired();
        b.Property(x => x.CostBehavior).HasMaxLength(16).IsRequired();
        b.Property(x => x.DefaultAllocationMethod).HasMaxLength(32).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code }).IsUnique().HasDatabaseName("UX_CostCategory_Org_Code");
        b.HasIndex(x => new { x.OrgId, x.IsActive, x.SortOrder }).HasDatabaseName("IX_CostCategory_Org_Active_Sort");
    }
}

public sealed class CostPolicyConfiguration : IEntityTypeConfiguration<CostPolicy>
{
    public void Configure(EntityTypeBuilder<CostPolicy> b)
    {
        b.ToTable("CostPolicies", "costing");
        b.HasKey(x => x.PolicyId);
        b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.CostingMethod).HasMaxLength(32).IsRequired();
        b.Property(x => x.RoundingPolicy).HasMaxLength(32).IsRequired();
        b.Property(x => x.VarianceThresholdPercent).HasPrecision(9, 4);
        b.Property(x => x.RequiredSourceDataJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ChangeReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code, x.Version }).IsUnique().HasDatabaseName("UX_CostPolicy_Org_Code_Version");
        b.HasIndex(x => new { x.OrgId, x.Status, x.EffectiveFrom }).HasDatabaseName("IX_CostPolicy_Org_Status_Effective");
    }
}

public sealed class CostRateConfiguration : IEntityTypeConfiguration<CostRate>
{
    public void Configure(EntityTypeBuilder<CostRate> b)
    {
        b.ToTable("CostRates", "costing");
        b.HasKey(x => x.RateId);
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.RateType).HasMaxLength(16).IsRequired();
        b.Property(x => x.ScopeType).HasMaxLength(16).IsRequired();
        b.Property(x => x.CostCategoryCode).HasMaxLength(40);
        b.Property(x => x.Amount).HasPrecision(19, 6);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.RateUnit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.SourceDocument).HasMaxLength(500).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.RateType, x.ScopeType, x.ResourceId, x.Version }).IsUnique().HasDatabaseName("UX_CostRate_Org_Type_Scope_Resource_Version");
        b.HasIndex(x => new { x.OrgId, x.Status, x.RateType, x.ScopeType, x.ResourceId, x.EffectiveFrom }).HasDatabaseName("IX_CostRate_Org_Status_Type_Scope_Resource_Date");
    }
}

public sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> b)
    {
        b.ToTable("ExchangeRates", "costing");
        b.HasKey(x => x.ExchangeRateId);
        b.Property(x => x.FromCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.ToCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Rate).HasPrecision(19, 10);
        b.Property(x => x.Source).HasMaxLength(200).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1000);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.FromCurrency, x.ToCurrency, x.EffectiveDate, x.Version }).IsUnique().HasDatabaseName("UX_ExchangeRate_Org_Pair_Date_Version");
        b.HasIndex(x => new { x.OrgId, x.FromCurrency, x.ToCurrency, x.Status, x.EffectiveDate }).HasDatabaseName("IX_ExchangeRate_Org_Pair_Status_Date");
    }
}

public sealed class CostEstimateConfiguration : IEntityTypeConfiguration<CostEstimate>
{
    public void Configure(EntityTypeBuilder<CostEstimate> b)
    {
        b.ToTable("CostEstimates", "costing");
        b.HasKey(x => x.EstimateId);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(120);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.UpdatedAtUtc }).HasDatabaseName("IX_CostEstimate_Org_Case_Updated");
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey }).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL").HasDatabaseName("UX_CostEstimate_Org_OpKey");
    }
}

public sealed class CostEstimateVersionConfiguration : IEntityTypeConfiguration<CostEstimateVersion>
{
    public void Configure(EntityTypeBuilder<CostEstimateVersion> b)
    {
        b.ToTable("CostEstimateVersions", "costing");
        b.HasKey(x => x.EstimateVersionId);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.CostingCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Completeness).HasMaxLength(32).IsRequired();
        b.Property(x => x.TotalDirect).HasPrecision(19, 4);
        b.Property(x => x.TotalIndirect).HasPrecision(19, 4);
        b.Property(x => x.TotalCost).HasPrecision(19, 4);
        b.Property(x => x.TotalMaterial).HasPrecision(19, 4);
        b.Property(x => x.TotalConsumables).HasPrecision(19, 4);
        b.Property(x => x.TotalLabor).HasPrecision(19, 4);
        b.Property(x => x.TotalEquipment).HasPrecision(19, 4);
        b.Property(x => x.TotalExternalServices).HasPrecision(19, 4);
        b.Property(x => x.TotalRework).HasPrecision(19, 4);
        b.Property(x => x.TotalScrap).HasPrecision(19, 4);
        b.Property(x => x.TotalPackagingDelivery).HasPrecision(19, 4);
        b.Property(x => x.TotalOverhead).HasPrecision(19, 4);
        b.Property(x => x.MissingInputsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.CalculationSnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ChangeReason).HasMaxLength(1000);
        b.Property(x => x.RejectionReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.EstimateId, x.VersionNumber }).IsUnique().HasDatabaseName("UX_CostEstimateVersion_Org_Estimate_Version");
    }
}

public sealed class CostEstimateLineConfiguration : IEntityTypeConfiguration<CostEstimateLine>
{
    public void Configure(EntityTypeBuilder<CostEstimateLine> b)
    {
        b.ToTable("CostEstimateLines", "costing");
        b.HasKey(x => x.EstimateLineId);
        b.Property(x => x.CategoryCode).HasMaxLength(40).IsRequired();
        b.Property(x => x.Classification).HasMaxLength(16).IsRequired();
        b.Property(x => x.Kind).HasMaxLength(32).IsRequired();
        b.Property(x => x.Description).HasMaxLength(300).IsRequired();
        b.Property(x => x.SourceType).HasMaxLength(60).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 6);
        b.Property(x => x.UnitRate).HasPrecision(19, 6);
        b.Property(x => x.RateSource).HasMaxLength(24).IsRequired();
        b.Property(x => x.AssumptionNote).HasMaxLength(500);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.HasIndex(x => new { x.OrgId, x.EstimateVersionId, x.SortOrder }).HasDatabaseName("IX_CostEstimateLine_Org_Version_Sort");
    }
}

public sealed class CostEntryConfiguration : IEntityTypeConfiguration<CostEntry>
{
    public void Configure(EntityTypeBuilder<CostEntry> b)
    {
        b.ToTable("CostEntries", "costing");
        b.HasKey(x => x.EntryId);
        b.Property(x => x.CategoryCode).HasMaxLength(40).IsRequired();
        b.Property(x => x.Classification).HasMaxLength(16).IsRequired();
        b.Property(x => x.CostKind).HasMaxLength(32).IsRequired();
        b.Property(x => x.SourceModule).HasMaxLength(24).IsRequired();
        b.Property(x => x.SourceRecordType).HasMaxLength(80).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(300).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(19, 6);
        b.Property(x => x.Unit).HasMaxLength(16).IsRequired();
        b.Property(x => x.UnitRate).HasPrecision(19, 6);
        b.Property(x => x.OriginalAmount).HasPrecision(19, 4);
        b.Property(x => x.OriginalCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.ExchangeRate).HasPrecision(19, 10);
        b.Property(x => x.ConvertedAmount).HasPrecision(19, 4);
        b.Property(x => x.ReportingCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.EntryState).HasMaxLength(16).IsRequired();
        b.Property(x => x.CalculationSnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Notes).HasMaxLength(1500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_CostEntry_Org_IdempotencyKey");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.EntryState }).HasDatabaseName("IX_CostEntry_Org_Case_State");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CategoryCode }).HasDatabaseName("IX_CostEntry_Org_Case_Category");
        b.HasIndex(x => new { x.OrgId, x.SourceModule, x.SourceRecordType, x.SourceRecordId }).HasDatabaseName("IX_CostEntry_Org_Source");
        b.HasIndex(x => new { x.OrgId, x.EffectiveDate }).HasDatabaseName("IX_CostEntry_Org_EffectiveDate");
        b.HasIndex(x => new { x.OrgId, x.EntryState, x.RecordedAtUtc }).HasDatabaseName("IX_CostEntry_Org_State_Recorded");
    }
}

public sealed class CostEntryHistoryConfiguration : IEntityTypeConfiguration<CostEntryHistory>
{
    public void Configure(EntityTypeBuilder<CostEntryHistory> b)
    {
        b.ToTable("CostEntryHistories", "costing");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.Action).HasMaxLength(60).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.DetailsJson).HasColumnType("nvarchar(max)");
        b.HasIndex(x => new { x.OrgId, x.EntryId, x.OccurredAtUtc }).HasDatabaseName("IX_CostEntryHistory_Org_Entry_Time");
    }
}

public sealed class LaborEntryConfiguration : IEntityTypeConfiguration<LaborEntry>
{
    public void Configure(EntityTypeBuilder<LaborEntry> b)
    {
        b.ToTable("LaborEntries", "costing");
        b.HasKey(x => x.LaborEntryId);
        b.Property(x => x.LaborCategory).HasMaxLength(24).IsRequired();
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.AdjustmentReason).HasMaxLength(500);
        b.Property(x => x.RejectionReason).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(120);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL").HasDatabaseName("UX_LaborEntry_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_LaborEntry_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.TechnicianMembershipId, x.StartAtUtc, x.EndAtUtc }).HasDatabaseName("IX_LaborEntry_Org_Tech_Time");
    }
}

public sealed class EquipmentUsageEntryConfiguration : IEntityTypeConfiguration<EquipmentUsageEntry>
{
    public void Configure(EntityTypeBuilder<EquipmentUsageEntry> b)
    {
        b.ToTable("EquipmentUsageEntries", "costing");
        b.HasKey(x => x.UsageId);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.AdjustmentReason).HasMaxLength(500);
        b.Property(x => x.RejectionReason).HasMaxLength(1000);
        b.Property(x => x.OpKey).HasMaxLength(120);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL").HasDatabaseName("UX_EquipmentUsage_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_EquipmentUsage_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.StartedAtUtc, x.EndedAtUtc }).HasDatabaseName("IX_EquipmentUsage_Org_Equipment_Time");
    }
}

public sealed class SharedEquipmentBatchConfiguration : IEntityTypeConfiguration<SharedEquipmentBatch>
{
    public void Configure(EntityTypeBuilder<SharedEquipmentBatch> b)
    {
        b.ToTable("SharedEquipmentBatches", "costing");
        b.HasKey(x => x.BatchId);
        b.Property(x => x.TotalQuantity).HasPrecision(19, 6);
        b.Property(x => x.AllocationMethod).HasMaxLength(24).IsRequired();
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.RejectionReason).HasMaxLength(1000);
        b.Property(x => x.ResultSnapshotJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.OpKey).HasMaxLength(120);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.OpKey }).IsUnique().HasFilter("[OpKey] IS NOT NULL").HasDatabaseName("UX_SharedEquipmentBatch_Org_OpKey");
        b.HasIndex(x => new { x.OrgId, x.EquipmentId, x.WorkDate }).HasDatabaseName("IX_SharedEquipmentBatch_Org_Equipment_Date");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_SharedEquipmentBatch_Org_Status");
    }
}

public sealed class SharedEquipmentBatchAllocationConfiguration : IEntityTypeConfiguration<SharedEquipmentBatchAllocation>
{
    public void Configure(EntityTypeBuilder<SharedEquipmentBatchAllocation> b)
    {
        b.ToTable("SharedEquipmentBatchAllocations", "costing");
        b.HasKey(x => x.AllocationId);
        b.Property(x => x.Quantity).HasPrecision(19, 6);
        b.Property(x => x.RuntimeMinutes).HasPrecision(19, 6);
        b.Property(x => x.ShareFactor).HasPrecision(19, 10);
        b.Property(x => x.AllocatedCost).HasPrecision(19, 4);
        b.HasIndex(x => new { x.OrgId, x.BatchId }).HasDatabaseName("IX_SharedBatchAllocation_Org_Batch");
        b.HasIndex(x => new { x.OrgId, x.CaseId }).HasDatabaseName("IX_SharedBatchAllocation_Org_Case");
    }
}

public sealed class OverheadPolicyConfiguration : IEntityTypeConfiguration<OverheadPolicy>
{
    public void Configure(EntityTypeBuilder<OverheadPolicy> b)
    {
        b.ToTable("OverheadPolicies", "costing");
        b.HasKey(x => x.PolicyId);
        b.Property(x => x.Code).HasMaxLength(40).IsRequired();
        b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.CategoryCode).HasMaxLength(40).IsRequired();
        b.Property(x => x.Classification).HasMaxLength(16).IsRequired();
        b.Property(x => x.AllocationMethod).HasMaxLength(32).IsRequired();
        b.Property(x => x.Rate).HasPrecision(19, 6);
        b.Property(x => x.FormulaJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.SourceDocument).HasMaxLength(500).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.ChangeReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Code, x.Version }).IsUnique().HasDatabaseName("UX_OverheadPolicy_Org_Code_Version");
        b.HasIndex(x => new { x.OrgId, x.Status, x.Code }).HasDatabaseName("IX_OverheadPolicy_Org_Status_Code");
    }
}

public sealed class OverheadAllocationConfiguration : IEntityTypeConfiguration<OverheadAllocation>
{
    public void Configure(EntityTypeBuilder<OverheadAllocation> b)
    {
        b.ToTable("OverheadAllocations", "costing");
        b.HasKey(x => x.AllocationId);
        b.Property(x => x.RunKey).HasMaxLength(220).IsRequired();
        b.Property(x => x.CategoryCode).HasMaxLength(40).IsRequired();
        b.Property(x => x.AllocationMethod).HasMaxLength(32).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(300).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.SourceExpenseAmount).HasPrecision(19, 4);
        b.Property(x => x.BasisTotal).HasPrecision(19, 6);
        b.Property(x => x.BasisValue).HasPrecision(19, 6);
        b.Property(x => x.TotalPool).HasPrecision(19, 4);
        b.Property(x => x.AllocatedAmount).HasPrecision(19, 4);
        b.Property(x => x.CalculationSnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.RunKey, x.CaseId }).IsUnique().HasDatabaseName("UX_OverheadAllocation_Org_Run_Case");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_OverheadAllocation_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.CategoryCode, x.PeriodStart, x.PeriodEnd }).HasDatabaseName("IX_OverheadAllocation_Org_Category_Period");
    }
}

public sealed class CostAdjustmentConfiguration : IEntityTypeConfiguration<CostAdjustment>
{
    public void Configure(EntityTypeBuilder<CostAdjustment> b)
    {
        b.ToTable("CostAdjustments", "costing");
        b.HasKey(x => x.AdjustmentId);
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.ConvertedAmount).HasPrecision(19, 4);
        b.Property(x => x.ExchangeRate).HasPrecision(19, 10);
        b.Property(x => x.ReportingCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.CategoryCode).HasMaxLength(40).IsRequired();
        b.Property(x => x.Classification).HasMaxLength(16).IsRequired();
        b.Property(x => x.CostKind).HasMaxLength(32).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.EvidenceReference).HasMaxLength(300).IsRequired();
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.IdempotencyKey).HasMaxLength(140).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey }).IsUnique().HasDatabaseName("UX_CostAdjustment_Org_IdempotencyKey");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_CostAdjustment_Org_Case_Status");
    }
}

public sealed class JobCostFinalizationConfiguration : IEntityTypeConfiguration<JobCostFinalization>
{
    public void Configure(EntityTypeBuilder<JobCostFinalization> b)
    {
        b.ToTable("JobCostFinalizations", "costing");
        b.HasKey(x => x.FinalizationId);
        b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        b.Property(x => x.ReportingCurrency).HasMaxLength(3).IsRequired();
        b.Property(x => x.RevenueBasis).HasMaxLength(32).IsRequired();
        b.Property(x => x.TotalCost).HasPrecision(19, 4);
        b.Property(x => x.DirectCost).HasPrecision(19, 4);
        b.Property(x => x.IndirectCost).HasPrecision(19, 4);
        b.Property(x => x.RevenueAmount).HasPrecision(19, 4);
        b.Property(x => x.GrossProfit).HasPrecision(19, 4);
        b.Property(x => x.GrossMarginPercent).HasPrecision(9, 4);
        b.Property(x => x.VariableCost).HasPrecision(19, 4);
        b.Property(x => x.ContributionMargin).HasPrecision(19, 4);
        b.Property(x => x.Completeness).HasMaxLength(24).IsRequired();
        b.Property(x => x.OutstandingExclusions).HasMaxLength(2000);
        b.Property(x => x.CostEntryIdsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.ComponentBreakdownJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.SnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.ReopenReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Version }).IsUnique().HasDatabaseName("UX_JobCostFinalization_Org_Case_Version");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_JobCostFinalization_Org_Case_Status");
    }
}

public sealed class CostReopeningConfiguration : IEntityTypeConfiguration<CostReopening>
{
    public void Configure(EntityTypeBuilder<CostReopening> b)
    {
        b.ToTable("CostReopenings", "costing");
        b.HasKey(x => x.ReopenId);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.ReopenedAtUtc }).HasDatabaseName("IX_CostReopening_Org_Case_Time");
    }
}

public sealed class CostDataIssueConfiguration : IEntityTypeConfiguration<CostDataIssue>
{
    public void Configure(EntityTypeBuilder<CostDataIssue> b)
    {
        b.ToTable("CostDataIssues", "costing");
        b.HasKey(x => x.IssueId);
        b.Property(x => x.SourceModule).HasMaxLength(24).IsRequired();
        b.Property(x => x.SourceRecordType).HasMaxLength(80).IsRequired();
        b.Property(x => x.Category).HasMaxLength(40).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.SnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status, x.Category }).HasDatabaseName("IX_CostDataIssue_Org_Status_Category");
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.Status }).HasDatabaseName("IX_CostDataIssue_Org_Case_Status");
        b.HasIndex(x => new { x.OrgId, x.SourceModule, x.SourceRecordType, x.SourceRecordId, x.Status }).HasDatabaseName("IX_CostDataIssue_Org_Source");
    }
}

public sealed class CostReconciliationConfiguration : IEntityTypeConfiguration<CostReconciliation>
{
    public void Configure(EntityTypeBuilder<CostReconciliation> b)
    {
        b.ToTable("CostReconciliations", "costing");
        b.HasKey(x => x.ReconciliationId);
        b.Property(x => x.OverallStatus).HasMaxLength(16).IsRequired();
        b.Property(x => x.FindingsJson).HasColumnType("nvarchar(max)").IsRequired();
        b.HasIndex(x => new { x.OrgId, x.CaseId, x.CheckedAtUtc }).HasDatabaseName("IX_CostReconciliation_Org_Case_Time");
    }
}
