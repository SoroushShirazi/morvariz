// Module 09: costing data-quality issues and idempotent maintenance scan/job.
// The scan synchronizes approved source facts that can be valued, records
// explicit open issues for unvaluable/unsynchronized sources and never
// fabricates missing rates, costs or exchange rates.

using DentalLab.Application.Audit;
using DentalLab.Application.Costing.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Costing;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Costing;

public sealed class CostingMaintenanceService(
    ICostingStore store,
    ICostingSourceReader reader,
    IOrganizationStore orgs,
    CostLedgerService ledger,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<CostIssueView>>> ListIssuesAsync(
        MembershipContext ctx, string? status = null, Guid? caseId = null, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.read")) return Result<IReadOnlyList<CostIssueView>>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var normalized = CostingSupport.BlankToNull(status);
        if (normalized is not null && normalized is not (CostIssueStatuses.Open or CostIssueStatuses.Resolved))
            return Result<IReadOnlyList<CostIssueView>>.Fail(Errors.Validation("Issue status must be Open or Resolved."));
        if (caseId.HasValue)
        {
            var fact = await reader.GetCaseAsync(ctx.OrgId, caseId.Value, ct);
            if (fact is null) return Result<IReadOnlyList<CostIssueView>>.Fail(Errors.NotFound("case", caseId.ToString()));
            if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId)
                return Result<IReadOnlyList<CostIssueView>>.Fail(Errors.Forbidden());
        }
        var rows = await store.ListDataIssuesAsync(ctx.OrgId, normalized, caseId, ct);
        if (ctx.BranchId.HasValue)
        {
            var visible = new List<CostDataIssue>();
            foreach (var row in rows)
            {
                if (row.CaseId is null) { visible.Add(row); continue; }
                var fact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId.Value, ct);
                if (fact?.BranchId is null || fact.BranchId == ctx.BranchId) visible.Add(row);
            }
            rows = visible;
        }
        var caseNumbers = await reader.GetCaseNumbersAsync(ctx.OrgId,
            rows.Where(r => r.CaseId.HasValue).Select(r => r.CaseId!.Value).Distinct().ToList(), ct);
        return Result<IReadOnlyList<CostIssueView>>.Ok(rows.OrderByDescending(r => r.DetectedAtUtc)
            .Select(r => new CostIssueView(r.IssueId, r.CaseId,
                r.CaseId.HasValue && caseNumbers.TryGetValue(r.CaseId.Value, out var cn) ? cn : null,
                r.SourceModule, r.SourceRecordType, r.SourceRecordId, r.Category, r.Description,
                r.Status, r.DetectedAtUtc, r.ResolvedAtUtc, r.SnapshotJson)).ToList());
    }

    public async Task<Result<CostMaintenanceScanView>> ScanAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (ctx.PortalClinicId.HasValue || !ctx.Has("costing.entries.manual")) return Result<CostMaintenanceScanView>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<CostMaintenanceScanView>.Fail(Errors.NotFound("organization", "current"));
        if (org.Status != OrgStatus.Active) return Result<CostMaintenanceScanView>.Fail(Errors.Forbidden("This organization is suspended; costing writes are blocked."));
        return await ScanInternalAsync(ctx.OrgId, ctx.MembershipId, ct);
    }

    public async Task<Result<CostMaintenanceScanView>> ScanInternalAsync(Guid orgId, Guid actorMembershipId, CancellationToken ct = default)
    {
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Result<CostMaintenanceScanView>.Fail(Errors.NotFound("organization", orgId.ToString()));
        if (org.Status != OrgStatus.Active) return Result<CostMaintenanceScanView>.Fail(Errors.Forbidden("Organization is not active; costing maintenance skipped."));
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, orgId, actorMembershipId, ct);
        var sync = await ledger.IntegrateAllSourcesAsync(orgId, actorMembershipId, ct);
        if (sync.IsFailure) return Result<CostMaintenanceScanView>.Fail(sync.Error);
        var cases = await reader.ListCasesAsync(orgId, null, null, null, null, null, null, ct);
        var material = await reader.ListMaterialConsumptionAsync(orgId, null, ct);
        var openIssues = await store.ListDataIssuesAsync(orgId, CostIssueStatuses.Open, null, ct);
        var entries = await store.ListCostEntriesAsync(orgId, null, ct);
        var now = clock.UtcNow;
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, orgId, actorMembershipId, "costing.maintenance.scanned", "costing-maintenance", null,
            $"cases={cases.Count};materialTransactions={material.Count};entriesCreated={sync.Value.CostEntriesCreated};openIssues={openIssues.Count};provisional={entries.Count(e => e.EntryState == CostEntryStates.Provisional && e.ReversalOfEntryId is null)}",
            null, ct);
        return Result<CostMaintenanceScanView>.Ok(new CostMaintenanceScanView(
            cases.Count, material.Count, sync.Value.IssuesRecorded, sync.Value.IssuesResolved,
            openIssues.Count,
            entries.Count(e => e.EntryState == CostEntryStates.Provisional && e.ReversalOfEntryId is null),
            entries.Count(e => e.EntryState != CostEntryStates.Reversed && e.ReversalOfEntryId is null && !e.ConvertedAmount.HasValue),
            now));
    }
}
