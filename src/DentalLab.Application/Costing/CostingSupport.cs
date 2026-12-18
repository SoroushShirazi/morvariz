// Module 09: shared costing application helpers: decimal/currency validation,
// lazy organization defaults, issues, audit/outbox/notification plumbing.

using System.Text.Json;
using System.Text.RegularExpressions;
using DentalLab.Application.Audit;
using DentalLab.Application.Costing.Ports;
using DentalLab.Application.Events;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Domain.Costing;

namespace DentalLab.Application.Costing;

public sealed record CostingIntegrationEvent(
    Guid EventId,
    string EventName,
    int EventVersion,
    Guid TenantId,
    Guid CorrelationId,
    DateTimeOffset OccurredAtUtc,
    Guid? CaseId,
    string ResourceType,
    Guid? ResourceId,
    string Detail) : IIntegrationEvent;

internal static partial class CostingSupport
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CurrencyRegex();

    public static string Trim(string? value) => (value ?? string.Empty).Trim();
    public static string? BlankToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);

    public static T? Deserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;
        try { return JsonSerializer.Deserialize<T>(json, Json); }
        catch (JsonException) { return default; }
    }

    public static IReadOnlyList<string> ParseStringList(string? json) =>
        Deserialize<List<string>>(json) ?? [];

    public static string SerializeStringList(IEnumerable<string?> items) =>
        Serialize(items.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList());

    public static IReadOnlyDictionary<string, string> ParseStringMap(string? json) =>
        Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();

    public static string SerializeStringMap(IReadOnlyDictionary<string, string>? map) =>
        Serialize((map ?? new Dictionary<string, string>())
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Trim(), StringComparer.OrdinalIgnoreCase));

    public static string NormalizeCurrency(string? currency) => Trim(currency).ToUpperInvariant();
    public static bool IsValidCurrency(string? currency) => CurrencyRegex().IsMatch(NormalizeCurrency(currency));

    public static Error? ValidateCurrency(string? currency, string field = "Currency") =>
        IsValidCurrency(currency) ? null : Errors.Validation($"{field} must be a 3-letter ISO currency code.");

    public static decimal Round4(decimal value) => CostingMath.Round4(value);
    public static decimal Round6(decimal value) => CostingMath.Round6(value);
    public static decimal Round10(decimal value) => CostingMath.Round10(value);

    public static async Task AuditAsync(
        IAuditWriter audit, Guid orgId, Guid actorMembershipId, string action,
        string resourceType, Guid? resourceId, string? detail, string? reason, CancellationToken ct)
    {
        await audit.WriteAsync(orgId, "membership", actorMembershipId.ToString(), action,
            resourceType, resourceId?.ToString() ?? orgId.ToString(), "success", detail: detail, reason: reason, ct: ct);
    }

    public static async Task PublishEventAsync(
        IOutboxWriter outbox, Guid orgId, string eventName, Guid? caseId,
        string resourceType, Guid? resourceId, string detail, CancellationToken ct)
    {
        try
        {
            await outbox.EnqueueAsync(new CostingIntegrationEvent(
                Guid.NewGuid(), eventName, 1, orgId, Guid.NewGuid(), DateTimeOffset.UtcNow,
                caseId, resourceType, resourceId, detail), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Costing audit rows remain authoritative; outbox delivery is best-effort here.
        }
    }

    public static async Task<Guid?> NotifyPermissionAsync(
        NotificationService notifications, ICostingSourceReader reader, Guid orgId,
        string permission, string eventType, string resourceType, Guid? resourceId,
        Guid? caseId, Guid? actorMembershipId, string? dedupeSuffix, CancellationToken ct)
    {
        try
        {
            var recipients = await reader.ListMemberIdsByPermissionAsync(orgId, permission, ct);
            if (recipients.Count == 0) return null;
            Guid? first = null;
            foreach (var membershipId in recipients)
            {
                var userId = await reader.GetUserIdForMembershipAsync(orgId, membershipId, ct);
                if (userId is null) continue;
                first ??= userId;
                var key = $"{eventType}:{resourceType}:{resourceId?.ToString("N") ?? "none"}:{userId.Value:N}"
                    + (string.IsNullOrWhiteSpace(dedupeSuffix) ? "" : $":{dedupeSuffix}");
                await notifications.CreateAsync(orgId, userId.Value, eventType, "analytics",
                    resourceType, resourceId, caseId, actorMembershipId, ct, dedupeKey: key);
            }
            return first;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best-effort notification */
            return null;
        }
    }

    public static async Task<CostingSettings> EnsureFoundationAsync(
        ICostingStore store, IUnitOfWork uow, IClock clock, Guid orgId, Guid actorMembershipId,
        CancellationToken ct)
    {
        var settings = await store.GetSettingsAsync(orgId, ct);
        if (settings is null)
        {
            settings = new CostingSettings
            {
                OrgId = orgId, ReportingCurrency = "USD", RevenueBasis = RevenueBases.ApprovedSellingPrice,
                TargetGrossMarginPercent = 30m, LowMarginThresholdPercent = 15m,
                VarianceTolerancePercent = 5m, UpdatedByMembershipId = actorMembershipId,
                UpdatedAtUtc = clock.UtcNow
            };
            await store.AddSettingsAsync(settings, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            {
                settings = await store.GetSettingsAsync(orgId, ct) ?? settings;
            }
        }
        var categories = await store.ListCategoriesAsync(orgId, ct);
        if (categories.Count == 0)
        {
            var now = clock.UtcNow;
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            var order = 0;
            foreach (var d in CostingDefaults.Categories)
            {
                await store.AddCategoryAsync(new CostCategory
                {
                    CategoryId = Guid.NewGuid(), OrgId = orgId, Code = d.Code, Name = d.Name,
                    Description = d.Description, Classification = d.Classification, Kind = d.Kind,
                    CostBehavior = d.Behavior, DefaultAllocationMethod = d.AllocationMethod,
                    IsActive = true, IsSystemDefault = true, EffectiveFrom = today,
                    SortOrder = order++, CreatedByMembershipId = actorMembershipId,
                    CreatedAtUtc = now, UpdatedAtUtc = now
                }, ct);
            }
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException) { }
        }
        return settings;
    }

    public static async Task<(CostDataIssue Issue, bool Created)> RecordIssueAsync(
        ICostingStore store, IUnitOfWork uow, IClock clock, Guid orgId, Guid? caseId,
        string sourceModule, string sourceRecordType, Guid? sourceRecordId, string category,
        string description, string snapshotJson, CancellationToken ct)
    {
        var existing = await store.FindOpenDataIssueAsync(
            orgId, caseId, sourceModule, sourceRecordType, sourceRecordId, category, ct);
        if (existing is not null)
        {
            existing.Description = description.Length > 1000 ? description[..1000] : description;
            existing.SnapshotJson = snapshotJson;
            await store.UpdateDataIssueAsync(existing, ct);
            return (existing, false);
        }
        var row = new CostDataIssue
        {
            IssueId = Guid.NewGuid(), OrgId = orgId, CaseId = caseId, SourceModule = sourceModule,
            SourceRecordType = sourceRecordType, SourceRecordId = sourceRecordId, Category = category,
            Description = description.Length > 1000 ? description[..1000] : description,
            Status = CostIssueStatuses.Open, DetectedAtUtc = clock.UtcNow, SnapshotJson = snapshotJson
        };
        await store.AddDataIssueAsync(row, ct);
        return (row, true);
    }

    public static async Task<int> ResolveIssuesAsync(
        ICostingStore store, Guid orgId, Guid? caseId, string sourceModule,
        string sourceRecordType, Guid? sourceRecordId, CancellationToken ct)
    {
        var open = await store.ListDataIssuesAsync(orgId, CostIssueStatuses.Open, caseId, ct);
        var resolved = 0;
        foreach (var issue in open.Where(i => i.SourceModule == sourceModule
                     && i.SourceRecordType == sourceRecordType
                     && (sourceRecordId == null || i.SourceRecordId == sourceRecordId)))
        {
            issue.Status = CostIssueStatuses.Resolved;
            issue.ResolvedAtUtc = DateTimeOffset.UtcNow;
            await store.UpdateDataIssueAsync(issue, ct);
            resolved++;
        }
        return resolved;
    }

    public static string? FindCategoryCode(IEnumerable<CostCategory> categories, string code) =>
        categories.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase) && c.IsActive)?.Code;
}

