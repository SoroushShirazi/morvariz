// Read-only CAD/CAM production composition store. One page loads its related
// rows in bounded batches (no per-job queries), always filters by OrgId, and
// projects only persisted values. No writes, no migrations.

using DentalLab.Application.Cases;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Files;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Identity;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using DentalLab.Application.Cases.Ports;
using DomainEquipment = DentalLab.Domain.Equipment.Equipment;

namespace DentalLab.Infrastructure.Cases.Stores;

public sealed class ProductionVisualizationStore(OperationsDbContext db) : IProductionVisualizationStore
{
    public async Task<ProductionVisualizationOverview> GetOverviewAsync(
        Guid orgId, Guid? branchId = null, CancellationToken ct = default)
    {
        var countsQuery = db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId);
        if (branchId.HasValue)
            countsQuery = countsQuery.Where(t => db.Cases.IgnoreQueryFilters()
                .Any(c => c.OrgId == orgId && c.CaseId == t.CaseId && c.BranchId == branchId.Value));
        var counts = await countsQuery
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        int Count(ProductionTaskStatus status) =>
            counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0;
        var total = counts.Sum(c => c.Count);
        var reworkQuery = db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && t.Kind == ProductionTaskKind.Rework
                && (t.Status == ProductionTaskStatus.Open
                    || t.Status == ProductionTaskStatus.InProgress
                    || t.Status == ProductionTaskStatus.Blocked));
        if (branchId.HasValue)
            reworkQuery = reworkQuery.Where(t => db.Cases.IgnoreQueryFilters()
                .Any(c => c.OrgId == orgId && c.CaseId == t.CaseId && c.BranchId == branchId.Value));
        var rework = await reworkQuery.CountAsync(ct);
        return new ProductionVisualizationOverview(
            total,
            Count(ProductionTaskStatus.Open),
            Count(ProductionTaskStatus.InProgress),
            Count(ProductionTaskStatus.Blocked),
            Count(ProductionTaskStatus.Completed),
            Count(ProductionTaskStatus.Cancelled),
            rework);
    }

    public async Task<(IReadOnlyList<ProductionJobSummary> Items, int Total)> ListJobsAsync(
        Guid orgId, ProductionVisualizationScope scope, ProductionVisualizationQuery query,
        CancellationToken ct = default)
    {
        var q = db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId);
        if (scope.BranchId.HasValue)
            q = q.Where(t => db.Cases.IgnoreQueryFilters()
                .Any(c => c.OrgId == orgId && c.CaseId == t.CaseId && c.BranchId == scope.BranchId.Value));

        if (!string.IsNullOrWhiteSpace(query.Status)
            && Enum.TryParse<ProductionTaskStatus>(query.Status, ignoreCase: true, out var status))
            q = q.Where(t => t.Status == status);
        if (!string.IsNullOrWhiteSpace(query.Kind)
            && Enum.TryParse<ProductionTaskKind>(query.Kind, ignoreCase: true, out var kind))
            q = q.Where(t => t.Kind == kind);
        if (!string.IsNullOrWhiteSpace(query.Priority)
            && Enum.TryParse<ProductionTaskPriority>(query.Priority, ignoreCase: true, out var priority))
            q = q.Where(t => t.Priority == priority);
        if (query.AssignedTo.HasValue)
            q = q.Where(t => t.AssignedMembershipId == query.AssignedTo.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search;
            if (scope.Cases)
            {
                q = q.Where(t => t.Title.Contains(term)
                    || db.Cases.IgnoreQueryFilters().Any(c =>
                        c.OrgId == orgId && c.CaseId == t.CaseId
                        && (c.CaseNumber.Contains(term) || c.PatientRef.Contains(term))));
            }
            else
            {
                q = q.Where(t => t.Title.Contains(term));
            }
        }

        if (query.EquipmentId.HasValue)
        {
            var equipmentId = query.EquipmentId.Value;
            q = q.Where(t => db.ProductionOperations.IgnoreQueryFilters().Any(o =>
                o.OrgId == orgId && o.TaskId == t.TaskId && o.EquipmentId == equipmentId));
        }

        if (query.WorkcellId.HasValue)
        {
            var workcellId = query.WorkcellId.Value;
            q = q.Where(t => db.ProductionOperations.IgnoreQueryFilters().Any(o =>
                o.OrgId == orgId && o.TaskId == t.TaskId && o.EquipmentId != null
                && db.WorkcellEquipmentLinks.IgnoreQueryFilters().Any(l =>
                    l.OrgId == orgId && l.WorkcellId == workcellId
                    && l.EquipmentId == o.EquipmentId)));
        }

        var total = await q.CountAsync(ct);
        q = query.Sort switch
        {
            "due" => q.OrderBy(t => t.DueDate)
                .ThenBy(t => t.Status)
                .ThenByDescending(t => t.CreatedAtUtc),
            "created" => q.OrderByDescending(t => t.CreatedAtUtc),
            "priority" => q.OrderByDescending(t => t.Priority)
                .ThenBy(t => t.DueDate)
                .ThenByDescending(t => t.CreatedAtUtc),
            "title" => q.OrderBy(t => t.Title).ThenBy(t => t.CreatedAtUtc),
            _ => q.OrderBy(t => t.Status)
                .ThenBy(t => t.DueDate)
                .ThenByDescending(t => t.CreatedAtUtc),
        };
        var tasks = await q
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var data = await LoadDataAsync(orgId, tasks, scope, detail: false, ct);
        return (tasks.Select(t => BuildSummary(orgId, t, data, scope)).ToList(), total);
    }

    public async Task<ProductionJobDetail?> GetJobAsync(
        Guid orgId, Guid taskId, ProductionVisualizationScope scope,
        CancellationToken ct = default)
    {
        var task = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(t => t.OrgId == orgId && t.TaskId == taskId, ct);
        if (task is null) return null;
        if (scope.BranchId.HasValue)
        {
            var inBranch = await db.Cases.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(c => c.OrgId == orgId && c.CaseId == task.CaseId && c.BranchId == scope.BranchId.Value, ct);
            if (!inBranch) return null;
        }

        var data = await LoadDataAsync(orgId, [task], scope, detail: true, ct);
        var summary = BuildSummary(orgId, task, data, scope);
        var caseRow = data.Cases.GetValueOrDefault(task.CaseId);
        var lines = data.LinesByCase.GetValueOrDefault(task.CaseId, []);
        var ops = data.OperationsByTask.GetValueOrDefault(task.TaskId, []);
        var handoffs = data.HandoffsByCase.GetValueOrDefault(task.CaseId, [])
            .OrderByDescending(h => h.CreatedAtUtc).Take(20).ToList();
        var assets = data.AssetsByCase.GetValueOrDefault(task.CaseId, []);
        var inspections = data.InspectionsByCase.GetValueOrDefault(task.CaseId, []);
        var holds = data.ActiveHolds.Where(h =>
            (h.ScopeKind == HoldScopeKind.Case && h.ScopeId == task.CaseId)
            || (h.ScopeKind == HoldScopeKind.Task && h.ScopeId == task.TaskId)).ToList();
        var movements = data.Movements
            .Where(m => m.Movement.TaskId == task.TaskId
                || (m.Movement.TaskId == null && m.Movement.CaseId == task.CaseId))
            .OrderByDescending(m => m.Movement.CreatedAtUtc).Take(100).ToList();

        var latestVersion = assets.Count == 0 ? 0 : assets.Max(a => a.Asset.Version);
        var activeHandoff = SelectHandoff(task, data);
        var detailHandoffs = handoffs.Select(h => ToDesignReference(h, data, latestVersion)).ToList();
        var detailAssets = assets.Select(a => new ProductionAssetRow(
            a.Asset.AssetId, a.Asset.FileName, a.Asset.ContentType, a.Asset.SizeBytes,
            a.Asset.Sha256, a.Asset.Version, a.Role,
            a.Asset.UploadedByMembershipId, data.MemberName(a.Asset.UploadedByMembershipId),
            a.Asset.CreatedAtUtc,
            activeHandoff is not null
                && activeHandoff.AssetId == a.Asset.AssetId
                && activeHandoff.AssetVersion == a.Asset.Version)).ToList();
        var detailOps = ops.OrderBy(o => o.CreatedAtUtc).Select(o =>
        {
            var equipment = o.EquipmentId.HasValue ? data.Equipment.GetValueOrDefault(o.EquipmentId.Value) : null;
            return new ProductionOperationRow(
                o.OperationId, o.Type, o.Status.ToString(),
                o.EquipmentId, equipment?.Name,
                o.OperatorMembershipId, data.MemberName(o.OperatorMembershipId),
                o.StartedAtUtc, o.CompletedAtUtc, o.Outcome, o.MovementId, o.CreatedAtUtc);
        }).ToList();
        var detailInspections = inspections.OrderByDescending(i => i.CreatedAtUtc).Select(i =>
            new ProductionInspectionRow(
                i.InspectionId, i.Verdict.ToString(), i.TaskId, i.Reason,
                i.InspectorMembershipId, data.MemberName(i.InspectorMembershipId), i.CreatedAtUtc)).ToList();
        var detailHolds = holds.OrderByDescending(h => h.CreatedAtUtc).Select(h =>
            new ProductionHoldRow(h.HoldId, h.ScopeKind.ToString(), h.ScopeId, h.Reason, h.CreatedAtUtc)).ToList();
        var detailMaterials = movements.Select(m => new ProductionMaterialRow(
            m.Movement.MovementId, m.Movement.ItemId, m.Item.Sku, m.Item.Name,
            m.Movement.Unit, m.Movement.Quantity, m.Movement.Type.ToString(),
            m.Movement.Lot, m.Movement.ExpiryDate, m.Movement.TaskId,
            m.Movement.CreatedAtUtc)).ToList();
        var timeline = BuildTimeline(task, data, movements).Take(100).ToList();

        return new ProductionJobDetail(
            summary,
            scope.Cases ? caseRow?.PatientRef : null,
            scope.Cases && caseRow is not null ? data.ClinicName(caseRow.ClinicId) : null,
            lines.Select(l => new ProductionCaseLine(
                l.CaseLineId, l.Tooth, l.Shade, l.Material, l.Quantity,
                l.SnapshotItemName ?? data.CatalogName(l.CatalogItemId), l.UnitRole)).ToList(),
            detailOps, detailHandoffs, detailAssets, detailInspections, detailHolds,
            detailMaterials, timeline, []);
    }

    // ---- batched context ----------------------------------------------------

    private sealed record AssetLinkRow(Guid CaseId, DigitalAsset Asset, string? Role);
    private sealed record MovementRow(StockMovement Movement, InventoryItem Item);

    private sealed class JobData
    {
        public Dictionary<Guid, Case> Cases { get; init; } = [];
        public Dictionary<Guid, List<CaseLine>> LinesByCase { get; init; } = [];
        public Dictionary<Guid, List<ProductionOperation>> OperationsByTask { get; init; } = [];
        public Dictionary<Guid, List<DesignHandoff>> HandoffsByCase { get; init; } = [];
        public Dictionary<Guid, List<AssetLinkRow>> AssetsByCase { get; init; } = [];
        public Dictionary<Guid, List<QualityInspection>> InspectionsByCase { get; init; } = [];
        public List<QualityHold> ActiveHolds { get; init; } = [];
        public List<MovementRow> Movements { get; init; } = [];
        public Dictionary<Guid, DomainEquipment> Equipment { get; init; } = [];
        public Dictionary<Guid, List<Workcell>> WorkcellsByEquipment { get; init; } = [];
        public Dictionary<Guid, string> Members { get; init; } = [];
        public Dictionary<Guid, string> CatalogItems { get; init; } = [];
        public List<CaseEvent> CaseEvents { get; init; } = [];
        public List<ProductionTask> ReworkTasks { get; init; } = [];
        public Dictionary<Guid, Clinic> Clinics { get; init; } = [];
        public bool WritesBlocked { get; init; }

        public string? MemberName(Guid? id) =>
            id.HasValue && Members.TryGetValue(id.Value, out var name) ? name : null;
        public string? CatalogName(Guid id) =>
            CatalogItems.TryGetValue(id, out var name) ? name : null;
        public string? ClinicName(Guid id) =>
            Clinics.TryGetValue(id, out var clinic) ? clinic.Name : null;
    }

    private async Task<JobData> LoadDataAsync(
        Guid orgId, IReadOnlyList<ProductionTask> tasks,
        ProductionVisualizationScope scope, bool detail, CancellationToken ct)
    {
        var caseIds = tasks.Select(t => t.CaseId).Distinct().ToList();
        var taskIds = tasks.Select(t => t.TaskId).Distinct().ToList();

        var cases = new Dictionary<Guid, Case>();
        var linesByCase = new Dictionary<Guid, List<CaseLine>>();
        var clinics = new Dictionary<Guid, Clinic>();
        if (scope.Cases && caseIds.Count > 0)
        {
            foreach (var c in await db.Cases.IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.OrgId == orgId && caseIds.Contains(c.CaseId)).ToListAsync(ct))
                cases[c.CaseId] = c;
            foreach (var group in (await db.CaseLines.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.OrgId == orgId && caseIds.Contains(l.CaseId)).ToListAsync(ct))
                .GroupBy(l => l.CaseId))
                linesByCase[group.Key] = group.OrderBy(l => l.Tooth).ToList();
            var clinicIds = cases.Values.Select(c => c.ClinicId).Distinct().ToList();
            foreach (var clinic in await db.Clinics.IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.OrgId == orgId && clinicIds.Contains(c.ClinicId)).ToListAsync(ct))
                clinics[clinic.ClinicId] = clinic;
        }

        var operationsByTask = new Dictionary<Guid, List<ProductionOperation>>();
        var ops = await db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId && taskIds.Contains(o.TaskId))
            .OrderBy(o => o.CreatedAtUtc).ToListAsync(ct);
        foreach (var group in ops.GroupBy(o => o.TaskId)) operationsByTask[group.Key] = group.ToList();

        var handoffsByCase = new Dictionary<Guid, List<DesignHandoff>>();
        var handoffs = await db.DesignHandoffs.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && caseIds.Contains(h.CaseId))
            .OrderByDescending(h => h.CreatedAtUtc).ToListAsync(ct);
        foreach (var group in handoffs.GroupBy(h => h.CaseId)) handoffsByCase[group.Key] = group.ToList();

        var assetsByCase = new Dictionary<Guid, List<AssetLinkRow>>();
        if (scope.Assets && caseIds.Count > 0)
        {
            var rows = await (from l in db.CaseAssetLinks.IgnoreQueryFilters().AsNoTracking()
                              join a in db.DigitalAssets.IgnoreQueryFilters().AsNoTracking()
                                  on l.AssetId equals a.AssetId
                              where l.OrgId == orgId && a.OrgId == orgId
                                  && caseIds.Contains(l.CaseId) && !a.IsDeleted
                              select new { l.CaseId, l.Role, Asset = a }).ToListAsync(ct);
            foreach (var group in rows.GroupBy(r => r.CaseId))
                assetsByCase[group.Key] = group.Select(r => new AssetLinkRow(r.CaseId, r.Asset, r.Role))
                    .OrderBy(r => r.Asset.CreatedAtUtc).ToList();
        }

        var inspectionsByCase = new Dictionary<Guid, List<QualityInspection>>();
        var holds = new List<QualityHold>();
        if (scope.Quality)
        {
            var inspections = await db.QualityInspections.IgnoreQueryFilters().AsNoTracking()
                .Where(i => i.OrgId == orgId && caseIds.Contains(i.CaseId))
                .OrderBy(i => i.CreatedAtUtc).ToListAsync(ct);
            foreach (var group in inspections.GroupBy(i => i.CaseId))
                inspectionsByCase[group.Key] = group.ToList();
            holds = await db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
                .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active
                    && ((h.ScopeKind == HoldScopeKind.Case && caseIds.Contains(h.ScopeId))
                        || (h.ScopeKind == HoldScopeKind.Task && taskIds.Contains(h.ScopeId))))
                .OrderByDescending(h => h.CreatedAtUtc).ToListAsync(ct);
        }

        var movements = new List<MovementRow>();
        if (scope.Inventory)
        {
            var rows = await (from m in db.StockMovements.IgnoreQueryFilters().AsNoTracking()
                              join i in db.InventoryItems.IgnoreQueryFilters().AsNoTracking()
                                  on m.ItemId equals i.ItemId
                              where m.OrgId == orgId && i.OrgId == orgId
                                  && ((m.TaskId != null && taskIds.Contains(m.TaskId.Value))
                                      || (m.CaseId != null && caseIds.Contains(m.CaseId.Value)))
                              orderby m.CreatedAtUtc descending
                              select new { Movement = m, Item = i }).Take(300).ToListAsync(ct);
            movements = rows.Select(r => new MovementRow(r.Movement, r.Item)).ToList();
        }

        var equipment = new Dictionary<Guid, DomainEquipment>();
        var workcellsByEquipment = new Dictionary<Guid, List<Workcell>>();
        if (scope.Equipment)
        {
            foreach (var e in await db.Equipment.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.OrgId == orgId).ToListAsync(ct))
                equipment[e.EquipmentId] = e;
            var workcells = await db.Workcells.IgnoreQueryFilters().AsNoTracking()
                .Where(w => w.OrgId == orgId && w.IsActive).ToListAsync(ct);
            var links = await db.WorkcellEquipmentLinks.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.OrgId == orgId).ToListAsync(ct);
            var workcellById = workcells.ToDictionary(w => w.WorkcellId);
            foreach (var group in links.GroupBy(l => l.EquipmentId))
            {
                workcellsByEquipment[group.Key] = group
                    .Select(l => workcellById.GetValueOrDefault(l.WorkcellId))
                    .Where(w => w is not null).Select(w => w!).ToList();
            }
        }

        var members = new Dictionary<Guid, string>();
        var memberRows = await (from m in db.Memberships.IgnoreQueryFilters().AsNoTracking()
                                join u in db.Users.AsNoTracking() on m.UserId equals u.Id
                                where m.OrgId == orgId
                                select new { m.MembershipId, u.DisplayName, u.UserName }).ToListAsync(ct);
        foreach (var m in memberRows)
            members[m.MembershipId] = string.IsNullOrWhiteSpace(m.DisplayName)
                ? (m.UserName ?? m.MembershipId.ToString()[..8]) : m.DisplayName;

        var catalogItems = new Dictionary<Guid, string>();
        if (scope.Cases && linesByCase.Count > 0)
        {
            var itemIds = linesByCase.Values.SelectMany(l => l).Select(l => l.CatalogItemId).Distinct().ToList();
            foreach (var item in await db.CatalogItems.IgnoreQueryFilters().AsNoTracking()
                .Where(i => i.OrgId == orgId && itemIds.Contains(i.ItemId)).ToListAsync(ct))
                catalogItems[item.ItemId] = item.Name;
        }

        var events = new List<CaseEvent>();
        if (detail && scope.Cases && caseIds.Count > 0)
        {
            events = await db.CaseEvents.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.OrgId == orgId && caseIds.Contains(e.CaseId))
                .OrderByDescending(e => e.CreatedAtUtc).Take(150).ToListAsync(ct);
        }

        var reworkTasks = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && caseIds.Contains(t.CaseId)
                && t.Kind == ProductionTaskKind.Rework).ToListAsync(ct);

        var orgStatus = await db.Organizations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId).Select(o => (OrgStatus?)o.Status).FirstOrDefaultAsync(ct);
        var writesBlocked = orgStatus != OrgStatus.Active;

        return new JobData
        {
            Cases = cases,
            LinesByCase = linesByCase,
            OperationsByTask = operationsByTask,
            HandoffsByCase = handoffsByCase,
            AssetsByCase = assetsByCase,
            InspectionsByCase = inspectionsByCase,
            ActiveHolds = holds,
            Movements = movements,
            Equipment = equipment,
            WorkcellsByEquipment = workcellsByEquipment,
            Members = members,
            CatalogItems = catalogItems,
            CaseEvents = events,
            ReworkTasks = reworkTasks,
            Clinics = clinics,
            WritesBlocked = writesBlocked,
        };
    }

    // ---- projection ---------------------------------------------------------

    private static ProductionJobSummary BuildSummary(
        Guid orgId, ProductionTask task, JobData data, ProductionVisualizationScope scope)
    {
        var kase = data.Cases.GetValueOrDefault(task.CaseId);
        var lines = data.LinesByCase.GetValueOrDefault(task.CaseId, []);
        var ops = data.OperationsByTask.GetValueOrDefault(task.TaskId, []);
        var handoff = SelectHandoff(task, data);
        var latestVersion = scope.Assets
            ? data.AssetsByCase.GetValueOrDefault(task.CaseId, [])
                .Select(a => a.Asset.Version).DefaultIfEmpty(0).Max()
            : 0;
        var design = handoff is null ? null : ToDesignReference(handoff, data, latestVersion);
        var opSummary = SummarizeOperations(ops);
        var currentEquipmentId = SelectOperationEquipmentId(ops);
        var equipment = scope.Equipment && currentEquipmentId.HasValue
            ? data.Equipment.GetValueOrDefault(currentEquipmentId.Value) : null;
        var workcell = scope.Equipment && currentEquipmentId.HasValue
            && data.WorkcellsByEquipment.TryGetValue(currentEquipmentId.Value, out var cells)
            ? cells.FirstOrDefault() : null;
        var quality = scope.Quality
            ? SummarizeQuality(task, data)
            : null;
        var materials = scope.Inventory ? SummarizeMaterials(task, data) : null;
        var restorationNames = lines
            .Select(l => l.SnapshotItemName ?? data.CatalogName(l.CatalogItemId))
            .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
        var teeth = lines.Select(l => l.Tooth).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct().ToList();
        var blockers = BuildBlockers(orgId, task, data, scope, design, equipment, ops);
        var lastActivity = new[]
        {
            (DateTimeOffset?)task.CreatedAtUtc,
            task.StartedAtUtc,
            task.CompletedAtUtc,
            opSummary.LastActivityAtUtc,
            design?.CreatedAtUtc,
            quality?.LatestAtUtc,
            materials?.LastAtUtc,
        }.Where(v => v.HasValue).Select(v => v!.Value).DefaultIfEmpty(task.CreatedAtUtc).Max();

        return new ProductionJobSummary(
            task.TaskId, task.CaseId,
            kase?.CaseNumber, kase?.Status.ToString(), kase?.Priority.ToString(),
            task.Title, task.Kind.ToString(), task.Status.ToString(), task.Priority.ToString(),
            task.AssignedMembershipId, data.MemberName(task.AssignedMembershipId), task.DueDate,
            task.CreatedAtUtc, task.StartedAtUtc, task.CompletedAtUtc, task.StatusNote,
            lines.Count,
            restorationNames.Count == 0 ? null : string.Join(", ", restorationNames),
            teeth.Count == 0 ? null : string.Join(", ", teeth),
            design, opSummary,
            currentEquipmentId, equipment?.Name, equipment?.Status.ToString(),
            workcell?.WorkcellId, workcell?.Name,
            quality, materials, blockers, lastActivity, data.WritesBlocked);
    }

    private static DesignHandoff? SelectHandoff(ProductionTask task, JobData data)
    {
        var all = data.HandoffsByCase.GetValueOrDefault(task.CaseId, [])
            .Where(h => h.Status == DesignHandoffStatus.Active).ToList();
        return all.Where(h => h.TaskId == task.TaskId)
            .OrderByDescending(h => h.CreatedAtUtc).FirstOrDefault()
            ?? all.OrderByDescending(h => h.CreatedAtUtc).FirstOrDefault();
    }

    private static ProductionDesignReference ToDesignReference(
        DesignHandoff handoff, JobData data, int latestVersion)
    {
        var asset = data.AssetsByCase.Values.SelectMany(v => v)
            .FirstOrDefault(a => a.Asset.AssetId == handoff.AssetId)?.Asset;
        return new ProductionDesignReference(
            handoff.HandoffId, handoff.AssetId, asset?.FileName, asset?.ContentType,
            handoff.AssetVersion, handoff.SourceRevisionNumber, handoff.Status.ToString(),
            handoff.CreatedAtUtc, latestVersion > handoff.AssetVersion, latestVersion);
    }

    private static ProductionOperationSummary SummarizeOperations(IReadOnlyList<ProductionOperation> ops)
    {
        var inProgress = ops.Where(o => o.Status == ProductionOperationStatus.InProgress).ToList();
        var pending = ops.Where(o => o.Status == ProductionOperationStatus.Pending).ToList();
        var current = inProgress.OrderBy(o => o.StartedAtUtc ?? o.CreatedAtUtc).FirstOrDefault()
            ?? pending.OrderBy(o => o.CreatedAtUtc).FirstOrDefault();
        var lastAt = ops.Select(o => (DateTimeOffset?)(o.CompletedAtUtc ?? o.StartedAtUtc ?? o.CreatedAtUtc))
            .Where(v => v.HasValue).Select(v => v!.Value).DefaultIfEmpty().Max();
        return new ProductionOperationSummary(
            ops.Count,
            pending.Count,
            inProgress.Count,
            ops.Count(o => o.Status == ProductionOperationStatus.Done),
            ops.Count(o => o.Status == ProductionOperationStatus.Skipped),
            current?.Type,
            lastAt == default ? null : lastAt);
    }

    private static Guid? SelectOperationEquipmentId(IReadOnlyList<ProductionOperation> ops)
    {
        var current = ops.FirstOrDefault(o => o.Status == ProductionOperationStatus.InProgress)
            ?? ops.OrderByDescending(o => o.CreatedAtUtc).FirstOrDefault(o => o.EquipmentId.HasValue);
        return current?.EquipmentId;
    }

    private static ProductionQualitySummary SummarizeQuality(ProductionTask task, JobData data)
    {
        var inspections = data.InspectionsByCase.GetValueOrDefault(task.CaseId, []);
        var latest = inspections.OrderByDescending(i => i.CreatedAtUtc).FirstOrDefault();
        var holds = data.ActiveHolds.Count(h =>
            (h.ScopeKind == HoldScopeKind.Case && h.ScopeId == task.CaseId)
            || (h.ScopeKind == HoldScopeKind.Task && h.ScopeId == task.TaskId));
        return new ProductionQualitySummary(
            inspections.Count, latest?.Verdict.ToString(), latest?.CreatedAtUtc,
            inspections.Count(i => i.Verdict == InspectionVerdict.Fail), holds);
    }

    private static ProductionMaterialSummary SummarizeMaterials(ProductionTask task, JobData data)
    {
        var rows = data.Movements.Where(m => m.Movement.TaskId == task.TaskId)
            .OrderByDescending(m => m.Movement.CreatedAtUtc).ToList();
        var last = rows.FirstOrDefault();
        return new ProductionMaterialSummary(
            rows.Count, last?.Item.Name, last?.Movement.Lot, last?.Movement.CreatedAtUtc);
    }

    private static List<ProductionBlocker> BuildBlockers(
        Guid orgId, ProductionTask task, JobData data, ProductionVisualizationScope scope,
        ProductionDesignReference? design, DomainEquipment? equipment,
        IReadOnlyList<ProductionOperation> ops)
    {
        var list = new List<ProductionBlocker>();
        var caseHref = $"/org/{orgId}/cases/{task.CaseId}#case-production";
        var terminal = task.Status is ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled;

        void Add(string code, string severity, string? detail, string? recordKind, Guid? recordId, string href) =>
            list.Add(new ProductionBlocker(code, severity, detail, recordKind, recordId, href));

        if (data.WritesBlocked)
            Add("organization.suspended", "blocking", null, "organization", null, caseHref);

        if (task.Status == ProductionTaskStatus.Blocked)
            Add("task.blocked", "blocking", task.StatusNote, "task", task.TaskId, $"{caseHref}#task-{task.TaskId}");

        if (scope.Quality)
        {
            foreach (var hold in data.ActiveHolds.Where(h =>
                (h.ScopeKind == HoldScopeKind.Case && h.ScopeId == task.CaseId)
                || (h.ScopeKind == HoldScopeKind.Task && h.ScopeId == task.TaskId)))
            {
                Add("quality.hold-active", "blocking", hold.Reason, "quality-hold", hold.HoldId,
                    $"/org/{orgId}/quality-center");
            }
            var reworkFor = new HashSet<Guid>(data.ReworkTasks
                .Where(t => t.CaseId == task.CaseId)
                .Select(t => t.SourceInspectionId).OfType<Guid>());
            foreach (var fail in data.InspectionsByCase.GetValueOrDefault(task.CaseId, [])
                .Where(i => i.Verdict == InspectionVerdict.Fail && !reworkFor.Contains(i.InspectionId)))
            {
                Add("quality.failed-without-rework", "blocking", fail.Reason, "inspection", fail.InspectionId,
                    $"/org/{orgId}/cases/{task.CaseId}#inspection-{fail.InspectionId}");
            }
        }

        if (!terminal && design is null)
            Add("handoff.missing", "attention", null, "case", task.CaseId,
                $"/org/{orgId}/studio?caseId={task.CaseId}");
        if (design is not null && design.IsStale)
            Add("handoff.newer-version", "attention",
                $"v{design.LatestCaseAssetVersion}", "case", task.CaseId,
                $"/org/{orgId}/studio?caseId={task.CaseId}");

        if (scope.Equipment && equipment is not null
            && equipment.Status != EquipmentStatus.Active
            && ops.Any(o => o.Status is ProductionOperationStatus.Pending or ProductionOperationStatus.InProgress))
        {
            Add("equipment.out-of-service", "blocking", equipment.Name, "equipment", equipment.EquipmentId,
                $"/org/{orgId}/equipment");
        }

        if (scope.Assets && data.Cases.TryGetValue(task.CaseId, out var kase)
            && kase.Status == CaseStatus.Accepted
            && data.AssetsByCase.GetValueOrDefault(task.CaseId, []).Count == 0)
        {
            Add("assets.missing", "attention", null, "case", task.CaseId,
                $"/org/{orgId}/cases/{task.CaseId}#case-files");
        }

        return list;
    }

    private static List<ProductionTimelineRow> BuildTimeline(
        ProductionTask task, JobData data, IReadOnlyList<MovementRow> movements)
    {
        var rows = new List<ProductionTimelineRow>();
        var hasCaseEvents = data.CaseEvents.Count > 0;
        if (hasCaseEvents)
        {
            // The case event ledger is the canonical chronological source; do not
            // re-project the same task/handoff/inspection rows and duplicate them.
            rows.AddRange(data.CaseEvents.Select(e => new ProductionTimelineRow(
                "case", e.Action, e.ActorMembershipId, data.MemberName(e.ActorMembershipId),
                e.Detail ?? e.Reason, e.CreatedAtUtc)));
        }
        else
        {
            rows.Add(new ProductionTimelineRow("task", "task.created", task.CreatedByMembershipId,
                data.MemberName(task.CreatedByMembershipId), task.Title, task.CreatedAtUtc));
            foreach (var op in data.OperationsByTask.GetValueOrDefault(task.TaskId, []))
            {
                if (op.StartedAtUtc.HasValue)
                    rows.Add(new ProductionTimelineRow("operation", "operation.started",
                        op.OperatorMembershipId, data.MemberName(op.OperatorMembershipId),
                        op.Type, op.StartedAtUtc.Value));
                if (op.CompletedAtUtc.HasValue)
                    rows.Add(new ProductionTimelineRow("operation", "operation.completed",
                        op.OperatorMembershipId, data.MemberName(op.OperatorMembershipId),
                        op.Type, op.CompletedAtUtc.Value));
            }
            if (task.StartedAtUtc.HasValue)
                rows.Add(new ProductionTimelineRow("task", "task.started", task.AssignedMembershipId,
                    data.MemberName(task.AssignedMembershipId), task.Title, task.StartedAtUtc.Value));
            if (task.CompletedAtUtc.HasValue)
                rows.Add(new ProductionTimelineRow("task", "task.completed", task.AssignedMembershipId,
                    data.MemberName(task.AssignedMembershipId), task.StatusNote, task.CompletedAtUtc.Value));
            rows.AddRange(data.HandoffsByCase.GetValueOrDefault(task.CaseId, []).Select(h =>
                new ProductionTimelineRow("handoff", "handoff.created", h.CreatedByMembershipId,
                    data.MemberName(h.CreatedByMembershipId),
                    $"v{h.AssetVersion}{(h.SourceRevisionNumber.HasValue ? $" / r{h.SourceRevisionNumber}" : "")}",
                    h.CreatedAtUtc)));
            rows.AddRange(data.InspectionsByCase.GetValueOrDefault(task.CaseId, []).Select(i =>
                new ProductionTimelineRow("inspection", i.Verdict.ToString(), i.InspectorMembershipId,
                    data.MemberName(i.InspectorMembershipId), i.Reason, i.CreatedAtUtc)));
        }
        rows.AddRange(data.ActiveHolds.Where(h =>
            (h.ScopeKind == HoldScopeKind.Case && h.ScopeId == task.CaseId)
            || (h.ScopeKind == HoldScopeKind.Task && h.ScopeId == task.TaskId)).Select(h =>
            new ProductionTimelineRow("hold", "hold.created", h.CreatedByMembershipId,
                data.MemberName(h.CreatedByMembershipId), h.Reason, h.CreatedAtUtc)));
        rows.AddRange(movements.Select(m => new ProductionTimelineRow(
            "material", m.Movement.Type.ToString(), m.Movement.ActorMembershipId,
            data.MemberName(m.Movement.ActorMembershipId),
            $"{m.Item.Name} {m.Movement.Quantity} {m.Movement.Unit}"
                + (string.IsNullOrWhiteSpace(m.Movement.Lot) ? "" : $" / {m.Movement.Lot}"),
            m.Movement.CreatedAtUtc)));

        return rows.OrderByDescending(r => r.AtUtc).ToList();
    }
}
