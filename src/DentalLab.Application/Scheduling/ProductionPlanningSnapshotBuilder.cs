// Module 05: builds a deterministic, hashable planning snapshot from existing
// owning tables (cases, production tasks/dependencies/materials/holds,
// workcells/equipment/downtime, active members/skills/leaves, inventory
// availability, and configured calendars). The same builder regenerates the
// live snapshot at publish time to detect stale proposals.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Equipment;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Application.Workforce;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Scheduling;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Scheduling;

public sealed class ProductionPlanningSnapshotBuilder(
    IProductionOptimizationStore store,
    IEquipmentStore equipmentStore,
    IEquipmentCenterStore equipmentCenter,
    InventoryService inventory,
    ITechnicianQualificationProvider qualificationProvider,
    ITechnicianAvailabilityProvider availabilityProvider,
    IClock clock)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ProductionOptimizationInput> BuildAsync(
        Guid orgId, Guid? branchId, DateTimeOffset horizonStart, DateTimeOffset horizonEnd,
        int horizonDays, string priorityPolicy, int defaultDurationMinutes,
        OptimizationWeights weights, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var buildWarnings = new List<string>();

        // Workcells (all in branch scope so an inactive cell toggling changes the hash).
        var wcRows = await store.GetWorkcellsAsync(orgId, branchId, ct);

        // Equipment + authoritative availability from Equipment Center facts.
        var allEquipment = await equipmentStore.ListByOrgAsync(orgId, ct);
        var equipmentRows = allEquipment
            .Where(e => e.OrgId == orgId)
            .Where(e => branchId is null || e.BranchId is null || e.BranchId == branchId)
            .OrderBy(e => e.EquipmentId).ToList();
        var equipmentIds = equipmentRows.Select(e => e.EquipmentId).ToList();
        var facts = equipmentIds.Count == 0
            ? new EquipmentCenterFacts([], [], [], [], [], [], [], [], [])
            : await equipmentCenter.LoadFactsAsync(orgId, equipmentIds, ct);
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var blocks = await store.ListUnavailabilityAsync(orgId, horizonStart, horizonEnd, ct);
        var blocksByKey = blocks.GroupBy(b => (b.ResourceKind, b.ResourceId))
            .ToDictionary(g => g.Key, g => g.ToList());
        var workcellIds = wcRows.Select(w => w.WorkcellId).ToHashSet();
        var equipment = equipmentRows.Select(e =>
        {
            var availability = EquipmentAvailabilityCalculator.Evaluate(e, facts, today, now);
            var available = availability.State == AvailabilityStates.Available;
            var blocking = availability.Reasons.FirstOrDefault(r => r.Severity == ReasonSeverity.Blocking)
                ?? availability.Reasons.FirstOrDefault();
            var code = available ? null : blocking?.Code ?? $"equipment-{availability.State.ToLowerInvariant()}";
            var detail = available ? null
                : blocking?.Message ?? $"{availability.State}: {availability.Summary}";
            if (detail is { Length: > 500 }) detail = detail[..500];
            var intervals = new List<PlanningInterval>();
            foreach (var d in facts.Downtime.Where(d => d.OrgId == orgId && d.EquipmentId == e.EquipmentId))
            {
                var end = d.EndedAtUtc ?? d.ExpectedEndAtUtc ?? horizonEnd;
                if (end > horizonStart && d.StartedAtUtc < horizonEnd)
                    intervals.Add(new PlanningInterval(d.StartedAtUtc, end > horizonEnd ? horizonEnd : end));
            }
            foreach (var b in blocksByKey.GetValueOrDefault((UnavailabilityResourceKinds.Equipment, e.EquipmentId)) ?? [])
                intervals.Add(new PlanningInterval(b.StartUtc, b.EndUtc));
            var linkedCells = facts.WorkcellLinks
                .Where(l => l.OrgId == orgId && l.EquipmentId == e.EquipmentId
                    && workcellIds.Contains(l.WorkcellId))
                .Select(l => l.WorkcellId).Distinct().OrderBy(id => id).ToList();
            return new PlanningEquipment(e.EquipmentId, e.Name, e.Category, e.BranchId, available,
                availability.State, code, detail, linkedCells,
                intervals.OrderBy(i => i.StartUtc).ThenBy(i => i.EndUtc).ToList());
        }).ToList();

        var workcells = wcRows.Select(w =>
        {
            var intervals = (blocksByKey.GetValueOrDefault((UnavailabilityResourceKinds.Workcell, w.WorkcellId)) ?? [])
                .Select(b => new PlanningInterval(b.StartUtc, b.EndUtc))
                .OrderBy(i => i.StartUtc).ThenBy(i => i.EndUtc).ToList();
            return new PlanningWorkcell(w.WorkcellId, w.Name, w.Code, w.Category, w.BranchId,
                w.IsActive, w.Capacity, w.CapacityUnit, intervals);
        })
        .OrderBy(w => w.WorkcellId).ToList();

        // Technicians come exclusively from the Module 06 authoritative providers:
        // verified/valid qualifications only, true approved unavailability (no private
        // reasons), active work-center assignments and current certifications.
        var qualificationRows = await qualificationProvider.GetTechniciansAsync(orgId, branchId, horizonStart, ct);
        var availabilityRows = await availabilityProvider.GetAvailabilityAsync(orgId, branchId, horizonStart, horizonEnd, ct);
        var availabilityByMember = availabilityRows.ToDictionary(a => a.MembershipId);
        var technicians = qualificationRows.Select(q =>
        {
            availabilityByMember.TryGetValue(q.MembershipId, out var avail);
            var intervals = (avail?.Unavailable ?? [])
                .Where(u => u.EndUtc > horizonStart && u.StartUtc < horizonEnd)
                .Select(u => new PlanningInterval(
                    u.StartUtc < horizonStart ? horizonStart : u.StartUtc,
                    u.EndUtc > horizonEnd ? horizonEnd : u.EndUtc))
                .OrderBy(i => i.StartUtc).ThenBy(i => i.EndUtc).ToList();
            var skills = q.Skills
                .OrderBy(s => s.SkillId).ThenBy(s => s.ExpiresAtUtc)
                .Select(s => new PlanningTechnicianSkill(s.SkillId, s.LevelOrdinal, s.Status,
                    s.EffectiveFromUtc, s.ExpiresAtUtc, s.Restrictions)).ToList();
            var certs = q.Certifications
                .OrderBy(c => c.CertificationTypeId).ThenBy(c => c.ExpiryDate)
                .Select(c => new PlanningTechnicianCertification(c.CertificationTypeId, c.Status,
                    c.ExpiryDate, c.Restrictions)).ToList();
            var auths = q.EquipmentAuthorizations
                .OrderBy(a => a.EquipmentId).ThenBy(a => a.Operation, StringComparer.Ordinal)
                .Select(a => new PlanningTechnicianEquipmentAuthorization(a.EquipmentId, a.Operation, a.ValidUntilUtc)).ToList();
            return new PlanningTechnician(
                q.MembershipId, q.DisplayName, q.BranchId, q.IsActive,
                skills.Select(s => s.SkillId).Distinct().OrderBy(id => id).ToList(),
                skills.Count > 0, intervals, skills, certs,
                q.WorkcellIds.OrderBy(id => id).ToList(), auths, q.OperationalStatus, q.ProfileVersionHash);
        }).OrderBy(t => t.MembershipId).ToList();

        var requirementRows = await qualificationProvider.GetRequirementsAsync(orgId, ct);
        var qualificationRequirements = requirementRows
            .OrderBy(r => r.RequirementId)
            .Select(r => new PlanningQualificationRequirement(
                r.RequirementId, r.Name, r.Mode, r.MinLevelOrdinal,
                r.Skills.OrderBy(s => s.SkillId)
                    .Select(s => new PlanningQualificationRequirementSkill(s.SkillId, Math.Max(1, s.MinLevelOrdinal),
                        (s.EquivalentSkillIds ?? []).OrderBy(id => id).ToList())).ToList(),
                r.RequiredCertificationTypeId, r.RequireCurrentCertification, r.RequireEquipmentAuthorization,
                r.RequireWorkcenterAssignment, r.OperationKey, r.OperationName, r.WorkcellId, r.EquipmentId))
            .ToList();

        // Calendars in scope (organization/branch default + scoped resource calendars).
        var calendarEntities = await store.ListCalendarsAsync(orgId, activeOnly: true, ct);
        var calIds = calendarEntities.Select(c => c.CalendarId).ToList();
        var shifts = (await store.ListCalendarShiftsAsync(orgId, calIds, ct))
            .Where(s => s.IsActive).GroupBy(s => s.CalendarId)
            .ToDictionary(g => g.Key, g => g.ToList());
        var exceptions = (await store.ListCalendarExceptionsAsync(orgId, calIds, ct))
            .GroupBy(e => e.CalendarId).ToDictionary(g => g.Key, g => g.ToList());
        var techIds = technicians.Select(t => t.MembershipId).ToHashSet();
        var eqIds = equipment.Select(e => e.EquipmentId).ToHashSet();
        var calendars = calendarEntities
            .Where(c => IsCalendarInScope(c, branchId, workcellIds, eqIds, techIds))
            .Select(c => new PlanningCalendar(
                c.CalendarId, c.BranchId, c.ScopeKind, c.ScopeId, c.TimeZoneId,
                (shifts.GetValueOrDefault(c.CalendarId) ?? [])
                    .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartMinute).ThenBy(s => s.EndMinute)
                    .Select(s => new PlanningShiftInput(s.DayOfWeek, s.StartMinute, s.EndMinute,
                        s.BreakStartMinute, s.BreakEndMinute)).ToList(),
                (exceptions.GetValueOrDefault(c.CalendarId) ?? [])
                    .OrderBy(e => e.Date)
                    .Select(e => new PlanningCalendarExceptionInput(e.Date, e.Kind,
                        e.StartMinute, e.EndMinute, e.BreakStartMinute, e.BreakEndMinute)).ToList()))
            .OrderBy(c => c.CalendarId).ToList();
        if (calendars.Count == 0)
            buildWarnings.Add("No active operating calendar is configured; the engine will use the explicit 08:00-17:00 UTC Mon-Fri fallback.");

        // Tasks + dependencies + materials + holds.
        var taskRows = await store.GetSchedulableTaskSourcesAsync(orgId, branchId, ct);
        var taskIds = taskRows.Select(t => t.TaskId).ToList();
        var depRows = await store.GetDependenciesForTasksAsync(orgId, taskIds, ct);
        var taskIdSet = taskIds.ToHashSet();
        var externalDeps = depRows.Where(d => !taskIdSet.Contains(d.DependsOnTaskId)).ToList();
        var allMaterialItemIds = taskRows.SelectMany(t => t.Materials).Select(m => m.ItemId).Distinct().ToList();
        var availability = await inventory.GetPlanningAvailabilityAsync(orgId, allMaterialItemIds, ct);
        var materials = new List<PlanningMaterialAvailability>();
        foreach (var itemId in allMaterialItemIds.OrderBy(id => id))
        {
            if (availability.TryGetValue(itemId, out var a))
                materials.Add(new PlanningMaterialAvailability(a.ItemId, a.Sku, a.Name, a.Unit,
                    a.IsActive, a.OnHand, a.Reserved, a.Available));
            else
                materials.Add(new PlanningMaterialAvailability(itemId, string.Empty,
                    $"Unknown item {itemId:N}", string.Empty, false, 0m, 0m, 0m));
        }
        var materialLookup = materials.ToDictionary(m => m.ItemId);
        var tasks = new List<PlanningTask>();
        foreach (var t in taskRows.OrderBy(r => r.TaskId))
        {
            var pd = t.PlanningDetail;
            string? blockedCode = null;
            string? blockedDetail = null;
            if (t.ActiveQualityHold)
            {
                blockedCode = "quality-hold";
                blockedDetail = "A mandatory quality hold is active on this task or its case.";
            }
            else if (t.TaskStatus == nameof(ProductionTaskStatus.Blocked))
            {
                blockedCode = "task-blocked";
                blockedDetail = string.IsNullOrWhiteSpace(t.StatusNote)
                    ? "The production task is recorded as blocked."
                    : $"The production task is recorded as blocked: {t.StatusNote}";
            }
            else
            {
                var unmet = externalDeps.FirstOrDefault(d => d.TaskId == t.TaskId
                    && d.PredecessorStatus != nameof(ProductionTaskStatus.Completed));
                if (unmet is not null)
                {
                    blockedCode = "dependency-unmet";
                    blockedDetail = $"Required predecessor '{unmet.PredecessorTitle}' ({unmet.PredecessorCaseNumber}) is {unmet.PredecessorStatus}, not Completed.";
                }
            }
            var dueDate = t.DueDate ?? t.CaseDueDate;
            var dueAt = dueDate is { } d
                ? new DateTimeOffset(d.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero)
                : (DateTimeOffset?)null;
            var mats = t.Materials.OrderBy(m => m.ItemId).Select(m =>
            {
                materialLookup.TryGetValue(m.ItemId, out var item);
                return new PlanningTaskMaterial(m.ItemId, item?.Sku ?? string.Empty,
                    item?.Name ?? $"Unknown item {m.ItemId:N}", item?.Unit ?? m.Unit,
                    m.Quantity, m.Unit, m.LotPolicy.ToString());
            }).ToList();
            tasks.Add(new PlanningTask(
                t.TaskId, t.CaseId, t.CaseNumber, t.Title, t.Kind, t.TaskStatus,
                ((ProductionTaskPriority)t.TaskPriorityRank).ToString(), t.TaskPriorityRank,
                t.CasePriorityRank, t.CreatedAtUtc, dueAt, t.AssignedMembershipId,
                t.RequiredSkillId ?? pd?.RequiredSkillId,
                pd?.RequiredWorkcellId, pd?.RequiredWorkcellCategory, pd?.RequiredEquipmentId,
                pd?.PlannedMinutes, pd?.SetupMinutes ?? 0, pd?.CleanupMinutes ?? 0,
                pd?.CanInterrupt ?? false, pd?.RequiresTechnician ?? true,
                pd?.RoutingVersionId?.ToString(), pd?.OperationKey, pd?.OperationName,
                blockedCode, blockedDetail, mats));
        }
        var dependencies = depRows
            .Where(d => taskIdSet.Contains(d.DependsOnTaskId))
            .Select(d => new PlanningDependency(d.TaskId, d.DependsOnTaskId))
            .Distinct()
            .OrderBy(d => d.TaskId).ThenBy(d => d.DependsOnTaskId).ToList();

        return new ProductionOptimizationInput(
            orgId, branchId, horizonStart, horizonEnd, horizonDays, priorityPolicy,
            defaultDurationMinutes, weights, tasks, dependencies, workcells, equipment,
            technicians, calendars, materials, buildWarnings, qualificationRequirements);
    }

    public static string ComputeHash(ProductionOptimizationInput input)
    {
        var json = JsonSerializer.Serialize(input, Json);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    }

    public static string Serialize(ProductionOptimizationInput input) =>
        JsonSerializer.Serialize(input, Json);

    public static ProductionOptimizationInput Deserialize(string json) =>
        JsonSerializer.Deserialize<ProductionOptimizationInput>(json, Json)
        ?? throw new InvalidOperationException("Optimization input snapshot is malformed.");

    private static bool IsCalendarInScope(
        ProductionCalendar c, Guid? branchId, HashSet<Guid> workcells, HashSet<Guid> equipment, HashSet<Guid> tech)
    {
        return c.ScopeKind switch
        {
            CalendarScopeKinds.Organization =>
                (c.BranchId is null || branchId is null || c.BranchId == branchId),
            CalendarScopeKinds.Workcell => c.ScopeId.HasValue && workcells.Contains(c.ScopeId.Value),
            CalendarScopeKinds.Equipment => c.ScopeId.HasValue && equipment.Contains(c.ScopeId.Value),
            CalendarScopeKinds.Membership => c.ScopeId.HasValue && tech.Contains(c.ScopeId.Value),
            _ => false
        };
    }
}


