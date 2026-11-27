// Feature 42: commercial domain mappings (schema `commercial`, additive).
// No cross-schema FKs (ADR-0008): catalog/clinic/list links are Guid references
// checked by CommercialService. Money is decimal(19,4) like billing/catalog.

using DentalLab.Domain.Commercial;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class PriceRuleConfiguration : IEntityTypeConfiguration<PriceRule>
{
    public void Configure(EntityTypeBuilder<PriceRule> b)
    {
        b.ToTable("PriceRules", "commercial");
        b.HasKey(x => x.RuleId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Type).HasMaxLength(24).IsRequired();
        b.Property(x => x.Value).HasColumnType("decimal(19,4)");
        b.Property(x => x.Scope).HasMaxLength(24).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status, x.ValidFrom })
            .HasDatabaseName("IX_PriceRule_Org_Status_From");
    }
}

public sealed class CommercialContractConfiguration : IEntityTypeConfiguration<Contract>
{
    public void Configure(EntityTypeBuilder<Contract> b)
    {
        b.ToTable("CommercialContracts", "commercial");
        b.HasKey(x => x.ContractId);
        b.Property(x => x.Number).HasMaxLength(60).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Number }).IsUnique()
            .HasDatabaseName("IX_CommercialContract_Org_Number");
        b.HasIndex(x => new { x.OrgId, x.ClinicId, x.Status })
            .HasDatabaseName("IX_CommercialContract_Org_Clinic_Status");
    }
}

public sealed class ContractLineConfiguration : IEntityTypeConfiguration<ContractLine>
{
    public void Configure(EntityTypeBuilder<ContractLine> b)
    {
        b.ToTable("CommercialContractLines", "commercial");
        b.HasKey(x => x.ContractLineId);
        b.Property(x => x.UnitPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.DiscountPercent).HasColumnType("decimal(7,4)");
        b.HasIndex(x => x.ContractId)
            .HasDatabaseName("IX_CommercialContractLine_Contract");
        // One line per item per contract: concurrent duplicate inserts race
        // here (2601/2627 → conflict); sequential re-set is an in-place update.
        b.HasIndex(x => new { x.ContractId, x.ItemId }).IsUnique()
            .HasDatabaseName("IX_ContractLine_Contract_Item");
    }
}

public sealed class ContractVersionConfiguration : IEntityTypeConfiguration<ContractVersion>
{
    public void Configure(EntityTypeBuilder<ContractVersion> b)
    {
        b.ToTable("CommercialContractVersions", "commercial");
        b.HasKey(x => x.ContractVersionId);
        b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.ContractId, x.Version }).IsUnique()
            .HasDatabaseName("IX_CommercialContractVersion_Contract_Version");
    }
}

public sealed class CommercialDiscountConfiguration : IEntityTypeConfiguration<Discount>
{
    public void Configure(EntityTypeBuilder<Discount> b)
    {
        b.ToTable("CommercialDiscounts", "commercial");
        b.HasKey(x => x.DiscountId);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Type).HasMaxLength(24).IsRequired();
        b.Property(x => x.Value).HasColumnType("decimal(19,4)");
        b.Property(x => x.MinAmount).HasColumnType("decimal(19,4)");
        b.Property(x => x.Stacking).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status, x.ValidFrom })
            .HasDatabaseName("IX_CommercialDiscount_Org_Status_From");
    }
}

public sealed class NegotiatedPriceConfiguration : IEntityTypeConfiguration<NegotiatedPrice>
{
    public void Configure(EntityTypeBuilder<NegotiatedPrice> b)
    {
        b.ToTable("NegotiatedPrices", "commercial");
        b.HasKey(x => x.NegotiationId);
        b.Property(x => x.UnitPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ClinicId, x.ItemId, x.Status })
            .HasDatabaseName("IX_NegotiatedPrice_Org_Clinic_Item_Status");
    }
}

public sealed class CommercialPriceHistoryConfiguration : IEntityTypeConfiguration<CommercialPriceHistory>
{
    public void Configure(EntityTypeBuilder<CommercialPriceHistory> b)
    {
        b.ToTable("CommercialPriceHistory", "commercial");
        b.HasKey(x => x.HistoryId);
        b.Property(x => x.UnitPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Source).HasMaxLength(40).IsRequired();
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.OrgId, x.ItemId, x.ValidFrom })
            .HasDatabaseName("IX_CommercialPriceHistory_Org_Item_From");
    }
}

public sealed class PriceChangeRequestConfiguration : IEntityTypeConfiguration<PriceChangeRequest>
{
    public void Configure(EntityTypeBuilder<PriceChangeRequest> b)
    {
        b.ToTable("PriceChangeRequests", "commercial");
        b.HasKey(x => x.ChangeId);
        b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status })
            .HasDatabaseName("IX_PriceChange_Org_Status");
    }
}

public sealed class PriceChangeLineConfiguration : IEntityTypeConfiguration<PriceChangeLine>
{
    public void Configure(EntityTypeBuilder<PriceChangeLine> b)
    {
        b.ToTable("PriceChangeLines", "commercial");
        b.HasKey(x => x.ChangeLineId);
        b.Property(x => x.OldPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.NewPrice).HasColumnType("decimal(19,4)");
        b.HasIndex(x => x.ChangeId)
            .HasDatabaseName("IX_PriceChangeLine_Change");
        // One row per item per change request: backs the in-service
        // distinct-item validation so a raced double-add fails closed (409).
        b.HasIndex(x => new { x.ChangeId, x.ItemId }).IsUnique()
            .HasDatabaseName("IX_PriceChangeLine_Change_Item");
    }
}

public sealed class CommercialApprovalConfiguration : IEntityTypeConfiguration<CommercialApproval>
{
    public void Configure(EntityTypeBuilder<CommercialApproval> b)
    {
        b.ToTable("CommercialApprovals", "commercial");
        b.HasKey(x => x.ApprovalId);
        b.Property(x => x.TargetKind).HasMaxLength(32).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.DecisionReason).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Status })
            .HasDatabaseName("IX_CommercialApproval_Org_Status");
        b.HasIndex(x => new { x.TargetKind, x.TargetId })
            .HasDatabaseName("IX_CommercialApproval_Target");
    }
}

public sealed class ApprovalPolicyConfiguration : IEntityTypeConfiguration<ApprovalPolicy>
{
    public void Configure(EntityTypeBuilder<ApprovalPolicy> b)
    {
        b.ToTable("CommercialApprovalPolicies", "commercial");
        b.HasKey(x => x.PolicyId);
        b.Property(x => x.Dimension).HasMaxLength(40).IsRequired();
        b.Property(x => x.Threshold).HasColumnType("decimal(19,4)");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.Dimension })
            .HasDatabaseName("IX_CommercialApprovalPolicy_Org_Dimension");
    }
}

public sealed class OrgPriceListAssignmentConfiguration : IEntityTypeConfiguration<OrgPriceListAssignment>
{
    public void Configure(EntityTypeBuilder<OrgPriceListAssignment> b)
    {
        b.ToTable("OrgPriceListAssignments", "commercial");
        b.HasKey(x => x.AssignmentId);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.ClinicId, x.ValidFrom })
            .HasDatabaseName("IX_OrgPriceListAssignment_Org_Clinic_From");
    }
}
