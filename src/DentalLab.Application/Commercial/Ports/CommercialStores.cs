// Feature 42: persistence seam for the commercial domain. Thin store;
// lifecycle/validation live in CommercialService. All reads are org-scoped
// (defense in depth even though the DbContext has fail-closed tenant filters).

using DentalLab.Domain.Commercial;

namespace DentalLab.Application.Commercial.Ports;

public interface ICommercialStore
{
    // Pricing rules
    Task<List<PriceRule>> ListRulesAsync(Guid orgId, CancellationToken ct = default);
    Task<PriceRule?> GetRuleAsync(Guid ruleId, CancellationToken ct = default);
    Task AddRuleAsync(PriceRule rule, CancellationToken ct = default);
    Task UpdateRuleAsync(PriceRule rule, CancellationToken ct = default);

    // Contracts
    Task<List<Contract>> ListContractsAsync(Guid orgId, Guid? clinicId, CancellationToken ct = default);
    Task<Contract?> GetContractAsync(Guid contractId, CancellationToken ct = default);
    Task<bool> ContractNumberExistsAsync(Guid orgId, string number, Guid? excludeId, CancellationToken ct = default);
    Task AddContractAsync(Contract contract, CancellationToken ct = default);
    Task UpdateContractAsync(Contract contract, CancellationToken ct = default);
    Task<List<ContractLine>> ListContractLinesAsync(Guid contractId, CancellationToken ct = default);
    Task<ContractLine?> GetContractLineAsync(Guid contractId, Guid itemId, CancellationToken ct = default);
    Task UpsertContractLineAsync(ContractLine line, CancellationToken ct = default);
    Task AddContractVersionAsync(ContractVersion version, CancellationToken ct = default);
    Task<List<ContractVersion>> ListContractVersionsAsync(Guid contractId, CancellationToken ct = default);

    // Discounts
    Task<List<Discount>> ListDiscountsAsync(Guid orgId, CancellationToken ct = default);
    Task<Discount?> GetDiscountAsync(Guid discountId, CancellationToken ct = default);
    Task AddDiscountAsync(Discount discount, CancellationToken ct = default);
    Task UpdateDiscountAsync(Discount discount, CancellationToken ct = default);

    // Negotiated pricing
    Task<List<NegotiatedPrice>> ListNegotiationsAsync(Guid orgId, Guid? clinicId, CancellationToken ct = default);
    Task<NegotiatedPrice?> GetNegotiationAsync(Guid negotiationId, CancellationToken ct = default);
    Task AddNegotiationAsync(NegotiatedPrice negotiation, CancellationToken ct = default);
    Task UpdateNegotiationAsync(NegotiatedPrice negotiation, CancellationToken ct = default);

    // History (append-only rows; closure of open intervals updates ValidTo only)
    Task AddHistoryAsync(CommercialPriceHistory row, CancellationToken ct = default);
    Task UpdateHistoryAsync(CommercialPriceHistory row, CancellationToken ct = default);
    Task<List<CommercialPriceHistory>> ListHistoryAsync(
        Guid orgId, Guid itemId, Guid? clinicId, int cap, CancellationToken ct = default);

    // Price changes
    Task<List<PriceChangeRequest>> ListChangeRequestsAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<PriceChangeRequest?> GetChangeRequestAsync(Guid changeId, CancellationToken ct = default);
    Task AddChangeRequestAsync(PriceChangeRequest request, CancellationToken ct = default);
    Task UpdateChangeRequestAsync(PriceChangeRequest request, CancellationToken ct = default);
    Task<List<PriceChangeLine>> ListChangeLinesAsync(Guid changeId, CancellationToken ct = default);
    Task AddChangeLineAsync(PriceChangeLine line, CancellationToken ct = default);

    // Approvals
    Task<List<CommercialApproval>> ListApprovalsAsync(Guid orgId, string? status, int cap, CancellationToken ct = default);
    Task<CommercialApproval?> GetApprovalAsync(Guid approvalId, CancellationToken ct = default);
    Task<CommercialApproval?> GetPendingApprovalAsync(string targetKind, Guid targetId, CancellationToken ct = default);
    Task AddApprovalAsync(CommercialApproval approval, CancellationToken ct = default);
    Task UpdateApprovalAsync(CommercialApproval approval, CancellationToken ct = default);

    // Approval policies
    Task<List<ApprovalPolicy>> ListPoliciesAsync(Guid orgId, CancellationToken ct = default);
    Task<ApprovalPolicy?> GetPolicyAsync(Guid policyId, CancellationToken ct = default);
    Task AddPolicyAsync(ApprovalPolicy policy, CancellationToken ct = default);
    Task UpdatePolicyAsync(ApprovalPolicy policy, CancellationToken ct = default);

    // Org price-list assignments
    Task<List<OrgPriceListAssignment>> ListAssignmentsAsync(Guid orgId, Guid? clinicId, CancellationToken ct = default);
    Task<List<OrgPriceListAssignment>> ListCoveringAssignmentsAsync(
        Guid orgId, Guid clinicId, DateOnly on, CancellationToken ct = default);
    Task AddAssignmentAsync(OrgPriceListAssignment assignment, CancellationToken ct = default);
    Task UpdateAssignmentAsync(OrgPriceListAssignment assignment, CancellationToken ct = default);
}
