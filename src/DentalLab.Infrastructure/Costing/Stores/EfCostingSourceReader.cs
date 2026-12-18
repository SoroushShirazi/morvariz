// Module 09: read-only integration adapter over owning modules (Cases, Catalog,
// CRM, Production, Inventory, Finance, Quality, CAPA, Equipment, Workforce,
// Dispatch). Costing never writes owning-module tables; these queries return
// primitive facts and explicit source references for traceable costing.

using DentalLab.Application.Costing.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Costing;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Finance;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Costing.Stores;

public sealed class EfCostingSourceReader(OperationsDbContext db) : ICostingSourceReader
{
    public async Task<List<CostingCaseFact>> ListCasesAsync(
        Guid orgId, string? query, Guid? clinicId, string? caseStatus, string? productCategory,
        DateOnly? createdFrom, DateOnly? createdTo, CancellationToken ct = default)
    {
        var q = db.Cases.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (clinicId.HasValue) q = q.Where(c => c.ClinicId == clinicId.Value);
        if (!string.IsNullOrWhiteSpace(caseStatus))
        {
            if (Enum.TryParse<CaseStatus>(caseStatus.Trim(), true, out var parsed)) q = q.Where(c => c.Status == parsed);
            else return [];
        }
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(c => c.CaseNumber.Contains(needle) || c.PatientRef.Contains(needle));
        }
        if (createdFrom.HasValue)
        {
            var from = new DateTimeOffset(createdFrom.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            q = q.Where(c => c.CreatedAtUtc >= from);
        }
        if (createdTo.HasValue)
        {
            var to = new DateTimeOffset(createdTo.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            q = q.Where(c => c.CreatedAtUtc < to);
        }
        if (!string.IsNullOrWhiteSpace(productCategory))
        {
            var category = productCategory.Trim();
            var ids = from l in db.CaseLines.IgnoreQueryFilters().AsNoTracking()
                      join ci in db.CatalogItems.IgnoreQueryFilters().AsNoTracking() on l.CatalogItemId equals ci.ItemId
                      where l.OrgId == orgId && ci.OrgId == orgId && l.Status == CaseLineStatus.Active && ci.Category == category
                      select l.CaseId;
            q = q.Where(c => ids.Contains(c.CaseId));
        }
        var cases = await q.OrderByDescending(c => c.CreatedAtUtc).ThenBy(c => c.CaseId).ToListAsync(ct);
        return await BuildCaseFactsAsync(orgId, cases, ct);
    }

    public async Task<CostingCaseFact?> GetCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default)
    {
        var c = await db.Cases.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.CaseId == caseId, ct);
        if (c is null) return null;
        var facts = await BuildCaseFactsAsync(orgId, [c], ct);
        return facts.FirstOrDefault();
    }

    private async Task<List<CostingCaseFact>> BuildCaseFactsAsync(Guid orgId, List<Case> cases, CancellationToken ct)
    {
        if (cases.Count == 0) return [];
        var caseIds = cases.Select(c => c.CaseId).ToList();
        var clinicIds = cases.Select(c => c.ClinicId).Distinct().ToList();
        var clinics = await db.Clinics.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && clinicIds.Contains(x.ClinicId)).ToListAsync(ct);
        var clinicNames = clinics.ToDictionary(c => c.ClinicId, c => c.Name);
        var lines = await db.CaseLines.IgnoreQueryFilters().AsNoTracking().Where(l => l.OrgId == orgId && caseIds.Contains(l.CaseId)).ToListAsync(ct);
        var catalogIds = lines.Select(l => l.CatalogItemId).Distinct().ToList();
        var catalog = await db.CatalogItems.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId && catalogIds.Contains(i.ItemId)).ToListAsync(ct);
        var catalogById = catalog.ToDictionary(i => i.ItemId);
        var tasks = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking().Where(t => t.OrgId == orgId && caseIds.Contains(t.CaseId)).ToListAsync(ct);
        var ncrs = await db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking().Where(n => n.OrgId == orgId && caseIds.Contains(n.CaseId)
            && n.Status != QualityPlanNonconformanceStatus.Closed && n.Status != QualityPlanNonconformanceStatus.Cancelled
            && n.Status != QualityPlanNonconformanceStatus.Rejected).Select(n => new { n.CaseId, n.NcrId }).ToListAsync(ct);
        var result = new List<CostingCaseFact>();
        foreach (var c in cases)
        {
            var caseLines = lines.Where(l => l.CaseId == c.CaseId).OrderBy(l => l.CreatedAtUtc).ThenBy(l => l.CaseLineId).Select(l =>
            {
                catalogById.TryGetValue(l.CatalogItemId, out var item);
                return new CostingCaseLineFact(l.CaseLineId, l.CatalogItemId, l.SnapshotItemCode ?? item?.Code,
                    l.SnapshotItemName ?? item?.Name, item?.Category ?? "Uncategorized", l.Tooth, l.Shade,
                    l.Material, l.Quantity, l.SnapshotUnitPrice, l.SnapshotCurrency, l.Status.ToString(), l.CreatedAtUtc);
            }).ToList();
            var caseTasks = tasks.Where(t => t.CaseId == c.CaseId).ToList();
            var activeTasks = caseTasks.Where(t => t.Status != ProductionTaskStatus.Cancelled).ToList();
            var openTasks = activeTasks.Count(t => t.Status is ProductionTaskStatus.Open or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked);
            var inProgress = activeTasks.Count(t => t.Status == ProductionTaskStatus.InProgress);
            var blocked = activeTasks.Count(t => t.Status == ProductionTaskStatus.Blocked);
            var completed = activeTasks.Count(t => t.Status == ProductionTaskStatus.Completed);
            var rework = activeTasks.Count(t => t.Kind == ProductionTaskKind.Rework);
            var openNcr = ncrs.Count(n => n.CaseId == c.CaseId);
            result.Add(new CostingCaseFact(
                c.CaseId, c.OrgId, c.CaseNumber, c.ClinicId,
                clinicNames.TryGetValue(c.ClinicId, out var cn) ? cn : c.ClinicId.ToString("N")[..8],
                c.BranchId, c.Status.ToString(), c.DueDate,
                c.Status is CaseStatus.Accepted or CaseStatus.Completed ? c.DecidedAtUtc : null,
                c.CreatedAtUtc, caseLines, activeTasks.Count, openTasks, inProgress, blocked, completed, rework, openNcr));
        }
        return result;
    }

    public async Task<CostingTaskFact?> GetTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default)
    {
        var t = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.TaskId == taskId, ct);
        return t is null ? null : new CostingTaskFact(t.TaskId, t.CaseId, t.Title, t.Status.ToString(),
            t.Kind == ProductionTaskKind.Rework, t.SourceInspectionId, t.ParentTaskId);
    }

    public async Task<CostingOperationFact?> GetOperationAsync(Guid orgId, Guid operationId, CancellationToken ct = default)
    {
        var op = await db.ProductionOperations.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.OperationId == operationId, ct);
        if (op is null) return null;
        var task = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.TaskId == op.TaskId, ct);
        if (task is null) return null;
        return new CostingOperationFact(op.OperationId, op.TaskId, task.CaseId, op.Type, op.Status.ToString(),
            op.EquipmentId, op.OperatorMembershipId, op.StartedAtUtc, op.CompletedAtUtc, op.CreatedAtUtc);
    }

    public async Task<List<CostingOperationFact>> ListOperationsAsync(Guid orgId, DateOnly fromDate, DateOnly toDate, CancellationToken ct = default)
    {
        var startUtc = new DateTimeOffset(fromDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var endUtc = new DateTimeOffset(toDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var rows = await (from op in db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
                          join t in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking() on op.TaskId equals t.TaskId
                          where op.OrgId == orgId && t.OrgId == orgId && op.CreatedAtUtc >= startUtc && op.CreatedAtUtc < endUtc
                          select new { op, t.CaseId }).ToListAsync(ct);
        return rows.Select(r => new CostingOperationFact(r.op.OperationId, r.op.TaskId, r.CaseId, r.op.Type,
            r.op.Status.ToString(), r.op.EquipmentId, r.op.OperatorMembershipId, r.op.StartedAtUtc,
            r.op.CompletedAtUtc, r.op.CreatedAtUtc)).ToList();
    }

    public async Task<CostingEquipmentFact?> GetEquipmentAsync(Guid orgId, Guid equipmentId, CancellationToken ct = default)
    {
        var e = await db.Equipment.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.EquipmentId == equipmentId, ct);
        return e is null ? null : new CostingEquipmentFact(e.EquipmentId, e.Name, e.Category, e.Status.ToString());
    }

    public async Task<List<CostingEquipmentFact>> ListEquipmentAsync(Guid orgId, CancellationToken ct = default) =>
        (await db.Equipment.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).OrderBy(x => x.Name).ToListAsync(ct))
            .Select(e => new CostingEquipmentFact(e.EquipmentId, e.Name, e.Category, e.Status.ToString())).ToList();

    public async Task<CostingWorkcenterFact?> GetWorkcenterAsync(Guid orgId, Guid workcellId, CancellationToken ct = default)
    {
        var w = await db.Workcells.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.WorkcellId == workcellId, ct);
        return w is null ? null : new CostingWorkcenterFact(w.WorkcellId, w.Name, w.BranchId);
    }

    public async Task<List<CostingWorkcenterFact>> ListWorkcentersAsync(Guid orgId, CancellationToken ct = default) =>
        (await db.Workcells.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId).OrderBy(x => x.Name).ToListAsync(ct))
            .Select(w => new CostingWorkcenterFact(w.WorkcellId, w.Name, w.BranchId)).ToList();

    public async Task<List<CostingMaterialConsumptionFact>> ListMaterialConsumptionAsync(Guid orgId, Guid? caseId, CancellationToken ct = default)
    {
        var issueQuery = db.MaterialIssues.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId);
        if (caseId.HasValue) issueQuery = issueQuery.Where(i => i.CaseId == caseId);
        var issues = await issueQuery.ToListAsync(ct);
        if (issues.Count == 0) return [];
        var issueIds = issues.Select(i => i.IssueId).ToList();
        var txs = await db.MaterialIssueTransactions.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && issueIds.Contains(t.IssueId)
                && (t.Kind == MaterialIssueTransactionKind.Consumption || t.Kind == MaterialIssueTransactionKind.Waste)).ToListAsync(ct);
        if (txs.Count == 0) return [];
        var itemIds = issues.Select(i => i.ItemId).Distinct().ToList();
        var items = (await db.InventoryItems.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId && itemIds.Contains(i.ItemId)).ToListAsync(ct))
            .ToDictionary(i => i.ItemId);
        var taskIds = issues.Where(i => i.TaskId.HasValue).Select(i => i.TaskId!.Value).Distinct().ToList();
        List<ProductionTask> tasks = taskIds.Count == 0 ? [] : await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && taskIds.Contains(t.TaskId)).ToListAsync(ct);
        var inspectionIds = tasks.Where(t => t.SourceInspectionId.HasValue).Select(t => t.SourceInspectionId!.Value).Distinct().ToList();
        var ncrs = await db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.OrgId == orgId && ((n.ReworkTaskId.HasValue && taskIds.Contains(n.ReworkTaskId.Value))
                || (n.InspectionId.HasValue && inspectionIds.Contains(n.InspectionId.Value)))).ToListAsync(ct);
        var lotIds = issues.Where(i => i.LotId.HasValue).Select(i => i.LotId!.Value).Distinct().ToList();
        List<InventoryLot> lots = lotIds.Count == 0 ? [] : await db.InventoryLots.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && lotIds.Contains(l.LotId)).ToListAsync(ct);
        var lotNumbers = lots.ToDictionary(l => l.LotId, l => l.LotNumber);
        var movements = await db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && itemIds.Contains(m.ItemId) && m.UnitCost != null
                && (m.Type == StockMovementType.Receipt || m.Type == StockMovementType.Opening)).ToListAsync(ct);

        var result = new List<CostingMaterialConsumptionFact>();
        foreach (var tx in txs)
        {
            var issue = issues.First(i => i.IssueId == tx.IssueId);
            items.TryGetValue(issue.ItemId, out var item);
            var task = issue.TaskId.HasValue ? tasks.FirstOrDefault(t => t.TaskId == issue.TaskId.Value) : null;
            var isRework = task?.Kind == ProductionTaskKind.Rework;
            var relatedInspectionId = task?.SourceInspectionId;
            var ncr = task is not null ? ncrs.FirstOrDefault(n => n.ReworkTaskId == task.TaskId) : null;
            if (ncr is null && relatedInspectionId.HasValue) ncr = ncrs.FirstOrDefault(n => n.InspectionId == relatedInspectionId);
            StockMovement? valuation;
            string method;
            if (issue.LotId.HasValue)
            {
                method = "SpecificLotReceiptCost";
                valuation = movements.Where(m => m.ItemId == issue.ItemId && m.LotId == issue.LotId
                        && m.CreatedAtUtc <= issue.IssuedAtUtc)
                    .OrderByDescending(m => m.CreatedAtUtc).ThenByDescending(m => m.MovementId).FirstOrDefault();
            }
            else
            {
                method = "LatestRecordedAcquisitionCost";
                valuation = movements.Where(m => m.ItemId == issue.ItemId && m.CreatedAtUtc <= issue.IssuedAtUtc)
                    .OrderByDescending(m => m.CreatedAtUtc).ThenByDescending(m => m.MovementId).FirstOrDefault();
            }
            var lotNumber = issue.LotId.HasValue && lotNumbers.TryGetValue(issue.LotId.Value, out var ln) ? ln : valuation?.Lot;
            var basis = valuation is null
                ? $"Missing recorded acquisition cost for item {item?.Sku} at issue {issue.IssuedAtUtc:O}."
                : $"{tx.Quantity:0.######} {tx.Unit} × recorded unit cost {valuation.UnitCost:0.######} {valuation.Currency} from movement {valuation.MovementId} ({method})";
            result.Add(new CostingMaterialConsumptionFact(
                tx.TransactionId, issue.IssueId, orgId, issue.BranchId, issue.CaseId, issue.TaskId,
                issue.ItemId, item?.Sku ?? string.Empty, item?.Name ?? "Unknown item", item?.Category ?? "General",
                item?.Unit, tx.Quantity, tx.Unit,
                tx.Kind == MaterialIssueTransactionKind.Waste ? "Waste" : "Consumption",
                tx.CreatedAtUtc, DateOnly.FromDateTime(tx.CreatedAtUtc.UtcDateTime), isRework,
                relatedInspectionId, ncr?.NcrId, lotNumber, issue.LotId, issue.LocationId,
                issue.Reference ?? issue.OpKey, task?.Title, method,
                valuation?.MovementId, valuation?.UnitCost, valuation?.Currency, basis));
        }
        return result;
    }

    public async Task<List<CostingInvoiceFact>> ListInvoicesAsync(Guid orgId, Guid? caseId, Guid? clinicId, CancellationToken ct = default)
    {
        var q = db.Invoices.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(i => i.CaseId == caseId);
        if (clinicId.HasValue) q = q.Where(i => i.ClinicId == clinicId);
        var invoices = await q.OrderByDescending(i => i.CreatedAtUtc).ToListAsync(ct);
        if (invoices.Count == 0) return [];
        var ids = invoices.Select(i => i.InvoiceId).ToList();
        var payments = await db.Payments.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId && ids.Contains(p.InvoiceId)).ToListAsync(ct);
        var paidByInvoice = payments.GroupBy(p => p.InvoiceId).ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));
        var caseIds = invoices.Select(i => i.CaseId).Distinct().ToList();
        var caseNumbers = await db.Cases.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId && caseIds.Contains(c.CaseId))
            .ToDictionaryAsync(c => c.CaseId, c => c.CaseNumber, ct);
        return invoices.Select(i => new CostingInvoiceFact(
            i.InvoiceId, i.InvoiceNumber, i.CaseId,
            caseNumbers.TryGetValue(i.CaseId, out var cn) ? cn : i.CaseId.ToString("N")[..8],
            i.ClinicId, i.Currency, i.Subtotal, i.DiscountAmount, i.Total, i.Status.ToString(),
            i.IssuedAtUtc, i.CreatedAtUtc, paidByInvoice.TryGetValue(i.InvoiceId, out var paid) ? paid : 0m)).ToList();
    }

    public async Task<CostingCapaActionFact?> GetCapaActionAsync(Guid orgId, Guid actionId, CancellationToken ct = default)
    {
        var action = await db.CapaActions.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.OrgId == orgId && a.ActionId == actionId, ct);
        if (action is null) return null;
        var capa = await db.CapaRecords.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == orgId && c.CapaId == action.CapaId, ct);
        return new CostingCapaActionFact(action.ActionId, action.CapaId, capa?.Reference, action.Title, capa?.CaseId, action.Status);
    }

    public async Task<CostingNonconformanceFact?> GetNonconformanceAsync(Guid orgId, Guid ncrId, CancellationToken ct = default)
    {
        var n = await db.QualityPlanNonconformances.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.NcrId == ncrId, ct);
        return n is null ? null : new CostingNonconformanceFact(n.NcrId, n.CaseId, n.BranchId, n.Title, n.Status.ToString());
    }

    public async Task<CostingShipmentFact?> GetShipmentAsync(Guid orgId, Guid shipmentId, CancellationToken ct = default)
    {
        var s = await db.Shipments.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.ShipmentId == shipmentId, ct);
        return s is null ? null : new CostingShipmentFact(s.ShipmentId, s.ShipmentNumber, s.CaseId, s.Status.ToString(), s.DeliveredAtUtc);
    }

    public Task<bool> IsActiveMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.Memberships.IgnoreQueryFilters().AsNoTracking().AnyAsync(m => m.OrgId == orgId && m.MembershipId == membershipId && m.Status == MembershipStatus.Active, ct);

    public async Task<List<Guid>> ListMemberIdsByPermissionAsync(Guid orgId, string permission, CancellationToken ct = default)
    {
        var org = await db.Organizations.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == orgId, ct);
        var activeMembers = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.Status == MembershipStatus.Active)
            .Select(m => m.MembershipId).ToListAsync(ct);
        var result = new HashSet<Guid>();
        if (org is not null && activeMembers.Contains(org.OwnerMembershipId)) result.Add(org.OwnerMembershipId);
        var roleIds = await (from rp in db.RolePermissions.IgnoreQueryFilters().AsNoTracking()
                             join r in db.OrgRoles.IgnoreQueryFilters().AsNoTracking() on rp.RoleId equals r.RoleId
                             where r.OrgId == orgId && rp.Permission == permission
                             select rp.RoleId).Distinct().ToListAsync(ct);
        if (roleIds.Count > 0)
        {
            var grants = await (from g in db.MembershipRoleGrants.IgnoreQueryFilters().AsNoTracking()
                                join m in db.Memberships.IgnoreQueryFilters().AsNoTracking() on g.MembershipId equals m.MembershipId
                                where m.OrgId == orgId && m.Status == MembershipStatus.Active && roleIds.Contains(g.RoleId)
                                select g.MembershipId).Distinct().ToListAsync(ct);
            foreach (var id in grants) result.Add(id);
        }
        return result.ToList();
    }

    public async Task<Guid?> GetUserIdForMembershipAsync(Guid orgId, Guid membershipId, CancellationToken ct = default)
    {
        var m = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == orgId && x.MembershipId == membershipId && x.Status == MembershipStatus.Active, ct);
        return m?.UserId;
    }

    public async Task<Dictionary<Guid, string>> GetMemberNamesAsync(Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default)
    {
        var ids = membershipIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return [];
        var members = await db.Memberships.IgnoreQueryFilters().AsNoTracking().Where(m => m.OrgId == orgId && ids.Contains(m.MembershipId)).ToListAsync(ct);
        var userIds = members.Select(m => m.UserId).Distinct().ToList();
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        var byUser = users.ToDictionary(u => u.Id);
        var result = new Dictionary<Guid, string>();
        foreach (var m in members)
        {
            byUser.TryGetValue(m.UserId, out var u);
            result[m.MembershipId] = !string.IsNullOrWhiteSpace(u?.DisplayName) ? u!.DisplayName
                : !string.IsNullOrWhiteSpace(u?.UserName) ? u!.UserName
                : !string.IsNullOrWhiteSpace(u?.Email) ? u!.Email
                : m.MembershipId.ToString("N")[..8];
        }
        return result;
    }

    public async Task<Dictionary<Guid, string>> GetCaseNumbersAsync(Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default)
    {
        var ids = caseIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.Cases.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId && ids.Contains(c.CaseId))
            .ToDictionaryAsync(c => c.CaseId, c => c.CaseNumber, ct);
    }

    public async Task<Dictionary<Guid, string>> GetWorkcenterNamesAsync(Guid orgId, IReadOnlyCollection<Guid> workcenterIds, CancellationToken ct = default)
    {
        var ids = workcenterIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.Workcells.IgnoreQueryFilters().AsNoTracking().Where(w => w.OrgId == orgId && ids.Contains(w.WorkcellId))
            .ToDictionaryAsync(w => w.WorkcellId, w => w.Name, ct);
    }

    public async Task<Dictionary<Guid, string>> GetEquipmentNamesAsync(Guid orgId, IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct = default)
    {
        var ids = equipmentIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.Equipment.IgnoreQueryFilters().AsNoTracking().Where(e => e.OrgId == orgId && ids.Contains(e.EquipmentId))
            .ToDictionaryAsync(e => e.EquipmentId, e => e.Name, ct);
    }
}
