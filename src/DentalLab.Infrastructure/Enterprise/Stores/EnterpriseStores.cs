// Batch88: enterprise stores (thin EF wrappers; rules live in the services).

using DentalLab.Application.Enterprise.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Equipment;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Enterprise.Stores;

public sealed class WorkcellStore(OperationsDbContext db) : IWorkcellStore
{
    public Task<Workcell?> GetAsync(Guid workcellId, CancellationToken ct = default) =>
        db.Workcells.IgnoreQueryFilters().FirstOrDefaultAsync(w => w.WorkcellId == workcellId, ct);

    public Task<Workcell?> GetByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.Workcells.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(w => w.OrgId == orgId && w.Code == code, ct);

    public Task<List<Workcell>> SearchAsync(Guid orgId, string? query, Guid? branchId, bool? isActive, int cap, CancellationToken ct = default)
    {
        var q = db.Workcells.IgnoreQueryFilters().AsNoTracking().Where(w => w.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(w => w.Name.Contains(needle) || (w.Code != null && w.Code.Contains(needle)));
        }
        if (branchId.HasValue) q = q.Where(w => w.BranchId == branchId.Value);
        if (isActive.HasValue) q = q.Where(w => w.IsActive == isActive.Value);
        return q.OrderBy(w => w.Name).ThenBy(w => w.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(Workcell workcell, CancellationToken ct = default)
    {
        db.Workcells.Add(workcell);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Workcell workcell, CancellationToken ct = default)
    {
        var tracked = db.Workcells.Local.FirstOrDefault(x => x.WorkcellId == workcell.WorkcellId);
        if (tracked is not null && !ReferenceEquals(tracked, workcell))
            db.Entry(tracked).CurrentValues.SetValues(workcell);
        else if (db.Entry(workcell).State == EntityState.Detached)
            db.Workcells.Update(workcell);
        return Task.CompletedTask;
    }
}

public sealed class WorkcellEquipmentLinkStore(OperationsDbContext db) : IWorkcellEquipmentLinkStore
{
    public Task<bool> ExistsAsync(Guid orgId, Guid workcellId, Guid equipmentId, CancellationToken ct = default) =>
        db.WorkcellEquipmentLinks.IgnoreQueryFilters().AnyAsync(
            l => l.OrgId == orgId && l.WorkcellId == workcellId && l.EquipmentId == equipmentId, ct);

    public Task<List<WorkcellEquipmentLink>> ListForWorkcellAsync(Guid orgId, Guid workcellId, CancellationToken ct = default) =>
        db.WorkcellEquipmentLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.WorkcellId == workcellId)
            .OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);

    public Task<List<WorkcellEquipmentLink>> ListForEquipmentAsync(Guid orgId, Guid equipmentId, CancellationToken ct = default) =>
        db.WorkcellEquipmentLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.EquipmentId == equipmentId)
            .OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);

    public Task<List<WorkcellEquipmentLink>> ListForEquipmentIdsAsync(
        Guid orgId, IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct = default)
    {
        if (equipmentIds.Count == 0) return Task.FromResult(new List<WorkcellEquipmentLink>());
        return db.WorkcellEquipmentLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && equipmentIds.Contains(l.EquipmentId))
            .OrderBy(l => l.CreatedAtUtc).ToListAsync(ct);
    }

    public Task AddAsync(WorkcellEquipmentLink link, CancellationToken ct = default)
    {
        db.WorkcellEquipmentLinks.Add(link);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(WorkcellEquipmentLink link, CancellationToken ct = default)
    {
        db.WorkcellEquipmentLinks.Remove(link);
        return Task.CompletedTask;
    }
}

public sealed class CaseBranchTransferStore(OperationsDbContext db) : ICaseBranchTransferStore
{
    public Task<List<CaseBranchTransfer>> ListForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.CaseBranchTransfers.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && t.CaseId == caseId)
            .OrderBy(t => t.CreatedAtUtc).ToListAsync(ct);

    public Task<CaseBranchTransfer?> GetAsync(Guid transferId, CancellationToken ct = default) =>
        db.CaseBranchTransfers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TransferId == transferId, ct);

    public Task<List<CaseBranchTransfer>> ListPendingForBranchAsync(
        Guid orgId, Guid branchId, CancellationToken ct = default) =>
        db.CaseBranchTransfers.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && t.ToBranchId == branchId &&
                t.Status == BranchTransferStatuses.Pending)
            .OrderBy(t => t.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(CaseBranchTransfer transfer, CancellationToken ct = default)
    {
        db.CaseBranchTransfers.Add(transfer);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CaseBranchTransfer transfer, CancellationToken ct = default)
    {
        var tracked = db.CaseBranchTransfers.Local.FirstOrDefault(x => x.TransferId == transfer.TransferId);
        if (tracked is not null && !ReferenceEquals(tracked, transfer))
            db.Entry(tracked).CurrentValues.SetValues(transfer);
        else if (db.Entry(transfer).State == EntityState.Detached)
            db.CaseBranchTransfers.Update(transfer);
        return Task.CompletedTask;
    }
}

public sealed class ClinicAgreementStore(OperationsDbContext db) : IClinicAgreementStore
{
    public Task<ClinicAgreement?> GetAsync(Guid agreementId, CancellationToken ct = default) =>
        db.ClinicAgreements.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.AgreementId == agreementId, ct);

    public Task<List<ClinicAgreement>> ListForClinicAsync(Guid orgId, Guid clinicId, CancellationToken ct = default) =>
        db.ClinicAgreements.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.ClinicId == clinicId)
            .OrderByDescending(a => a.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(ClinicAgreement agreement, CancellationToken ct = default)
    {
        db.ClinicAgreements.Add(agreement);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ClinicAgreement agreement, CancellationToken ct = default)
    {
        if (db.Entry(agreement).State == EntityState.Detached) db.ClinicAgreements.Update(agreement);
        return Task.CompletedTask;
    }
}
