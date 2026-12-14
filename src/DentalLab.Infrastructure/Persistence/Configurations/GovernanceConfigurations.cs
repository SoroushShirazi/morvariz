// Batch92: governance tables (governance schema, same tenant boundary).

using DentalLab.Domain.Governance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class GovernanceScopeConfiguration : IEntityTypeConfiguration<GovernanceScope>
{
    public void Configure(EntityTypeBuilder<GovernanceScope> b)
    {
        b.ToTable("GovernanceScopes", "governance");
        b.HasKey(x => x.ScopeId);
        b.Property(x => x.OperatingJurisdictions).HasMaxLength(500).IsRequired();
        b.Property(x => x.DestinationJurisdictions).HasMaxLength(500);
        b.Property(x => x.ManufacturingLocation).HasMaxLength(200);
        b.Property(x => x.LegalManufacturerStatus).HasMaxLength(32).IsRequired();
        b.Property(x => x.LegalManufacturerNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.OrgId).IsUnique().HasDatabaseName("UX_GovScope_Org");
    }
}

public sealed class RegulatorySourceConfiguration : IEntityTypeConfiguration<RegulatorySource>
{
    public void Configure(EntityTypeBuilder<RegulatorySource> b)
    {
        b.ToTable("RegulatorySources", "governance");
        b.HasKey(x => x.SourceId);
        b.Property(x => x.Title).HasMaxLength(300).IsRequired();
        b.Property(x => x.Url).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Publisher).HasMaxLength(200).IsRequired();
        b.Property(x => x.Jurisdiction).HasMaxLength(100).IsRequired();
        b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        b.Property(x => x.Scope).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Applicability).HasMaxLength(32).IsRequired();
        b.Property(x => x.Section).HasMaxLength(500);
        b.Property(x => x.Interpretation).HasMaxLength(2000);
        b.Property(x => x.VerificationStatus).HasMaxLength(64).IsRequired();
        b.HasIndex(x => new { x.OrgId, x.Subject }).HasDatabaseName("IX_RegSource_Org_Subject");
    }
}

public sealed class RiskEntryConfiguration : IEntityTypeConfiguration<RiskEntry>
{
    public void Configure(EntityTypeBuilder<RiskEntry> b)
    {
        b.ToTable("RiskEntries", "governance");
        b.HasKey(x => x.RiskId);
        b.Property(x => x.Identifier).HasMaxLength(64).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Category).HasMaxLength(100).IsRequired();
        b.Property(x => x.Source).HasMaxLength(500);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Identifier }).IsUnique().HasDatabaseName("UX_Risk_Org_Identifier");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Risk_Org_Status");
    }
}

public sealed class ChangeRecordConfiguration : IEntityTypeConfiguration<ChangeRecord>
{
    public void Configure(EntityTypeBuilder<ChangeRecord> b)
    {
        b.ToTable("ChangeRecords", "governance");
        b.HasKey(x => x.ChangeId);
        b.Property(x => x.Identifier).HasMaxLength(64).IsRequired();
        b.Property(x => x.Category).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.Decision).HasMaxLength(16);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Identifier }).IsUnique().HasDatabaseName("UX_Change_Org_Identifier");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Change_Org_Status");
    }
}

public sealed class SecurityControlConfiguration : IEntityTypeConfiguration<SecurityControl>
{
    public void Configure(EntityTypeBuilder<SecurityControl> b)
    {
        b.ToTable("SecurityControls", "governance");
        b.HasKey(x => x.ControlId);
        b.Property(x => x.Area).HasMaxLength(100).IsRequired();
        b.Property(x => x.Objective).HasMaxLength(500).IsRequired();
        b.Property(x => x.Implementation).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Evidence).HasMaxLength(1000);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Area }).HasDatabaseName("IX_SecControl_Org_Area");
    }
}

public sealed class SecurityIncidentConfiguration : IEntityTypeConfiguration<SecurityIncident>
{
    public void Configure(EntityTypeBuilder<SecurityIncident> b)
    {
        b.ToTable("SecurityIncidents", "governance");
        b.HasKey(x => x.IncidentId);
        b.Property(x => x.Reference).HasMaxLength(64).IsRequired();
        b.Property(x => x.Category).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Reference }).IsUnique().HasDatabaseName("UX_Incident_Org_Reference");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Incident_Org_Status");
    }
}

public sealed class PrivacyDataItemConfiguration : IEntityTypeConfiguration<PrivacyDataItem>
{
    public void Configure(EntityTypeBuilder<PrivacyDataItem> b)
    {
        b.ToTable("PrivacyDataItems", "governance");
        b.HasKey(x => x.ItemId);
        b.Property(x => x.Category).HasMaxLength(100).IsRequired();
        b.Property(x => x.Source).HasMaxLength(200).IsRequired();
        b.Property(x => x.Purpose).HasMaxLength(500).IsRequired();
        b.Property(x => x.Scope).HasMaxLength(200).IsRequired();
        b.Property(x => x.Recipients).HasMaxLength(500).IsRequired();
        b.Property(x => x.Location).HasMaxLength(300).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Category }).HasDatabaseName("IX_Privacy_Org_Category");
    }
}

public sealed class RetentionPolicyConfiguration : IEntityTypeConfiguration<RetentionPolicy>
{
    public void Configure(EntityTypeBuilder<RetentionPolicy> b)
    {
        b.ToTable("RetentionPolicies", "governance");
        b.HasKey(x => x.PolicyId);
        b.Property(x => x.RecordKind).HasMaxLength(200).IsRequired();
        b.Property(x => x.BusinessRetention).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.RecordKind }).HasDatabaseName("IX_Retention_Org_Kind");
    }
}

public sealed class DataRequestConfiguration : IEntityTypeConfiguration<DataRequest>
{
    public void Configure(EntityTypeBuilder<DataRequest> b)
    {
        b.ToTable("DataRequests", "governance");
        b.HasKey(x => x.RequestId);
        b.Property(x => x.Category).HasMaxLength(100).IsRequired();
        b.Property(x => x.Scope).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_DataReq_Org_Status");
    }
}

public sealed class InternalReviewConfiguration : IEntityTypeConfiguration<InternalReview>
{
    public void Configure(EntityTypeBuilder<InternalReview> b)
    {
        b.ToTable("InternalReviews", "governance");
        b.HasKey(x => x.ReviewId);
        b.Property(x => x.Scope).HasMaxLength(200).IsRequired();
        b.Property(x => x.Objective).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_IntReview_Org_Status");
    }
}
