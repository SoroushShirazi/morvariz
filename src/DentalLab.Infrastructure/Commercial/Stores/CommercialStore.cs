// Feature 42: commercial store implementations (thin EF wrappers; lifecycle and
// validation live in CommercialService). Reads use IgnoreQueryFilters + explicit
// org checks (defense in depth, M04 convention — same as catalog/finance stores).

using DentalLab.Application.Commercial.Ports;
using DentalLab.Domain.Commercial;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Commercial.Stores;

public sealed class CommercialStore(OperationsDbContext db) : ICommercialStore
{
    private const int MaxCap = 500;

    // Pricing rules
    public Task<List<PriceRule>> ListRulesAsync(Guid orgId, CancellationToken ct = default) =>
        db.PriceRules.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId)
            .OrderByDescending(r => r.Priority).ThenBy(r => r.CreatedAtUtc).Take(MaxCap).ToListAsync(ct);

    public Task<PriceRule?> GetRuleAsync(Guid ruleId, CancellationToken ct = default) =>
        db.PriceRules.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RuleId == ruleId, ct);

    public Task AddRuleAsync(PriceRule rule, CancellationToken ct = default)
    {
        db.PriceRules.Add(rule);
        return Task.CompletedTask;
    }

    public Task UpdateRuleAsync(PriceRule rule, CancellationToken ct = default)
    {
        var tracked = db.PriceRules.Local.FirstOrDefault(x => x.RuleId == rule.RuleId);
        if (tracked is not null && !ReferenceEquals(tracked, rule))
            db.Entry(tracked).CurrentValues.SetValues(rule);
        else if (db.Entry(rule).State == EntityState.Detached)
            db.PriceRules.Update(rule);
        return Task.CompletedTask;
    }

    // Contracts
    public Task<List<Contract>> ListContractsAsync(Guid orgId, Guid? clinicId, CancellationToken ct = default)
    {
        var q = db.CommercialContracts.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (clinicId is not null) q = q.Where(c => c.ClinicId == clinicId.Value);
        return q.OrderByDescending(c => c.CreatedAtUtc).Take(MaxCap).ToListAsync(ct);
    }

    public Task<Contract?> GetContractAsync(Guid contractId, CancellationToken ct = default) =>
        db.CommercialContracts.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.ContractId == contractId, ct);

    public Task<bool> ContractNumberExistsAsync(
        Guid orgId, string number, Guid? excludeId, CancellationToken ct = default) =>
        db.CommercialContracts.IgnoreQueryFilters().AnyAsync(c => c.OrgId == orgId && c.Number == number &&
            (excludeId == null || c.ContractId != excludeId.Value), ct);

    public Task AddContractAsync(Contract contract, CancellationToken ct = default)
    {
        db.CommercialContracts.Add(contract);
        return Task.CompletedTask;
    }

    public Task UpdateContractAsync(Contract contract, CancellationToken ct = default)
    {
        var tracked = db.CommercialContracts.Local.FirstOrDefault(x => x.ContractId == contract.ContractId);
        if (tracked is not null && !ReferenceEquals(tracked, contract))
            db.Entry(tracked).CurrentValues.SetValues(contract);
        else if (db.Entry(contract).State == EntityState.Detached)
            db.CommercialContracts.Update(contract);
        return Task.CompletedTask;
    }

    public Task<List<ContractLine>> ListContractLinesAsync(Guid contractId, CancellationToken ct = default) =>
        db.CommercialContractLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.ContractId == contractId).OrderBy(l => l.ItemId).Take(MaxCap).ToListAsync(ct);

    public Task<ContractLine?> GetContractLineAsync(
        Guid contractId, Guid itemId, CancellationToken ct = default) =>
        db.CommercialContractLines.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.ContractId == contractId && l.ItemId == itemId, ct);

    public async Task UpsertContractLineAsync(ContractLine line, CancellationToken ct = default)
    {
        var existing = await db.CommercialContractLines.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.ContractId == line.ContractId && l.ItemId == line.ItemId, ct);
        if (existing is null) db.CommercialContractLines.Add(line);
        else
        {
            existing.UnitPrice = line.UnitPrice;
            existing.DiscountPercent = line.DiscountPercent;
        }
    }

    public Task AddContractVersionAsync(ContractVersion version, CancellationToken ct = default)
    {
        db.CommercialContractVersions.Add(version);
        return Task.CompletedTask;
    }

    public Task<List<ContractVersion>> ListContractVersionsAsync(Guid contractId, CancellationToken ct = default) =>
        db.CommercialContractVersions.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.ContractId == contractId).Take(MaxCap).ToListAsync(ct);

    // Discounts
    public Task<List<Discount>> ListDiscountsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CommercialDiscounts.IgnoreQueryFilters().AsNoTracking().Where(d => d.OrgId == orgId)
            .OrderBy(d => d.CreatedAtUtc).Take(MaxCap).ToListAsync(ct);

    public Task<Discount?> GetDiscountAsync(Guid discountId, CancellationToken ct = default) =>
        db.CommercialDiscounts.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.DiscountId == discountId, ct);

    public Task AddDiscountAsync(Discount discount, CancellationToken ct = default)
    {
        db.CommercialDiscounts.Add(discount);
        return Task.CompletedTask;
    }

    public Task UpdateDiscountAsync(Discount discount, CancellationToken ct = default)
    {
        var tracked = db.CommercialDiscounts.Local.FirstOrDefault(x => x.DiscountId == discount.DiscountId);
        if (tracked is not null && !ReferenceEquals(tracked, discount))
            db.Entry(tracked).CurrentValues.SetValues(discount);
        else if (db.Entry(discount).State == EntityState.Detached)
            db.CommercialDiscounts.Update(discount);
        return Task.CompletedTask;
    }

    // Negotiated pricing
    public Task<List<NegotiatedPrice>> ListNegotiationsAsync(
        Guid orgId, Guid? clinicId, CancellationToken ct = default)
    {
        var q = db.NegotiatedPrices.IgnoreQueryFilters().AsNoTracking().Where(n => n.OrgId == orgId);
        if (clinicId is not null) q = q.Where(n => n.ClinicId == clinicId.Value);
        return q.OrderByDescending(n => n.CreatedAtUtc).Take(MaxCap).ToListAsync(ct);
    }

    public Task<NegotiatedPrice?> GetNegotiationAsync(Guid negotiationId, CancellationToken ct = default) =>
        db.NegotiatedPrices.IgnoreQueryFilters().FirstOrDefaultAsync(n => n.NegotiationId == negotiationId, ct);

    public Task AddNegotiationAsync(NegotiatedPrice negotiation, CancellationToken ct = default)
    {
        db.NegotiatedPrices.Add(negotiation);
        return Task.CompletedTask;
    }

    public Task UpdateNegotiationAsync(NegotiatedPrice negotiation, CancellationToken ct = default)
    {
        var tracked = db.NegotiatedPrices.Local.FirstOrDefault(x => x.NegotiationId == negotiation.NegotiationId);
        if (tracked is not null && !ReferenceEquals(tracked, negotiation))
            db.Entry(tracked).CurrentValues.SetValues(negotiation);
        else if (db.Entry(negotiation).State == EntityState.Detached)
            db.NegotiatedPrices.Update(negotiation);
        return Task.CompletedTask;
    }

    // History (append-only)
    public Task AddHistoryAsync(CommercialPriceHistory row, CancellationToken ct = default)
    {
        db.CommercialPriceHistory.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateHistoryAsync(CommercialPriceHistory row, CancellationToken ct = default)
    {
        var tracked = db.CommercialPriceHistory.Local.FirstOrDefault(x => x.HistoryId == row.HistoryId);
        if (tracked is not null && !ReferenceEquals(tracked, row))
            db.Entry(tracked).CurrentValues.SetValues(row);
        else if (db.Entry(row).State == EntityState.Detached)
            db.CommercialPriceHistory.Update(row);
        return Task.CompletedTask;
    }

    public Task<List<CommercialPriceHistory>> ListHistoryAsync(
        Guid orgId, Guid itemId, Guid? clinicId, int cap, CancellationToken ct = default)
    {
        var q = db.CommercialPriceHistory.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.ItemId == itemId && h.ClinicId == clinicId);
        return q.OrderByDescending(h => h.ValidFrom).Take(Math.Clamp(cap, 1, MaxCap)).ToListAsync(ct);
    }

    // Price changes
    public Task<List<PriceChangeRequest>> ListChangeRequestsAsync(
        Guid orgId, int cap, CancellationToken ct = default) =>
        db.PriceChangeRequests.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId)
            .OrderByDescending(r => r.CreatedAtUtc).Take(Math.Clamp(cap, 1, MaxCap)).ToListAsync(ct);

    public Task<PriceChangeRequest?> GetChangeRequestAsync(Guid changeId, CancellationToken ct = default) =>
        db.PriceChangeRequests.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.ChangeId == changeId, ct);

    public Task AddChangeRequestAsync(PriceChangeRequest request, CancellationToken ct = default)
    {
        db.PriceChangeRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task UpdateChangeRequestAsync(PriceChangeRequest request, CancellationToken ct = default)
    {
        var tracked = db.PriceChangeRequests.Local.FirstOrDefault(x => x.ChangeId == request.ChangeId);
        if (tracked is not null && !ReferenceEquals(tracked, request))
            db.Entry(tracked).CurrentValues.SetValues(request);
        else if (db.Entry(request).State == EntityState.Detached)
            db.PriceChangeRequests.Update(request);
        return Task.CompletedTask;
    }

    public Task<List<PriceChangeLine>> ListChangeLinesAsync(Guid changeId, CancellationToken ct = default) =>
        db.PriceChangeLines.IgnoreQueryFilters().AsNoTracking().Where(l => l.ChangeId == changeId).Take(MaxCap).ToListAsync(ct);

    public Task AddChangeLineAsync(PriceChangeLine line, CancellationToken ct = default)
    {
        db.PriceChangeLines.Add(line);
        return Task.CompletedTask;
    }

    // Approvals
    public Task<List<CommercialApproval>> ListApprovalsAsync(
        Guid orgId, string? status, int cap, CancellationToken ct = default)
    {
        var q = db.CommercialApprovals.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId);
        if (status is not null) q = q.Where(a => a.Status == status);
        return q.OrderByDescending(a => a.CreatedAtUtc).Take(Math.Clamp(cap, 1, MaxCap)).ToListAsync(ct);
    }

    public Task<CommercialApproval?> GetApprovalAsync(Guid approvalId, CancellationToken ct = default) =>
        db.CommercialApprovals.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.ApprovalId == approvalId, ct);

    public Task<CommercialApproval?> GetPendingApprovalAsync(
        string targetKind, Guid targetId, CancellationToken ct = default) =>
        db.CommercialApprovals.IgnoreQueryFilters()
            .Where(a => a.TargetKind == targetKind && a.TargetId == targetId &&
                        a.Status == ApprovalStatuses.Pending)
            .OrderByDescending(a => a.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task AddApprovalAsync(CommercialApproval approval, CancellationToken ct = default)
    {
        db.CommercialApprovals.Add(approval);
        return Task.CompletedTask;
    }

    public Task UpdateApprovalAsync(CommercialApproval approval, CancellationToken ct = default)
    {
        var tracked = db.CommercialApprovals.Local.FirstOrDefault(x => x.ApprovalId == approval.ApprovalId);
        if (tracked is not null && !ReferenceEquals(tracked, approval))
            db.Entry(tracked).CurrentValues.SetValues(approval);
        else if (db.Entry(approval).State == EntityState.Detached)
            db.CommercialApprovals.Update(approval);
        return Task.CompletedTask;
    }

    // Approval policies
    public Task<List<ApprovalPolicy>> ListPoliciesAsync(Guid orgId, CancellationToken ct = default) =>
        db.CommercialApprovalPolicies.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId).Take(MaxCap).ToListAsync(ct);

    public Task<ApprovalPolicy?> GetPolicyAsync(Guid policyId, CancellationToken ct = default) =>
        db.CommercialApprovalPolicies.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.PolicyId == policyId, ct);

    public Task AddPolicyAsync(ApprovalPolicy policy, CancellationToken ct = default)
    {
        db.CommercialApprovalPolicies.Add(policy);
        return Task.CompletedTask;
    }

    public Task UpdatePolicyAsync(ApprovalPolicy policy, CancellationToken ct = default)
    {
        var tracked = db.CommercialApprovalPolicies.Local.FirstOrDefault(x => x.PolicyId == policy.PolicyId);
        if (tracked is not null && !ReferenceEquals(tracked, policy))
            db.Entry(tracked).CurrentValues.SetValues(policy);
        else if (db.Entry(policy).State == EntityState.Detached)
            db.CommercialApprovalPolicies.Update(policy);
        return Task.CompletedTask;
    }

    // Org price-list assignments
    public Task<List<OrgPriceListAssignment>> ListAssignmentsAsync(
        Guid orgId, Guid? clinicId, CancellationToken ct = default)
    {
        var q = db.OrgPriceListAssignments.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId);
        if (clinicId is not null) q = q.Where(a => a.ClinicId == clinicId.Value);
        return q.OrderByDescending(a => a.ValidFrom).Take(MaxCap).ToListAsync(ct);
    }

    public Task<List<OrgPriceListAssignment>> ListCoveringAssignmentsAsync(
        Guid orgId, Guid clinicId, DateOnly on, CancellationToken ct = default) =>
        db.OrgPriceListAssignments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.ClinicId == clinicId &&
                        a.Status == CommercialStatuses.Active &&
                        a.ValidFrom <= on && (a.ValidTo == null || on < a.ValidTo))
            .OrderByDescending(a => a.ValidFrom).Take(MaxCap).ToListAsync(ct);

    public Task AddAssignmentAsync(OrgPriceListAssignment assignment, CancellationToken ct = default)
    {
        db.OrgPriceListAssignments.Add(assignment);
        return Task.CompletedTask;
    }

    public Task UpdateAssignmentAsync(OrgPriceListAssignment assignment, CancellationToken ct = default)
    {
        var tracked = db.OrgPriceListAssignments.Local.FirstOrDefault(x => x.AssignmentId == assignment.AssignmentId);
        if (tracked is not null && !ReferenceEquals(tracked, assignment))
            db.Entry(tracked).CurrentValues.SetValues(assignment);
        else if (db.Entry(assignment).State == EntityState.Detached)
            db.OrgPriceListAssignments.Update(assignment);
        return Task.CompletedTask;
    }
}