public static class CostingJobTypes
{
    public const string MaintenanceScan = "costing.maintenance-scan";
}

public sealed record CostingDefaultCategory(
    string Code, string Name, string? Description, string Kind, string Classification,
    string Behavior, string AllocationMethod);

public static class CostingDefaults
{
    public static readonly IReadOnlyList<CostingDefaultCategory> Categories =
    [
        new("MATERIAL-GENERAL", "General material", "Direct dental material cost.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-ZIRCONIA", "Zirconia material", "Zirconia blocks / discs.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-LITHIUM", "Lithium disilicate material", "Lithium disilicate ceramic.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-PMMA", "PMMA material", "Milled PMMA material.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-RESIN", "Dental resin", "Printable dental resin.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-METAL", "Metal alloy", "Metal alloy material.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-ACRYLIC", "Acrylic material", "Acrylic denture material.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-CERAMIC", "Ceramic material", "Ceramic layering / staining material.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-IMPLANT", "Implant components", "Implant components and connections.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-ABUTMENT", "Abutments", "Abutment components.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-TITANIUM", "Titanium bases", "Titanium base components.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("MAT-WAX", "Wax material", "Milling or modelling wax.", CostCategoryKinds.Material, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("CONSUMABLES", "Production consumables", "Burs, tools, polishing, abrasives and protective consumables.", CostCategoryKinds.Consumables, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-GENERAL", "General direct labor", "Direct production labor.", CostCategoryKinds.DirectLabor, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-CAD", "CAD design labor", "CAD design labor.", CostCategoryKinds.DirectLabor, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-CAM", "CAM preparation labor", "CAM preparation labor.", CostCategoryKinds.DirectLabor, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-MILLING", "Milling labor", "Milling setup and operation labor.", CostCategoryKinds.DirectLabor, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-CERAMIC", "Ceramic labor", "Ceramic layering and finishing labor.", CostCategoryKinds.DirectLabor, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-FINISHING", "Finishing labor", "Finishing and polishing labor.", CostCategoryKinds.DirectLabor, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-INSPECTION", "Inspection labor", "Quality inspection labor.", CostCategoryKinds.DirectLabor, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-REWORK", "Rework labor", "Additional labor for rework.", CostCategoryKinds.Rework, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("LABOR-PACKAGING", "Packaging labor", "Packaging and dispatch preparation labor.", CostCategoryKinds.DirectLabor, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("EQUIPMENT-GENERAL", "General equipment usage", "Production equipment usage.", CostCategoryKinds.EquipmentUsage, CostClassifications.Direct, CostBehaviors.SemiVariable, CostAllocationMethods.Direct),
        new("EQUIP-MILLING", "Milling machine usage", "Milling equipment usage.", CostCategoryKinds.EquipmentUsage, CostClassifications.Direct, CostBehaviors.SemiVariable, CostAllocationMethods.Direct),
        new("EQUIP-PRINTER", "3D printer usage", "3D printing equipment usage.", CostCategoryKinds.EquipmentUsage, CostClassifications.Direct, CostBehaviors.SemiVariable, CostAllocationMethods.Direct),
        new("EQUIP-FURNACE", "Sintering furnace usage", "Sintering furnace usage.", CostCategoryKinds.EquipmentUsage, CostClassifications.Direct, CostBehaviors.SemiVariable, CostAllocationMethods.Direct),
        new("EQUIP-SCANNER", "Scanner usage", "Scanner usage.", CostCategoryKinds.EquipmentUsage, CostClassifications.Direct, CostBehaviors.SemiVariable, CostAllocationMethods.Direct),
        new("EXTERNAL-SERVICE", "External service", "Outsourced production or technical service.", CostCategoryKinds.ExternalServices, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("REWORK-MATERIAL", "Rework material", "Additional material consumed by rework.", CostCategoryKinds.Rework, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("REWORK-EQUIPMENT", "Rework equipment", "Additional equipment usage for rework.", CostCategoryKinds.Rework, CostClassifications.Direct, CostBehaviors.SemiVariable, CostAllocationMethods.Direct),
        new("SCRAP-MATERIAL", "Scrap and wastage", "Wasted or scrapped material.", CostCategoryKinds.Scrap, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("PACKAGING", "Packaging material", "Packaging materials and protective handling.", CostCategoryKinds.PackagingDelivery, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("DELIVERY", "Delivery and shipping", "Courier, shipping and special handling charges.", CostCategoryKinds.PackagingDelivery, CostClassifications.Direct, CostBehaviors.Variable, CostAllocationMethods.Direct),
        new("OVERHEAD-GENERAL", "General overhead", "General allocated laboratory overhead.", CostCategoryKinds.Overhead, CostClassifications.Indirect, CostBehaviors.Fixed, CostAllocationMethods.LaborHours),
        new("OVERHEAD-FACILITY", "Facility overhead", "Facility-related allocated overhead.", CostCategoryKinds.Overhead, CostClassifications.Indirect, CostBehaviors.Fixed, CostAllocationMethods.MachineHours),
        new("OVERHEAD-ADMIN", "Administrative production support", "Administrative support allocated to production.", CostCategoryKinds.Overhead, CostClassifications.Indirect, CostBehaviors.Fixed, CostAllocationMethods.DirectCost)
    ];

    public static readonly IReadOnlyDictionary<string, string> DefaultMaterialCategoryRules =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Consumable"] = "CONSUMABLES",
            ["Bur"] = "CONSUMABLES",
            ["Tool"] = "CONSUMABLES",
            ["Abrasive"] = "CONSUMABLES",
            ["Polishing"] = "CONSUMABLES",
            ["Packaging"] = "PACKAGING",
            ["Material"] = "MATERIAL-GENERAL"
        };
}
