// Module 09: auditable cost ledger, manual/source entries, reversals, cost
// adjustments and idempotent source integration from owning modules (inventory
// consumption, approved labor/equipment facts). Amounts on original entries are
// never edited; corrections are reversal/adjustment entries.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Costing.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Domain.Costing;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Costing;

public sealed class CostLedgerService(
    ICostingStore store,
    ICostingSourceReader reader,
    IOrganizationStore orgs,
    CostingCatalogService catalog,
    CostEntryWriter writer,
    CostFinalizationService finalizations,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static Error? EnsureOrgActive(Organization? org) =>
        org is null ? Errors.NotFound("organization", "current")
        : org.Status != OrgStatus.Active ? Errors.Forbidden("This organization is suspended; costing writes are blocked.")
        : null;

    internal sealed record Foundation(CostingSettings Settings, IReadOnlyList<CostCategory> Categories, CostPolicy ActivePolicy);

    private async Task<Result<Foundation>> LoadFoundationAsync(Guid orgId, Guid actorMembershipId, CancellationToken ct)
    {
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, orgId, actorMembershipId, ct);
        var categories = await store.ListCategoriesAsync(orgId, ct);
        var policy = await catalog.EnsurePublishedPolicyAsync(orgId, actorMembershipId, ct);
        return Result<Foundation>.Ok(new Foundation(settings, categories, policy));
    }

    private async Task<Result<CostingCaseFact>> LoadCaseAsync(MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        var fact = await reader.GetCaseAsync(ctx.OrgId, caseId, ct);
        if (fact is null) return Result<CostingCaseFact>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId)
            return Result<CostingCaseFact>.Fail(Errors.Forbidden());
        return Result<CostingCaseFact>.Ok(fact);
    }

    private Error? BranchDenial(MembershipContext ctx, CostEntry entry, CostingCaseFact? fact = null)
    {
        if (ctx.BranchId.HasValue && entry.BranchId.HasValue && ctx.BranchId != entry.BranchId) return Errors.Forbidden();
        if (ctx.BranchId.HasValue && fact?.BranchId is { } branch && ctx.BranchId != branch) return Errors.Forbidden();
        return null;
    }

    public async Task<IReadOnlyList<CostEntryView>> BuildEntryViewsAsync(
        Guid orgId, IReadOnlyList<CostEntry> entries, CancellationToken ct = default)
    {
        if (entries.Count == 0) return [];
        var categories = await store.ListCategoriesAsync(orgId, ct);
        var categoryNames = categories.ToDictionary(c => c.CategoryId, c => c.Name);
        var memberIds = entries.Where(e => e.RecordedByMembershipId.HasValue).Select(e => e.RecordedByMembershipId!.Value).Distinct().ToList();
        var names = await reader.GetMemberNamesAsync(orgId, memberIds, ct);
        var caseIds = entries.Where(e => e.CaseId.HasValue).Select(e => e.CaseId!.Value).Distinct().ToList();
        var caseNumbers = await reader.GetCaseNumbersAsync(orgId, caseIds, ct);
        var equipmentIds = entries.Where(e => e.EquipmentId.HasValue).Select(e => e.EquipmentId!.Value).Distinct().ToList();
        var equipmentNames = await reader.GetEquipmentNamesAsync(orgId, equipmentIds, ct);
        return entries.Select(e => new CostEntryView(
            e.EntryId, e.BranchId, e.CaseId, e.CaseId.HasValue && caseNumbers.TryGetValue(e.CaseId.Value, out var cn) ? cn : null,
            e.CaseLineId, e.ProductionTaskId, e.ProductionOperationId, e.WorkcenterId,
            e.EquipmentId, e.EquipmentId.HasValue && equipmentNames.TryGetValue(e.EquipmentId.Value, out var en) ? en : null,
            e.TechnicianMembershipId, e.CostCategoryId, e.CategoryCode,
            categoryNames.TryGetValue(e.CostCategoryId, out var catName) ? catName : e.CategoryCode,
            e.Classification, e.CostKind, e.SourceModule, e.SourceRecordType, e.SourceRecordId,
            e.SourceReference, e.IdempotencyKey, e.Description, e.Quantity, e.Unit, e.UnitRate,
            e.OriginalAmount, e.OriginalCurrency, e.ExchangeRate, e.ExchangeRateId, e.ExchangeRateDate,
            e.ConvertedAmount, e.ReportingCurrency, e.RateId, e.RateVersion, e.CostPolicyId,
            e.CostPolicyVersion, e.EntryState, e.IsAllocation, e.IsAdjustment, e.IsRework, e.IsManual,
            e.ReversalOfEntryId, e.ReversedByEntryId, e.RelatedNonconformanceId, e.RelatedCapaActionId,
            e.RelatedInspectionId, e.EffectiveDate, e.RecordedAtUtc, e.RecordedByMembershipId,
            e.RecordedByMembershipId is { } mid && names.TryGetValue(mid, out var mn) ? mn : null,
            e.CalculationSnapshotJson, e.Notes, RowVersionCodec.ToToken(e.RowVersion))).ToList();
    }

    public async Task<Result<CostEntryView>> GetEntryAsync(MembershipContext ctx, Guid entryId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<CostEntryView>.Fail(Errors.Forbidden());
        var entry = await store.GetCostEntryAsync(ctx.OrgId, entryId, ct);
        if (entry is null) return Result<CostEntryView>.Fail(Errors.NotFound("cost-entry", entryId.ToString()));
        if (ctx.BranchId.HasValue && entry.BranchId.HasValue && ctx.BranchId != entry.BranchId)
            return Result<CostEntryView>.Fail(Errors.Forbidden());
        var views = await BuildEntryViewsAsync(ctx.OrgId, [entry], ct);
        return Result<CostEntryView>.Ok(views[0]);
    }

    public async Task<Result<IReadOnlyList<CostEntryHistoryView>>> ListEntryHistoryAsync(
        MembershipContext ctx, Guid entryId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<IReadOnlyList<CostEntryHistoryView>>.Fail(Errors.Forbidden());
        var entry = await store.GetCostEntryAsync(ctx.OrgId, entryId, ct);
        if (entry is null) return Result<IReadOnlyList<CostEntryHistoryView>>.Fail(Errors.NotFound("cost-entry", entryId.ToString()));
        if (ctx.BranchId.HasValue && entry.BranchId.HasValue && ctx.BranchId != entry.BranchId)
            return Result<IReadOnlyList<CostEntryHistoryView>>.Fail(Errors.Forbidden());
        var rows = await store.ListEntryHistoryAsync(ctx.OrgId, entryId, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, rows.Where(r => r.ActorMembershipId.HasValue).Select(r => r.ActorMembershipId!.Value).ToList(), ct);
        return Result<IReadOnlyList<CostEntryHistoryView>>.Ok(rows.OrderBy(r => r.OccurredAtUtc)
            .Select(r => new CostEntryHistoryView(r.HistoryId, r.EntryId, r.Action, r.ActorMembershipId,
                r.ActorMembershipId is { } a && names.TryGetValue(a, out var n) ? n : null,
                r.OccurredAtUtc, r.Reason, r.DetailsJson)).ToList());
    }

    public async Task<Result<CostEntryPageView>> ListEntriesAsync(
        MembershipContext ctx, Guid? caseId, string? query, string? categoryCode, string? sourceModule,
        string? entryState, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<CostEntryPageView>.Fail(Errors.Forbidden());
        if (caseId.HasValue)
        {
            var loaded = await LoadCaseAsync(ctx, caseId.Value, ct);
            if (loaded.IsFailure) return Result<CostEntryPageView>.Fail(loaded.Error);
        }
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 200 ? 25 : pageSize;
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var rows = await store.ListCostEntriesAsync(ctx.OrgId, caseId, ct);
        if (ctx.BranchId.HasValue)
            rows = rows.Where(e => !e.BranchId.HasValue || e.BranchId == ctx.BranchId).ToList();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            rows = rows.Where(e => e.Description.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || e.SourceReference.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || e.CategoryCode.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || e.EntryId.ToString().Contains(needle, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (!string.IsNullOrWhiteSpace(categoryCode))
            rows = rows.Where(e => string.Equals(e.CategoryCode, categoryCode.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(sourceModule))
            rows = rows.Where(e => string.Equals(e.SourceModule, sourceModule.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(entryState))
            rows = rows.Where(e => string.Equals(e.EntryState, entryState.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (fromDate.HasValue) rows = rows.Where(e => e.EffectiveDate >= fromDate.Value).ToList();
        if (toDate.HasValue) rows = rows.Where(e => e.EffectiveDate <= toDate.Value).ToList();
        var total = rows.Count;
        var pageRows = rows.OrderByDescending(e => e.RecordedAtUtc).ThenBy(e => e.EntryId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var views = await BuildEntryViewsAsync(ctx.OrgId, pageRows, ct);
        return Result<CostEntryPageView>.Ok(new CostEntryPageView(views, total, page, pageSize, settings.ReportingCurrency, clock.UtcNow));
    }

    private async Task<Error?> ValidateManualSourceAsync(
        MembershipContext ctx, CreateManualCostEntryRequest input, CostingCaseFact? caseFact, CancellationToken ct)
    {
        var sourceModule = input.SourceModule?.Trim() ?? string.Empty;
        if (!CostSourceModules.ManualAllowed.Contains(sourceModule, StringComparer.OrdinalIgnoreCase))
            return Errors.Validation("Manual cost entry source module must be External, Packaging, Dispatch, Quality, Capa or Manual.");
        var sourceType = CostingSupport.Trim(input.SourceRecordType);
        if (sourceType.Length is < 2 or > 80) return Errors.Validation("Source record type must be 2-80 characters.");
        var reference = CostingSupport.Trim(input.SourceReference);
        if (reference.Length is < 3 or > 300) return Errors.Validation("Source reference must be 3-300 characters.");
        if (string.Equals(sourceModule, CostSourceModules.Dispatch, StringComparison.OrdinalIgnoreCase))
        {
            if (input.SourceRecordId is null) return Errors.Validation("Dispatch cost requires a shipment id in sourceRecordId.");
            var shipment = await reader.GetShipmentAsync(ctx.OrgId, input.SourceRecordId.Value, ct);
            if (shipment is null) return Errors.Validation("Shipment does not exist in this organization.");
            if (input.CaseId is null || shipment.CaseId != input.CaseId.Value)
                return Errors.Validation("Dispatch cost case must match the shipment's case.");
        }
        if (input.RelatedNonconformanceId is { } ncrId)
        {
            var ncr = await reader.GetNonconformanceAsync(ctx.OrgId, ncrId, ct);
            if (ncr is null) return Errors.Validation("Related nonconformance does not exist in this organization.");
            if (input.CaseId is null || ncr.CaseId != input.CaseId.Value)
                return Errors.Validation("Related nonconformance must belong to the cost entry's case.");
        }
        if (input.RelatedCapaActionId is { } actionId)
        {
            var action = await reader.GetCapaActionAsync(ctx.OrgId, actionId, ct);
            if (action is null) return Errors.Validation("Related CAPA action does not exist in this organization.");
            if (input.CaseId is not null && action.CaseId.HasValue && action.CaseId != input.CaseId)
                return Errors.Validation("Related CAPA action belongs to a different case.");
        }
        if (string.Equals(sourceModule, CostSourceModules.Quality, StringComparison.OrdinalIgnoreCase)
            && input.RelatedNonconformanceId is null && input.SourceRecordId is { } qualitySourceId)
        {
            var ncr = await reader.GetNonconformanceAsync(ctx.OrgId, qualitySourceId, ct);
            if (ncr is null) return Errors.Validation("Quality cost source record must reference an existing nonconformance.");
            if (input.CaseId is null || ncr.CaseId != input.CaseId.Value)
                return Errors.Validation("Quality cost source nonconformance must belong to the cost entry's case.");
        }
        if (string.Equals(sourceModule, CostSourceModules.Capa, StringComparison.OrdinalIgnoreCase)
            && input.RelatedCapaActionId is null && input.SourceRecordId is { } capaSourceId
            && await reader.GetCapaActionAsync(ctx.OrgId, capaSourceId, ct) is null)
            return Errors.Validation("CAPA cost source record must reference an existing CAPA action.");
        if (input.ProductionTaskId is { } taskId)
        {
            if (caseFact is null) return Errors.Validation("Task cost requires a case.");
            var task = await reader.GetTaskAsync(ctx.OrgId, taskId, ct);
            if (task is null || task.CaseId != caseFact.CaseId) return Errors.Validation("Production task must belong to the case.");
        }
        if (input.ProductionOperationId is { } opId)
        {
            if (caseFact is null) return Errors.Validation("Operation cost requires a case.");
            var op = await reader.GetOperationAsync(ctx.OrgId, opId, ct);
            if (op is null || op.CaseId != caseFact.CaseId) return Errors.Validation("Production operation must belong to the case.");
        }
        if (input.EquipmentId is { } equipmentId && await reader.GetEquipmentAsync(ctx.OrgId, equipmentId, ct) is null)
            return Errors.Validation("Equipment does not exist in this organization.");
        if (input.WorkcenterId is { } wcId && await reader.GetWorkcenterAsync(ctx.OrgId, wcId, ct) is null)
            return Errors.Validation("Workcenter does not exist in this organization.");
        if (input.TechnicianMembershipId is { } techId && !await reader.IsActiveMemberAsync(ctx.OrgId, techId, ct))
            return Errors.Validation("Technician must be an active member of this organization.");
        if (input.CaseId is null && !string.Equals(sourceModule, CostSourceModules.Capa, StringComparison.OrdinalIgnoreCase))
            return Errors.Validation("A job cost entry requires a case; only CAPA organizational improvement costs may omit the case.");
        return null;
    }

    public async Task<Result<CostEntryView>> CreateManualEntryAsync(
        MembershipContext ctx, CreateManualCostEntryRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.entries.manual")) return Result<CostEntryView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEntryView>.Fail(active);
        var foundation = await LoadFoundationAsync(ctx.OrgId, ctx.MembershipId, ct);
        if (foundation.IsFailure) return Result<CostEntryView>.Fail(foundation.Error);
        var settings = foundation.Value.Settings;
        if (!settings.CostingEnabled) return Result<CostEntryView>.Fail(Errors.Conflict("Job costing is disabled for this organization."));
        CostingCaseFact? caseFact = null;
        if (input.CaseId.HasValue)
        {
            var loaded = await LoadCaseAsync(ctx, input.CaseId.Value, ct);
            if (loaded.IsFailure) return Result<CostEntryView>.Fail(loaded.Error);
            caseFact = loaded.Value;
            var activeFin = await store.GetActiveFinalizationAsync(ctx.OrgId, caseFact.CaseId, ct);
            if (activeFin is { Status: FinalizationStatuses.Finalized })
                return Result<CostEntryView>.Fail(Errors.Conflict("This job has a finalized cost snapshot; use the cost adjustment workflow instead of adding a manual cost entry."));
        }
        var category = foundation.Value.Categories.FirstOrDefault(c => c.IsActive
            && string.Equals(c.Code, CostingSupport.Trim(input.CostCategoryCode), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<CostEntryView>.Fail(Errors.Validation("Cost category is not active in this organization."));
        var description = CostingSupport.Trim(input.Description);
        if (description.Length is < 2 or > 500) return Result<CostEntryView>.Fail(Errors.Validation("Description must be 2-500 characters."));
        if (input.Quantity <= 0m || input.Quantity > 1_000_000m || ((decimal.GetBits(input.Quantity)[3] >> 16 & 0xFF) > 6))
            return Result<CostEntryView>.Fail(Errors.Validation("Quantity must be positive, within range and at most 6 decimals."));
        if (input.Amount <= 0m || input.Amount > 999_999_999m || ((decimal.GetBits(input.Amount)[3] >> 16 & 0xFF) > 4))
            return Result<CostEntryView>.Fail(Errors.Validation("Amount must be positive, within range and at most 4 decimals."));
        var unit = CostingSupport.Trim(input.Unit);
        if (unit.Length is < 1 or > 16) return Result<CostEntryView>.Fail(Errors.Validation("Unit is required (1-16 characters)."));
        if (!CostingSupport.IsValidCurrency(input.Currency)) return Result<CostEntryView>.Fail(Errors.Validation("Currency must be a 3-letter ISO code."));
        if (input.Notes is { Length: > 1000 }) return Result<CostEntryView>.Fail(Errors.Validation("Notes are limited to 1000 characters."));
        var effectiveDate = input.EffectiveDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (effectiveDate > DateOnly.FromDateTime(clock.UtcNow.UtcDateTime).AddDays(365))
            return Result<CostEntryView>.Fail(Errors.Validation("Effective date cannot be more than one year in the future."));
        var sourceError = await ValidateManualSourceAsync(ctx, input, caseFact, ct);
        if (sourceError is not null) return Result<CostEntryView>.Fail(sourceError);
        var opKey = CostingSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 120 }) return Result<CostEntryView>.Fail(Errors.Validation("Idempotency key is limited to 120 characters."));
        var seedKey = opKey is not null
            ? $"manual:{input.SourceModule!.Trim().ToLowerInvariant()}:{opKey}"
            : $"manual:{input.SourceModule!.Trim().ToLowerInvariant()}:{input.SourceRecordId?.ToString("N") ?? input.SourceReference!.Trim()}:{Guid.NewGuid():N}";
        var seed = new CostEntry
        {
            EntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = caseFact?.BranchId, CaseId = input.CaseId,
            ProductionTaskId = input.ProductionTaskId, ProductionOperationId = input.ProductionOperationId,
            WorkcenterId = input.WorkcenterId, EquipmentId = input.EquipmentId,
            TechnicianMembershipId = input.TechnicianMembershipId, CategoryCode = category.Code,
            CostCategoryId = category.CategoryId, SourceModule = CostSourceModules.All.First(m => string.Equals(m, input.SourceModule.Trim(), StringComparison.OrdinalIgnoreCase)),
            SourceRecordType = input.SourceRecordType.Trim(), SourceRecordId = input.SourceRecordId,
            SourceReference = input.SourceReference.Trim(), IdempotencyKey = seedKey,
            Description = description, Quantity = input.Quantity, Unit = unit,
            UnitRate = CostingSupport.Round6(input.Amount / input.Quantity), OriginalAmount = input.Amount,
            OriginalCurrency = input.Currency, IsManual = true, IsRework = category.Kind is CostCategoryKinds.Rework or CostCategoryKinds.Scrap,
            RelatedNonconformanceId = input.RelatedNonconformanceId, RelatedCapaActionId = input.RelatedCapaActionId,
            RelatedInspectionId = input.RelatedInspectionId, EffectiveDate = effectiveDate, Notes = CostingSupport.BlankToNull(input.Notes),
            CostPolicyId = foundation.Value.ActivePolicy.PolicyId, CostPolicyVersion = foundation.Value.ActivePolicy.Version
        };
        var created = await writer.CreateAsync(ctx.OrgId, ctx.MembershipId, seed, settings, foundation.Value.Categories, false, ct);
        if (created.IsFailure) return Result<CostEntryView>.Fail(created.Error);
        if (created.Value.Replayed)
        {
            if (opKey is not null) return await GetEntryAsync(ctx, created.Value.Entry.EntryId, ct);
            return Result<CostEntryView>.Fail(Errors.Conflict("Duplicate source entry detected."));
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEntryView>.Fail(Errors.Conflict("Cost entry changed concurrently; retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.entry.created", "cost-entry", seed.EntryId,
            $"{seed.SourceModule};{seed.CategoryCode};{seed.OriginalAmount} {seed.OriginalCurrency};state={seed.EntryState}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.entry.created", seed.CaseId, "cost-entry", seed.EntryId, "manual-provisional", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.entries.approve",
            NotificationEvents.CostingEntryCreated, "cost-entry", seed.EntryId, seed.CaseId, ctx.MembershipId, null, ct);
        return await GetEntryAsync(ctx, seed.EntryId, ct);
    }

    public async Task<Result<CostEntryView>> ConvertEntryAsync(
        MembershipContext ctx, Guid entryId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.entries.approve")) return Result<CostEntryView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEntryView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var entry = await store.GetCostEntryAsync(ctx.OrgId, entryId, ct);
        if (entry is null) return Result<CostEntryView>.Fail(Errors.NotFound("cost-entry", entryId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, entry.RowVersion))
            return Result<CostEntryView>.Fail(Errors.Conflict("Cost entry changed concurrently; refresh and retry."));
        if (entry.ReversalOfEntryId is not null || entry.EntryState is CostEntryStates.Reversed or CostEntryStates.Finalized)
            return Result<CostEntryView>.Fail(Errors.Conflict($"Entry in state {entry.EntryState} cannot be converted."));
        if (entry.ConvertedAmount.HasValue)
            return await GetEntryAsync(ctx, entryId, ct);
        var fx = await store.FindEffectiveExchangeRateAsync(ctx.OrgId, entry.OriginalCurrency, settings.ReportingCurrency, entry.EffectiveDate, ct);
        if (fx is null)
            return Result<CostEntryView>.Fail(Errors.Conflict($"No approved exchange rate from {entry.OriginalCurrency} to {settings.ReportingCurrency} effective on or before {entry.EffectiveDate:yyyy-MM-dd}."));
        entry.ExchangeRateId = fx.ExchangeRateId; entry.ExchangeRate = fx.Rate; entry.ExchangeRateDate = fx.EffectiveDate;
        entry.ConvertedAmount = CostingSupport.Round4(entry.OriginalAmount * fx.Rate);
        entry.ReportingCurrency = settings.ReportingCurrency;
        entry.EntryState = CostEntryStates.Verified;
        entry.CalculationSnapshotJson = CostingSupport.Serialize(new
        {
            conversion = new { from = entry.OriginalCurrency, to = settings.ReportingCurrency, rate = fx.Rate, rateId = fx.ExchangeRateId, effectiveDate = fx.EffectiveDate, convertedAmount = entry.ConvertedAmount },
            original = new { amount = entry.OriginalAmount, currency = entry.OriginalCurrency },
            rounded = "AwayFromZero4", convertedAtUtc = clock.UtcNow
        });
        await store.UpdateCostEntryAsync(entry, ct);
        await store.AddEntryHistoryAsync(new CostEntryHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, EntryId = entry.EntryId, Action = "Converted",
            ActorMembershipId = ctx.MembershipId, OccurredAtUtc = clock.UtcNow, Reason = "Applied approved historical exchange rate",
            DetailsJson = CostingSupport.Serialize(new { rateId = fx.ExchangeRateId, rate = fx.Rate, converted = entry.ConvertedAmount, reportingCurrency = settings.ReportingCurrency })
        }, ct);
        await CostingSupport.ResolveIssuesAsync(store, ctx.OrgId, entry.CaseId, entry.SourceModule, entry.SourceRecordType, entry.SourceRecordId, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEntryView>.Fail(Errors.Conflict("Cost entry changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.entry.converted", "cost-entry", entry.EntryId,
            $"{entry.OriginalAmount} {entry.OriginalCurrency} -> {entry.ConvertedAmount} {settings.ReportingCurrency} at {fx.Rate}", null, ct);
        return await GetEntryAsync(ctx, entryId, ct);
    }

    public async Task<Result<CostEntryView>> VerifyEntryAsync(
        MembershipContext ctx, Guid entryId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.entries.approve")) return Result<CostEntryView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEntryView>.Fail(active);
        var entry = await store.GetCostEntryAsync(ctx.OrgId, entryId, ct);
        if (entry is null) return Result<CostEntryView>.Fail(Errors.NotFound("cost-entry", entryId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, entry.RowVersion))
            return Result<CostEntryView>.Fail(Errors.Conflict("Cost entry changed concurrently; refresh and retry."));
        if (entry.EntryState == CostEntryStates.Verified) return await GetEntryAsync(ctx, entryId, ct);
        if (entry.EntryState != CostEntryStates.Provisional)
            return Result<CostEntryView>.Fail(Errors.Conflict($"Only Provisional entries can be verified (current: {entry.EntryState})."));
        if (entry.IsManual && entry.RecordedByMembershipId == ctx.MembershipId)
            return Result<CostEntryView>.Fail(Errors.Forbidden("Manual cost entry verification requires a different member than the recorder."));
        if (!entry.ConvertedAmount.HasValue)
            return Result<CostEntryView>.Fail(Errors.Conflict("Entry lacks reporting-currency conversion; record/convert the exchange rate first."));
        entry.EntryState = CostEntryStates.Verified;
        await store.UpdateCostEntryAsync(entry, ct);
        await store.AddEntryHistoryAsync(new CostEntryHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, EntryId = entry.EntryId, Action = "Verified",
            ActorMembershipId = ctx.MembershipId, OccurredAtUtc = clock.UtcNow, Reason = "Verified for job costing"
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEntryView>.Fail(Errors.Conflict("Cost entry changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.entry.verified", "cost-entry", entry.EntryId,
            $"{entry.EntryState};converted={entry.ConvertedAmount};{entry.ReportingCurrency}", null, ct);
        return await GetEntryAsync(ctx, entryId, ct);
    }

    public async Task<Result<CostEntryView>> ReverseEntryAsync(
        MembershipContext ctx, Guid entryId, ReverseCostEntryRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.entries.adjust")) return Result<CostEntryView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEntryView>.Fail(active);
        var reason = CostingSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<CostEntryView>.Fail(Errors.Validation("Reversal reason must be 3-1000 characters."));
        var entry = await store.GetCostEntryAsync(ctx.OrgId, entryId, ct);
        if (entry is null) return Result<CostEntryView>.Fail(Errors.NotFound("cost-entry", entryId.ToString()));
        if (ctx.BranchId.HasValue && entry.BranchId.HasValue && ctx.BranchId != entry.BranchId)
            return Result<CostEntryView>.Fail(Errors.Forbidden());
        if (entry.ReversalOfEntryId is not null)
            return Result<CostEntryView>.Fail(Errors.Conflict("A reversal entry cannot itself be reversed."));
        if (entry.EntryState == CostEntryStates.Reversed)
            return Result<CostEntryView>.Fail(Errors.Conflict("Cost entry is already reversed."));
        if (entry.EntryState == CostEntryStates.Finalized)
            return Result<CostEntryView>.Fail(Errors.Conflict("Finalized cost entries are immutable; use the cost adjustment workflow."));
        if (entry.CaseId is { } caseId)
        {
            var activeFinalization = await store.GetActiveFinalizationAsync(ctx.OrgId, caseId, ct);
            if (activeFinalization is { Status: FinalizationStatuses.Finalized })
                return Result<CostEntryView>.Fail(Errors.Conflict("This job has a finalized cost snapshot; use the cost adjustment workflow to preserve the original finalization."));
        }
        var key = CostingSupport.BlankToNull(input.OpKey);
        if (key is not null && key.Length > 120) return Result<CostEntryView>.Fail(Errors.Validation("Idempotency key is limited to 120 characters."));
        var idempotency = $"reversal:{entry.EntryId:N}" + (key is null ? "" : $":{key}");
        var existing = await store.FindCostEntryByIdempotencyKeyAsync(ctx.OrgId, idempotency, ct);
        if (existing is not null) return await GetEntryAsync(ctx, existing.EntryId, ct);
        var now = clock.UtcNow;
        var reversal = new CostEntry
        {
            EntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = entry.BranchId, CaseId = entry.CaseId,
            CaseLineId = entry.CaseLineId, ProductionTaskId = entry.ProductionTaskId,
            ProductionOperationId = entry.ProductionOperationId, WorkcenterId = entry.WorkcenterId,
            EquipmentId = entry.EquipmentId, TechnicianMembershipId = entry.TechnicianMembershipId,
            CostCategoryId = entry.CostCategoryId, CategoryCode = entry.CategoryCode,
            Classification = entry.Classification, CostKind = entry.CostKind, SourceModule = entry.SourceModule,
            SourceRecordType = "Reversal", SourceRecordId = entry.EntryId,
            SourceReference = $"REV:{entry.EntryId:N}", IdempotencyKey = idempotency,
            Description = $"Reversal: {entry.Description}", Quantity = entry.Quantity, Unit = entry.Unit,
            UnitRate = entry.UnitRate, OriginalAmount = -entry.OriginalAmount,
            OriginalCurrency = entry.OriginalCurrency, ExchangeRate = entry.ExchangeRate,
            ExchangeRateId = entry.ExchangeRateId, ExchangeRateDate = entry.ExchangeRateDate,
            ConvertedAmount = entry.ConvertedAmount.HasValue ? -entry.ConvertedAmount.Value : null,
            ReportingCurrency = entry.ReportingCurrency, RateId = entry.RateId, RateVersion = entry.RateVersion,
            CostPolicyId = entry.CostPolicyId, CostPolicyVersion = entry.CostPolicyVersion,
            EntryState = entry.ConvertedAmount.HasValue ? CostEntryStates.Verified : CostEntryStates.Provisional,
            IsAllocation = entry.IsAllocation, IsAdjustment = false, IsRework = entry.IsRework, IsManual = false,
            ReversalOfEntryId = entry.EntryId, RelatedNonconformanceId = entry.RelatedNonconformanceId,
            RelatedCapaActionId = entry.RelatedCapaActionId, RelatedInspectionId = entry.RelatedInspectionId,
            EffectiveDate = input.EffectiveDate ?? DateOnly.FromDateTime(now.UtcDateTime),
            RecordedAtUtc = now, RecordedByMembershipId = ctx.MembershipId, Notes = reason,
            CalculationSnapshotJson = CostingSupport.Serialize(new
            {
                reversalOfEntryId = entry.EntryId, originalAmount = entry.OriginalAmount,
                originalCurrency = entry.OriginalCurrency, reversalAmount = -entry.OriginalAmount,
                originalConvertedAmount = entry.ConvertedAmount, reversalConvertedAmount = entry.ConvertedAmount.HasValue ? -entry.ConvertedAmount.Value : (decimal?)null,
                exchangeRate = entry.ExchangeRate, exchangeRateId = entry.ExchangeRateId,
                reason, reversedAtUtc = now
            })
        };
        var priorState = entry.EntryState;
        entry.EntryState = CostEntryStates.Reversed; entry.ReversedByEntryId = reversal.EntryId;
        await store.UpdateCostEntryAsync(entry, ct);
        await store.AddCostEntryAsync(reversal, ct);
        await store.AddEntryHistoryAsync(new CostEntryHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, EntryId = entry.EntryId, Action = "Reversed",
            ActorMembershipId = ctx.MembershipId, OccurredAtUtc = now, Reason = reason,
            DetailsJson = CostingSupport.Serialize(new { reversalEntryId = reversal.EntryId, priorState })
        }, ct);
        await store.AddEntryHistoryAsync(new CostEntryHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, EntryId = reversal.EntryId, Action = "Created",
            ActorMembershipId = ctx.MembershipId, OccurredAtUtc = now, Reason = reason,
            DetailsJson = CostingSupport.Serialize(new { reversalOfEntryId = entry.EntryId, amount = reversal.OriginalAmount, currency = reversal.OriginalCurrency })
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEntryView>.Fail(Errors.Conflict("Cost entry changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.entry.reversed", "cost-entry", entry.EntryId,
            $"reversal={reversal.EntryId};amount={reversal.OriginalAmount} {reversal.OriginalCurrency}", reason, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.entry.reversed", entry.CaseId, "cost-entry", reversal.EntryId, $"reversalOf={entry.EntryId}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
            NotificationEvents.CostingEntryReversed, "cost-entry", reversal.EntryId, entry.CaseId, ctx.MembershipId, null, ct);
        return await GetEntryAsync(ctx, reversal.EntryId, ct);
    }

    // ---- Cost adjustments ----
    private async Task<CostAdjustmentView> BuildAdjustmentViewAsync(MembershipContext ctx, CostAdjustment a, CancellationToken ct)
    {
        var caseFact = await reader.GetCaseAsync(ctx.OrgId, a.CaseId, ct);
        var category = await store.GetCategoryAsync(ctx.OrgId, a.CostCategoryId, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId,
            new[] { a.RequestedByMembershipId, a.DecidedByMembershipId ?? Guid.Empty }, ct);
        return new CostAdjustmentView(
            a.AdjustmentId, a.CaseId, caseFact?.CaseNumber ?? string.Empty, a.OriginalEntryId,
            a.Description, a.Amount, a.Currency, a.ConvertedAmount, a.ExchangeRate,
            a.ReportingCurrency, a.CostCategoryId, a.CategoryCode, category?.Name ?? a.CategoryCode,
            a.Classification, a.CostKind, a.EffectiveDate, a.Reason, a.EvidenceReference, a.Status,
            a.RequestedByMembershipId, names.TryGetValue(a.RequestedByMembershipId, out var rn) ? rn : null,
            a.RequestedAtUtc, a.DecidedByMembershipId,
            a.DecidedByMembershipId is { } db && names.TryGetValue(db, out var dn) ? dn : null,
            a.DecidedAtUtc, a.DecisionNote, a.ResultingEntryId, a.ResultingFinalizationId,
            RowVersionCodec.ToToken(a.RowVersion));
    }

    public async Task<Result<IReadOnlyList<CostAdjustmentView>>> ListAdjustmentsAsync(
        MembershipContext ctx, Guid? caseId = null, string? status = null, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<IReadOnlyList<CostAdjustmentView>>.Fail(Errors.Forbidden());
        if (caseId.HasValue)
        {
            var loaded = await LoadCaseAsync(ctx, caseId.Value, ct);
            if (loaded.IsFailure) return Result<IReadOnlyList<CostAdjustmentView>>.Fail(loaded.Error);
        }
        var rows = await store.ListAdjustmentsAsync(ctx.OrgId, caseId, CostingSupport.BlankToNull(status), ct);
        if (ctx.BranchId.HasValue)
        {
            var filtered = new List<CostAdjustment>();
            foreach (var row in rows)
            {
                var fact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId, ct);
                if (fact?.BranchId is null || fact.BranchId == ctx.BranchId) filtered.Add(row);
            }
            rows = filtered;
        }
        var result = new List<CostAdjustmentView>();
        foreach (var row in rows.OrderByDescending(r => r.RequestedAtUtc)) result.Add(await BuildAdjustmentViewAsync(ctx, row, ct));
        return Result<IReadOnlyList<CostAdjustmentView>>.Ok(result);
    }

    public async Task<Result<CostAdjustmentView>> GetAdjustmentAsync(MembershipContext ctx, Guid adjustmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<CostAdjustmentView>.Fail(Errors.Forbidden());
        var row = await store.GetAdjustmentAsync(ctx.OrgId, adjustmentId, ct);
        if (row is null) return Result<CostAdjustmentView>.Fail(Errors.NotFound("cost-adjustment", adjustmentId.ToString()));
        var loaded = await LoadCaseAsync(ctx, row.CaseId, ct);
        if (loaded.IsFailure) return Result<CostAdjustmentView>.Fail(loaded.Error);
        return Result<CostAdjustmentView>.Ok(await BuildAdjustmentViewAsync(ctx, row, ct));
    }

    public async Task<Result<CostAdjustmentView>> CreateAdjustmentAsync(
        MembershipContext ctx, Guid caseId, CreateCostAdjustmentRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.entries.adjust")) return Result<CostAdjustmentView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostAdjustmentView>.Fail(active);
        var foundation = await LoadFoundationAsync(ctx.OrgId, ctx.MembershipId, ct);
        if (foundation.IsFailure) return Result<CostAdjustmentView>.Fail(foundation.Error);
        if (!foundation.Value.Settings.CostingEnabled)
            return Result<CostAdjustmentView>.Fail(Errors.Conflict("Job costing is disabled for this organization."));
        var loadedCase = await LoadCaseAsync(ctx, caseId, ct);
        if (loadedCase.IsFailure) return Result<CostAdjustmentView>.Fail(loadedCase.Error);
        var category = foundation.Value.Categories.FirstOrDefault(c => c.IsActive
            && string.Equals(c.Code, CostingSupport.Trim(input.CostCategoryCode), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<CostAdjustmentView>.Fail(Errors.Validation("Cost category is not active in this organization."));
        var description = CostingSupport.Trim(input.Description);
        if (description.Length is < 2 or > 500) return Result<CostAdjustmentView>.Fail(Errors.Validation("Adjustment description must be 2-500 characters."));
        var reason = CostingSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<CostAdjustmentView>.Fail(Errors.Validation("Adjustment reason must be 3-1000 characters."));
        var evidence = CostingSupport.Trim(input.EvidenceReference);
        if (evidence.Length is < 3 or > 300) return Result<CostAdjustmentView>.Fail(Errors.Validation("Supporting evidence reference must be 3-300 characters."));
        if (input.Amount == 0m || Math.Abs(input.Amount) > 999_999_999m || ((decimal.GetBits(input.Amount)[3] >> 16 & 0xFF) > 4))
            return Result<CostAdjustmentView>.Fail(Errors.Validation("Adjustment amount must be non-zero, within range and at most 4 decimals."));
        if (!CostingSupport.IsValidCurrency(input.Currency)) return Result<CostAdjustmentView>.Fail(Errors.Validation("Currency must be a 3-letter ISO code."));
        var opKey = CostingSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 120 }) return Result<CostAdjustmentView>.Fail(Errors.Validation("Idempotency key is limited to 120 characters."));
        var idempotency = $"adjustment:{opKey ?? Guid.NewGuid().ToString("N")}";
        if (opKey is not null && await store.FindAdjustmentByOpKeyAsync(ctx.OrgId, idempotency, ct) is { } replay)
            return Result<CostAdjustmentView>.Ok(await BuildAdjustmentViewAsync(ctx, replay, ct));
        if (input.OriginalEntryId is { } originalId)
        {
            var original = await store.GetCostEntryAsync(ctx.OrgId, originalId, ct);
            if (original is null || original.CaseId != caseId)
                return Result<CostAdjustmentView>.Fail(Errors.Validation("Original cost entry must belong to this case."));
            if (original.EntryState == CostEntryStates.Reversed)
                return Result<CostAdjustmentView>.Fail(Errors.Conflict("Cannot adjust an already reversed entry."));
        }
        var now = clock.UtcNow;
        var row = new CostAdjustment
        {
            AdjustmentId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId,
            OriginalEntryId = input.OriginalEntryId, Description = description, Amount = input.Amount,
            Currency = CostingSupport.NormalizeCurrency(input.Currency), ReportingCurrency = foundation.Value.Settings.ReportingCurrency,
            CostCategoryId = category.CategoryId, CategoryCode = category.Code,
            Classification = category.Classification, CostKind = category.Kind,
            EffectiveDate = input.EffectiveDate ?? DateOnly.FromDateTime(now.UtcDateTime),
            Reason = reason, EvidenceReference = evidence, Status = AdjustmentStatuses.PendingApproval,
            RequestedByMembershipId = ctx.MembershipId, RequestedAtUtc = now, IdempotencyKey = idempotency
        };
        await store.AddAdjustmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.adjustment.requested", "cost-adjustment", row.AdjustmentId,
            $"case={caseId};amount={row.Amount};currency={row.Currency};category={row.CategoryCode}", reason, ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.adjustments.approve",
            NotificationEvents.CostingEntryAdjusted, "cost-adjustment", row.AdjustmentId, caseId, ctx.MembershipId, null, ct);
        return Result<CostAdjustmentView>.Ok(await BuildAdjustmentViewAsync(ctx, row, ct));
    }

    public async Task<Result<CostAdjustmentView>> ApproveAdjustmentAsync(
        MembershipContext ctx, Guid adjustmentId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.adjustments.approve")) return Result<CostAdjustmentView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostAdjustmentView>.Fail(active);
        var row = await store.GetAdjustmentAsync(ctx.OrgId, adjustmentId, ct);
        if (row is null) return Result<CostAdjustmentView>.Fail(Errors.NotFound("cost-adjustment", adjustmentId.ToString()));
        if (ctx.BranchId.HasValue) { var loaded = await LoadCaseAsync(ctx, row.CaseId, ct); if (loaded.IsFailure) return Result<CostAdjustmentView>.Fail(loaded.Error); }
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CostAdjustmentView>.Fail(Errors.Conflict("Cost adjustment changed concurrently; refresh and retry."));
        if (row.Status != AdjustmentStatuses.PendingApproval)
            return Result<CostAdjustmentView>.Fail(Errors.Conflict($"Only PendingApproval adjustments can be approved (current: {row.Status})."));
        if (row.RequestedByMembershipId == ctx.MembershipId)
            return Result<CostAdjustmentView>.Fail(Errors.Forbidden("Adjustment approval requires a different member than the requester."));
        var foundation = await LoadFoundationAsync(ctx.OrgId, ctx.MembershipId, ct);
        if (foundation.IsFailure) return Result<CostAdjustmentView>.Fail(foundation.Error);
        if (!foundation.Value.Settings.CostingEnabled)
            return Result<CostAdjustmentView>.Fail(Errors.Conflict("Job costing is disabled for this organization."));
        var caseFact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId, ct);
        if (caseFact is null) return Result<CostAdjustmentView>.Fail(Errors.NotFound("case", row.CaseId.ToString()));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var now = clock.UtcNow;
        var seed = new CostEntry
        {
            EntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = caseFact.BranchId, CaseId = row.CaseId,
            CostCategoryId = row.CostCategoryId, CategoryCode = row.CategoryCode,
            SourceModule = CostSourceModules.Adjustment, SourceRecordType = "CostAdjustment",
            SourceRecordId = row.AdjustmentId, SourceReference = row.EvidenceReference,
            IdempotencyKey = $"adjustment-entry:{row.AdjustmentId:N}", Description = $"Cost adjustment: {row.Description}",
            Quantity = 1m, Unit = "job", UnitRate = row.Amount, OriginalAmount = row.Amount,
            OriginalCurrency = row.Currency, IsAdjustment = true, IsManual = true,
            EffectiveDate = row.EffectiveDate, Notes = row.Reason,
            RelatedNonconformanceId = null, CostPolicyId = foundation.Value.ActivePolicy.PolicyId,
            CostPolicyVersion = foundation.Value.ActivePolicy.Version
        };
        var created = await writer.CreateAsync(ctx.OrgId, ctx.MembershipId, seed, foundation.Value.Settings, foundation.Value.Categories, true, ct);
        if (created.IsFailure) { await tx.DisposeAsync(); return Result<CostAdjustmentView>.Fail(created.Error); }
        var entry = created.Value.Entry;
        if (!entry.ConvertedAmount.HasValue)
        {
            return Result<CostAdjustmentView>.Fail(Errors.Conflict(
                $"No approved exchange rate from {row.Currency} to {row.ReportingCurrency} effective on or before {row.EffectiveDate:yyyy-MM-dd}; adjustment cannot be approved."));
        }
        row.Status = AdjustmentStatuses.Approved; row.DecidedByMembershipId = ctx.MembershipId;
        row.DecidedAtUtc = now; row.DecisionNote = CostingSupport.BlankToNull(input.Note);
        row.ConvertedAmount = entry.ConvertedAmount; row.ExchangeRate = entry.ExchangeRate;
        row.ExchangeRateId = entry.ExchangeRateId; row.ResultingEntryId = entry.EntryId;
        await store.UpdateAdjustmentAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        var activeFinalization = await store.GetActiveFinalizationAsync(ctx.OrgId, row.CaseId, ct);
        if (activeFinalization is { Status: FinalizationStatuses.Finalized })
        {
            var version = await finalizations.CreatePostFinalizationVersionAsync(
                ctx.OrgId, ctx.MembershipId, row.CaseId, row.AdjustmentId, row.DecisionNote ?? row.Reason, ct);
            if (version.IsFailure) { await tx.DisposeAsync(); return Result<CostAdjustmentView>.Fail(version.Error); }
            row.ResultingFinalizationId = version.Value;
            await store.UpdateAdjustmentAsync(row, ct);
            await uow.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.adjustment.approved", "cost-adjustment", row.AdjustmentId,
            $"entry={row.ResultingEntryId};amount={row.Amount} {row.Currency};converted={row.ConvertedAmount} {row.ReportingCurrency}", row.DecisionNote, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.adjustment.approved", row.CaseId, "cost-adjustment", row.AdjustmentId,
            $"entry={row.ResultingEntryId};finalization={row.ResultingFinalizationId}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
            NotificationEvents.CostingEntryAdjusted, "cost-adjustment", row.AdjustmentId, row.CaseId, ctx.MembershipId, "approved", ct);
        return Result<CostAdjustmentView>.Ok(await BuildAdjustmentViewAsync(ctx, row, ct));
    }

    public async Task<Result<CostAdjustmentView>> RejectAdjustmentAsync(
        MembershipContext ctx, Guid adjustmentId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.adjustments.approve")) return Result<CostAdjustmentView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostAdjustmentView>.Fail(active);
        var row = await store.GetAdjustmentAsync(ctx.OrgId, adjustmentId, ct);
        if (row is null) return Result<CostAdjustmentView>.Fail(Errors.NotFound("cost-adjustment", adjustmentId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CostAdjustmentView>.Fail(Errors.Conflict("Cost adjustment changed concurrently; refresh and retry."));
        if (row.Status != AdjustmentStatuses.PendingApproval)
            return Result<CostAdjustmentView>.Fail(Errors.Conflict("Only PendingApproval adjustments can be rejected."));
        if (row.RequestedByMembershipId == ctx.MembershipId)
            return Result<CostAdjustmentView>.Fail(Errors.Forbidden("Adjustment decisions require a different member than the requester."));
        var note = CostingSupport.Trim(input.Note);
        if (note.Length < 3) return Result<CostAdjustmentView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
        row.Status = AdjustmentStatuses.Rejected; row.DecidedByMembershipId = ctx.MembershipId;
        row.DecidedAtUtc = clock.UtcNow; row.DecisionNote = note;
        await store.UpdateAdjustmentAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostAdjustmentView>.Fail(Errors.Conflict("Cost adjustment changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.adjustment.rejected", "cost-adjustment", row.AdjustmentId, $"amount={row.Amount} {row.Currency}", note, ct);
        return Result<CostAdjustmentView>.Ok(await BuildAdjustmentViewAsync(ctx, row, ct));
    }

    // ---- Approved labor/equipment cost generation (also used by sync) ----
    private async Task<(CostRate? Rate, string? MissingReason)> ResolveLaborRateAsync(
        Guid orgId, Guid technicianMembershipId, Guid? workcenterId, DateOnly workDate, CancellationToken ct)
    {
        var rate = await store.FindEffectiveRateAsync(orgId, CostRateTypes.Labor, CostRateScopes.Technician, technicianMembershipId, workDate, ct);
        if (rate is null && workcenterId.HasValue)
            rate = await store.FindEffectiveRateAsync(orgId, CostRateTypes.Labor, CostRateScopes.Workcenter, workcenterId, workDate, ct);
        rate ??= await store.FindEffectiveRateAsync(orgId, CostRateTypes.Labor, CostRateScopes.Organization, null, workDate, ct);
        return rate is null
            ? (null, $"No Published labor rate for technician, workcenter or organization effective on {workDate:yyyy-MM-dd}.")
            : (rate, null);
    }

    private async Task<(CostRate? Rate, string? MissingReason)> ResolveEquipmentRateAsync(
        Guid orgId, Guid equipmentId, Guid? workcenterId, DateOnly workDate, CancellationToken ct)
    {
        var rate = await store.FindEffectiveRateAsync(orgId, CostRateTypes.Equipment, CostRateScopes.Equipment, equipmentId, workDate, ct);
        if (rate is null && workcenterId.HasValue)
            rate = await store.FindEffectiveRateAsync(orgId, CostRateTypes.Equipment, CostRateScopes.Workcenter, workcenterId, workDate, ct);
        rate ??= await store.FindEffectiveRateAsync(orgId, CostRateTypes.Equipment, CostRateScopes.Organization, null, workDate, ct);
        return rate is null
            ? (null, $"No Published equipment rate for equipment, workcenter or organization effective on {workDate:yyyy-MM-dd}.")
            : (rate, null);
    }

    private static string LaborCategoryCode(LaborEntry entry) =>
        entry.IsRework || entry.LaborCategory == LaborCategories.Rework ? "LABOR-REWORK"
        : entry.LaborCategory == LaborCategories.Packaging ? "LABOR-PACKAGING"
        : entry.LaborCategory == LaborCategories.Inspection ? "LABOR-INSPECTION"
        : "LABOR-GENERAL";

    private async Task<bool> EnsureLaborCostEntryAsync(
        MembershipContext ctx, LaborEntry entry, Foundation foundation, CostSourceSyncViewBuilder result, CancellationToken ct)
    {
        if (entry.CaseId != Guid.Empty)
        {
            var caseFact = await reader.GetCaseAsync(ctx.OrgId, entry.CaseId, ct);
            if (caseFact is null) return false;
        }
        var rateResult = await ResolveLaborRateAsync(ctx.OrgId, entry.TechnicianMembershipId, entry.WorkcenterId, entry.WorkDate, ct);
        if (rateResult.Rate is null)
        {
            if (!entry.MissingRate)
            {
                entry.MissingRate = true; entry.UpdatedAtUtc = clock.UtcNow;
                await store.UpdateLaborEntryAsync(entry, ct);
            }
            var laborIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, entry.CaseId,
                CostSourceModules.Labor, "LaborEntry", entry.LaborEntryId, CostIssueCategories.MissingRate,
                rateResult.MissingReason ?? "Labor rate is missing.", CostingSupport.Serialize(new { laborEntryId = entry.LaborEntryId, workDate = entry.WorkDate }), ct);
            result.IssuesRecorded += laborIssue.Created ? 1 : 0;
            return false;
        }
        var rate = rateResult.Rate;
        var amount = CostingMath.LaborOrEquipmentCost(entry.DurationMinutes, rate.Amount, rate.RateUnit);
        if (amount <= 0m) return false;
        var categoryCode = LaborCategoryCode(entry);
        if (foundation.Categories.All(c => !c.IsActive || !string.Equals(c.Code, categoryCode, StringComparison.OrdinalIgnoreCase)))
        {
            var categoryIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, entry.CaseId,
                CostSourceModules.Labor, "LaborEntry", entry.LaborEntryId, CostIssueCategories.MissingCostData,
                $"Cost category {categoryCode} is not active; labor cost could not be recorded.", "{}", ct);
            result.IssuesRecorded += categoryIssue.Created ? 1 : 0;
            return false;
        }
        var quantity = rate.RateUnit == CostRateUnits.Minute
            ? entry.DurationMinutes
            : CostingSupport.Round6(entry.DurationMinutes / 60m);
        var seed = new CostEntry
        {
            EntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = entry.BranchId, CaseId = entry.CaseId,
            ProductionTaskId = entry.TaskId, ProductionOperationId = entry.OperationId,
            WorkcenterId = entry.WorkcenterId, TechnicianMembershipId = entry.TechnicianMembershipId,
            CategoryCode = categoryCode, SourceModule = CostSourceModules.Labor, SourceRecordType = "LaborEntry",
            SourceRecordId = entry.LaborEntryId, SourceReference = $"LABOR:{entry.LaborEntryId:N}",
            IdempotencyKey = $"labor:{entry.LaborEntryId:N}",
            Description = $"Labor: {entry.LaborCategory} ({entry.DurationMinutes} min)",
            Quantity = quantity, Unit = rate.RateUnit == CostRateUnits.Minute ? "min" : "hour",
            UnitRate = rate.Amount, OriginalAmount = amount, OriginalCurrency = rate.Currency,
            RateId = rate.RateId, RateVersion = rate.Version, IsRework = entry.IsRework,
            EffectiveDate = entry.WorkDate, Notes = $"rate={rate.Name};rateId={rate.RateId};rateVersion={rate.Version};source={rate.SourceDocument}",
            CostPolicyId = foundation.ActivePolicy.PolicyId, CostPolicyVersion = foundation.ActivePolicy.Version
        };
        var createdEntry = await writer.CreateAsync(ctx.OrgId, ctx.MembershipId, seed, foundation.Settings, foundation.Categories, true, ct);
        if (createdEntry.IsFailure) return false;
        var costEntry = createdEntry.Value.Entry;
        if (!createdEntry.Value.Replayed) result.CostEntriesCreated++;
        entry.CostEntryId = costEntry.EntryId; entry.MissingRate = false; entry.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateLaborEntryAsync(entry, ct);
        await CostingSupport.ResolveIssuesAsync(store, ctx.OrgId, entry.CaseId, CostSourceModules.Labor, "LaborEntry", entry.LaborEntryId, ct);
        return true;
    }

    private async Task<bool> EnsureEquipmentUsageCostEntryAsync(
        MembershipContext ctx, EquipmentUsageEntry usage, EquipmentUsageFactForCost fact, Foundation foundation,
        CostSourceSyncViewBuilder result, CancellationToken ct)
    {
        var rateResult = await ResolveEquipmentRateAsync(ctx.OrgId, usage.EquipmentId, usage.WorkcenterId, usage.WorkDate, ct);
        if (rateResult.Rate is null)
        {
            if (!usage.MissingRate)
            {
                usage.MissingRate = true; usage.UpdatedAtUtc = clock.UtcNow;
                await store.UpdateEquipmentUsageAsync(usage, ct);
            }
            var usageIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, usage.CaseId,
                CostSourceModules.Equipment, "EquipmentUsage", usage.UsageId, CostIssueCategories.MissingRate,
                rateResult.MissingReason ?? "Equipment rate is missing.", CostingSupport.Serialize(new { usageId = usage.UsageId, workDate = usage.WorkDate }), ct);
            result.IssuesRecorded += usageIssue.Created ? 1 : 0;
            return false;
        }
        var rate = rateResult.Rate;
        var billable = usage.SetupMinutes + usage.RuntimeMinutes;
        var amount = CostingMath.LaborOrEquipmentCost(billable, rate.Amount, rate.RateUnit);
        if (amount <= 0m) return false;
        var categoryCode = !string.IsNullOrWhiteSpace(rate.CostCategoryCode) && foundation.Categories.Any(c => c.IsActive && string.Equals(c.Code, rate.CostCategoryCode, StringComparison.OrdinalIgnoreCase))
            ? rate.CostCategoryCode!
            : "EQUIPMENT-GENERAL";
        if (foundation.Categories.All(c => !c.IsActive || !string.Equals(c.Code, categoryCode, StringComparison.OrdinalIgnoreCase)))
            categoryCode = "EQUIPMENT-GENERAL";
        var quantity = rate.RateUnit == CostRateUnits.Minute ? billable : CostingSupport.Round6(billable / 60m);
        var seed = new CostEntry
        {
            EntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = usage.BranchId, CaseId = usage.CaseId,
            ProductionTaskId = usage.TaskId, ProductionOperationId = usage.OperationId,
            WorkcenterId = usage.WorkcenterId, EquipmentId = usage.EquipmentId,
            CategoryCode = categoryCode, SourceModule = CostSourceModules.Equipment,
            SourceRecordType = "EquipmentUsage", SourceRecordId = usage.UsageId,
            SourceReference = $"EQUIP:{usage.UsageId:N}", IdempotencyKey = $"equipment-usage:{usage.UsageId:N}",
            Description = $"Equipment usage: {usage.SetupMinutes} min setup + {usage.RuntimeMinutes} min runtime",
            Quantity = quantity, Unit = rate.RateUnit == CostRateUnits.Minute ? "min" : "hour",
            UnitRate = rate.Amount, OriginalAmount = amount, OriginalCurrency = rate.Currency,
            RateId = rate.RateId, RateVersion = rate.Version, EffectiveDate = usage.WorkDate,
            Notes = $"rate={rate.Name};rateId={rate.RateId};rateVersion={rate.Version};source={rate.SourceDocument}",
            CostPolicyId = foundation.ActivePolicy.PolicyId, CostPolicyVersion = foundation.ActivePolicy.Version
        };
        var createdEntry = await writer.CreateAsync(ctx.OrgId, ctx.MembershipId, seed, foundation.Settings, foundation.Categories, true, ct);
        if (createdEntry.IsFailure) return false;
        var costEntry = createdEntry.Value.Entry;
        if (!createdEntry.Value.Replayed) result.CostEntriesCreated++;
        usage.CostEntryId = costEntry.EntryId; usage.MissingRate = false; usage.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateEquipmentUsageAsync(usage, ct);
        await CostingSupport.ResolveIssuesAsync(store, ctx.OrgId, usage.CaseId, CostSourceModules.Equipment, "EquipmentUsage", usage.UsageId, ct);
        return true;
    }

    private sealed record EquipmentUsageFactForCost(Guid CaseId, Guid EquipmentId);

    internal sealed class CostSourceSyncViewBuilder
    {
        public int MaterialTransactionsConsidered;
        public int CostEntriesCreated;
        public int LaborEntriesProcessed;
        public int EquipmentUsageProcessed;
        public int BatchesProcessed;
        public int IssuesRecorded;
        public int IssuesResolved;
        public List<string> Messages { get; } = [];
    }

    private async Task<CostSourceSyncViewBuilder> SyncCoreAsync(
        MembershipContext ctx, Guid? caseId, Foundation foundation, CancellationToken ct)
    {
        var result = new CostSourceSyncViewBuilder();
        var settings = foundation.Settings;
        var finalizedCaseIds = (await store.ListFinalizationsAsync(ctx.OrgId, null, ct))
            .Where(f => f.Status == FinalizationStatuses.Finalized).Select(f => f.CaseId).ToHashSet();

        // 1. Actual material consumption / waste from Inventory owning records.
        var consumption = await reader.ListMaterialConsumptionAsync(ctx.OrgId, caseId, ct);
        foreach (var fact in consumption)
        {
            if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId) continue;
            result.MaterialTransactionsConsidered++;
            var seedKey = $"inventory:material-issue-transaction:{fact.TransactionId:N}";
            if (await store.FindCostEntryByIdempotencyKeyAsync(ctx.OrgId, seedKey, ct) is not null)
            {
                var resolved = await CostingSupport.ResolveIssuesAsync(store, ctx.OrgId, fact.CaseId,
                    CostSourceModules.Inventory, "MaterialIssueTransaction", fact.TransactionId, ct);
                result.IssuesResolved += resolved;
                continue;
            }
            if (fact.CaseId is { } finalizedCaseId && finalizedCaseIds.Contains(finalizedCaseId))
            {
                var finalizedIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, finalizedCaseId,
                    CostSourceModules.Inventory, "MaterialIssueTransaction", fact.TransactionId, CostIssueCategories.MissingCostData,
                    "Actual material consumption arrived for a finalized job. Reopen the job or create a controlled cost adjustment; no automatic entry was posted.",
                    CostingSupport.Serialize(new { fact.TransactionId, fact.IssueId, fact.ItemSku, fact.Quantity, fact.Unit, fact.Kind }), ct);
                result.IssuesRecorded += finalizedIssue.Created ? 1 : 0;
                await uow.SaveChangesAsync(ct);
                continue;
            }
            if (fact.CaseId is null)
            {
                var orphanIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, null,
                    CostSourceModules.Inventory, "MaterialIssueTransaction", fact.TransactionId,
                    CostIssueCategories.MissingCostData,
                    "Material consumption/waste is not linked to a case and cannot be allocated to a job without a documented allocation policy.",
                    CostingSupport.Serialize(new { fact.TransactionId, fact.IssueId, fact.ItemSku, fact.Quantity, fact.Unit, fact.Kind }), ct);
                result.IssuesRecorded += orphanIssue.Created ? 1 : 0;
                continue;
            }
            if (fact.UnitCost is null || fact.UnitCost <= 0m || !CostingSupport.IsValidCurrency(fact.CostCurrency))
            {
                var valuationIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, fact.CaseId,
                    CostSourceModules.Inventory, "MaterialIssueTransaction", fact.TransactionId,
                    CostIssueCategories.MissingValuation,
                    $"No recorded receipt valuation is available for {fact.ItemSku} {fact.ItemName} (lot {fact.LotNumber ?? "n/a"}) as of {fact.EffectiveDate:yyyy-MM-dd}; material cost was not created.",
                    CostingSupport.Serialize(new { fact.TransactionId, fact.IssueId, fact.ItemSku, fact.LotId, fact.Quantity, fact.Unit, fact.ValuationMethod }), ct);
                result.IssuesRecorded += valuationIssue.Created ? 1 : 0;
                continue;
            }
            var rules = CostingSupport.ParseStringMap(settings.MaterialCategoryRulesJson);
            if (rules.Count == 0) rules = CostingDefaults.DefaultMaterialCategoryRules.ToDictionary(k => k.Key, k => k.Value);
            string? mapped = null;
            foreach (var (pattern, targetCode) in rules)
            {
                if (fact.ItemCategory.Contains(pattern, StringComparison.OrdinalIgnoreCase)
                    || fact.ItemName.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                { mapped = targetCode; break; }
            }
            var categoryCode = fact.Kind == "Waste" ? "SCRAP-MATERIAL"
                : fact.IsRework ? "REWORK-MATERIAL"
                : mapped ?? "MATERIAL-GENERAL";
            if (foundation.Categories.All(c => !c.IsActive || !string.Equals(c.Code, categoryCode, StringComparison.OrdinalIgnoreCase)))
            {
                var catIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, fact.CaseId,
                    CostSourceModules.Inventory, "MaterialIssueTransaction", fact.TransactionId,
                    CostIssueCategories.MissingCostData,
                    $"Mapped cost category '{categoryCode}' is not active; material cost was not created.",
                    CostingSupport.Serialize(new { mapped = categoryCode, fact.ItemCategory }), ct);
                result.IssuesRecorded += catIssue.Created ? 1 : 0;
                continue;
            }
            var amount = CostingSupport.Round4(fact.Quantity * fact.UnitCost.Value);
            if (amount <= 0m) continue;
            var seed = new CostEntry
            {
                EntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = fact.BranchId, CaseId = fact.CaseId,
                ProductionTaskId = fact.TaskId, CategoryCode = categoryCode,
                SourceModule = CostSourceModules.Inventory, SourceRecordType = "MaterialIssueTransaction",
                SourceRecordId = fact.TransactionId,
                SourceReference = fact.IssueReference is { Length: > 0 } ? $"ISSUE:{fact.IssueReference}" : $"ISSUE:{fact.IssueId:N}",
                IdempotencyKey = seedKey,
                Description = $"{(fact.Kind == "Waste" ? "Waste" : "Material consumption")}: {fact.ItemSku} {fact.ItemName}{(fact.IsRework ? " (rework)" : "")}",
                Quantity = fact.Quantity, Unit = fact.Unit, UnitRate = CostingSupport.Round6(fact.UnitCost.Value),
                OriginalAmount = amount, OriginalCurrency = fact.CostCurrency!,
                IsRework = fact.IsRework, RelatedInspectionId = fact.RelatedInspectionId,
                RelatedNonconformanceId = fact.RelatedNonconformanceId, EffectiveDate = fact.EffectiveDate,
                Notes = $"valuation={fact.ValuationMethod};valuationMovement={fact.ValuationMovementId};lot={fact.LotNumber};basis={fact.CalculationBasis}",
                CostPolicyId = foundation.ActivePolicy.PolicyId, CostPolicyVersion = foundation.ActivePolicy.Version
            };
            var createdEntry = await writer.CreateAsync(ctx.OrgId, ctx.MembershipId, seed, settings, foundation.Categories, true, ct);
            if (createdEntry.IsFailure) continue;
            if (!createdEntry.Value.Replayed) result.CostEntriesCreated++;
            result.IssuesResolved += await CostingSupport.ResolveIssuesAsync(store, ctx.OrgId, fact.CaseId,
                CostSourceModules.Inventory, "MaterialIssueTransaction", fact.TransactionId, ct);
            await uow.SaveChangesAsync(ct);
        }

        // 2. Approved labor entries.
        var laborEntries = await store.ListLaborEntriesAsync(ctx.OrgId, caseId, ct);
        foreach (var labor in laborEntries.Where(l => l.Status == LaborEntryStatuses.Approved && (l.CostEntryId == null || l.MissingRate)))
        {
            result.LaborEntriesProcessed++;
            if (await EnsureLaborCostEntryAsync(ctx, labor, foundation, result, ct)) await uow.SaveChangesAsync(ct);
            else await uow.SaveChangesAsync(ct);
        }

        // 3. Approved equipment usage entries.
        var usages = await store.ListEquipmentUsageAsync(ctx.OrgId, caseId, ct);
        foreach (var usage in usages.Where(u => u.Status == EquipmentUsageStatuses.Approved && (u.CostEntryId == null || u.MissingRate)))
        {
            result.EquipmentUsageProcessed++;
            if (await EnsureEquipmentUsageCostEntryAsync(ctx, usage, new EquipmentUsageFactForCost(usage.CaseId, usage.EquipmentId), foundation, result, ct))
                await uow.SaveChangesAsync(ct);
            else await uow.SaveChangesAsync(ct);
        }

        // 4. Approved shared equipment batches.
        var batches = await store.ListSharedBatchesAsync(ctx.OrgId, ct);
        var allocations = await store.ListSharedBatchAllocationsAsync(ctx.OrgId, null, ct);
        foreach (var batch in batches.Where(b => b.Status == EquipmentUsageStatuses.Approved))
        {
            var batchAllocations = allocations.Where(a => a.BatchId == batch.BatchId).ToList();
            if (caseId.HasValue && batchAllocations.All(a => a.CaseId != caseId.Value)) continue;
            if (!batch.MissingRate && batchAllocations.Count > 0 && batchAllocations.All(a => a.CostEntryId.HasValue)) continue;
            result.BatchesProcessed++;
            await EnsureSharedBatchCostAsync(ctx, batch, batchAllocations, foundation, result, ct);
            await uow.SaveChangesAsync(ct);
        }

        return result;
    }

    private async Task EnsureSharedBatchCostAsync(
        MembershipContext ctx, SharedEquipmentBatch batch, List<SharedEquipmentBatchAllocation> batchAllocations,
        Foundation foundation, CostSourceSyncViewBuilder result, CancellationToken ct)
    {
        var rateResult = await ResolveEquipmentRateAsync(ctx.OrgId, batch.EquipmentId, batch.WorkcenterId, batch.WorkDate, ct);
        if (rateResult.Rate is null)
        {
            if (!batch.MissingRate) { batch.MissingRate = true; batch.UpdatedAtUtc = clock.UtcNow; await store.UpdateSharedBatchAsync(batch, ct); }
            var batchRateIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, null,
                CostSourceModules.Equipment, "SharedEquipmentBatch", batch.BatchId, CostIssueCategories.MissingRate,
                rateResult.MissingReason ?? "Equipment rate is missing for shared batch.", CostingSupport.Serialize(new { batch.BatchId, batch.WorkDate }), ct);
            result.IssuesRecorded += batchRateIssue.Created ? 1 : 0;
            return;
        }
        var rate = rateResult.Rate;
        var billable = batch.SetupMinutes + batch.RuntimeMinutes;
        var pool = CostingMath.LaborOrEquipmentCost(billable, rate.Amount, rate.RateUnit);
        if (pool <= 0m || batchAllocations.Count == 0) return;
        IReadOnlyList<decimal> weights = batch.AllocationMethod switch
        {
            SharedBatchAllocationMethods.ProRataQuantity => batchAllocations.Select(a => a.Quantity).ToList(),
            SharedBatchAllocationMethods.ProRataRuntime => batchAllocations.Select(a => a.RuntimeMinutes ?? 0m).ToList(),
            _ => batchAllocations.Select(_ => 1m).ToList()
        };
        var split = CostingMath.AllocateProRata(pool, weights);
        if (!split.Valid)
        {
            var batchBasisIssue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, null,
                CostSourceModules.Equipment, "SharedEquipmentBatch", batch.BatchId, CostIssueCategories.MissingCostData,
                $"Shared batch allocation basis is invalid: {split.Error}", "{}", ct);
            result.IssuesRecorded += batchBasisIssue.Created ? 1 : 0;
            return;
        }
        var totalWeight = weights.Sum();
        var categoryCode = !string.IsNullOrWhiteSpace(rate.CostCategoryCode)
            && foundation.Categories.Any(c => c.IsActive && string.Equals(c.Code, rate.CostCategoryCode, StringComparison.OrdinalIgnoreCase))
            ? rate.CostCategoryCode! : "EQUIPMENT-GENERAL";
        for (var i = 0; i < batchAllocations.Count; i++)
        {
            var alloc = batchAllocations[i];
            var shareAmount = split.Shares[i];
            var shareFactor = totalWeight > 0m ? CostingSupport.Round6(weights[i] / totalWeight) : 0m;
            alloc.ShareFactor = shareFactor; alloc.AllocatedCost = shareAmount;
            var seed = new CostEntry
            {
                EntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = batch.BranchId, CaseId = alloc.CaseId,
                ProductionTaskId = alloc.TaskId, WorkcenterId = batch.WorkcenterId, EquipmentId = batch.EquipmentId,
                CategoryCode = categoryCode, SourceModule = CostSourceModules.Equipment,
                SourceRecordType = "SharedEquipmentBatch", SourceRecordId = batch.BatchId,
                SourceReference = $"BATCH:{batch.BatchId:N}:{alloc.AllocationId:N}",
                IdempotencyKey = $"equipment-batch:{batch.BatchId:N}:{alloc.AllocationId:N}",
                Description = $"Shared equipment batch allocation ({batch.AllocationMethod})",
                Quantity = 1m, Unit = "share", UnitRate = shareAmount, OriginalAmount = shareAmount,
                OriginalCurrency = rate.Currency, IsAllocation = true, RateId = rate.RateId,
                RateVersion = rate.Version, EffectiveDate = batch.WorkDate,
                Notes = $"pool={pool};method={batch.AllocationMethod};shareFactor={shareFactor};rate={rate.Name};rateId={rate.RateId};rateVersion={rate.Version};batch={batch.BatchId}",
                CostPolicyId = foundation.ActivePolicy.PolicyId, CostPolicyVersion = foundation.ActivePolicy.Version
            };
            var createdEntry = await writer.CreateAsync(ctx.OrgId, ctx.MembershipId, seed, foundation.Settings, foundation.Categories, true, ct);
            if (createdEntry.IsFailure) continue;
            if (!createdEntry.Value.Replayed) result.CostEntriesCreated++;
            alloc.CostEntryId = createdEntry.Value.Entry.EntryId;
            await store.UpdateSharedBatchAllocationAsync(alloc, ct);
        }
        batch.MissingRate = false;
        batch.ResultSnapshotJson = CostingSupport.Serialize(new
        {
            pool, currency = rate.Currency, method = batch.AllocationMethod, basisTotal = totalWeight,
            rateId = rate.RateId, rateVersion = rate.Version, shares = batchAllocations.Select(a => new { a.AllocationId, a.CaseId, a.ShareFactor, a.AllocatedCost, a.CostEntryId }),
            allocatedAtUtc = clock.UtcNow
        });
        batch.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateSharedBatchAsync(batch, ct);
        result.IssuesResolved += await CostingSupport.ResolveIssuesAsync(store, ctx.OrgId, null,
            CostSourceModules.Equipment, "SharedEquipmentBatch", batch.BatchId, ct);
    }

    internal async Task<(bool Processed, int EntriesCreated, int IssuesRecorded, int IssuesResolved)> EnsureSharedBatchOnApprovalAsync(
        MembershipContext ctx, SharedEquipmentBatch batch, List<SharedEquipmentBatchAllocation> allocations,
        CostingSettings settings, IReadOnlyList<CostCategory> categories, CostPolicy policy, CancellationToken ct)
    {
        var foundation = new Foundation(settings, categories, policy);
        var result = new CostSourceSyncViewBuilder();
        await EnsureSharedBatchCostAsync(ctx, batch, allocations, foundation, result, ct);
        return (true, result.CostEntriesCreated, result.IssuesRecorded, result.IssuesResolved);
    }

    public async Task<Result<CostSourceSyncView>> SyncSourcesAsync(
        MembershipContext ctx, Guid? caseId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.entries.manual")) return Result<CostSourceSyncView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostSourceSyncView>.Fail(active);
        var foundation = await LoadFoundationAsync(ctx.OrgId, ctx.MembershipId, ct);
        if (foundation.IsFailure) return Result<CostSourceSyncView>.Fail(foundation.Error);
        if (!foundation.Value.Settings.CostingEnabled)
            return Result<CostSourceSyncView>.Fail(Errors.Conflict("Job costing is disabled for this organization."));
        if (caseId.HasValue)
        {
            var loaded = await LoadCaseAsync(ctx, caseId.Value, ct);
            if (loaded.IsFailure) return Result<CostSourceSyncView>.Fail(loaded.Error);
        }
        var result = await SyncCoreAsync(ctx, caseId, foundation.Value, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.sources.synced", "costing-case", caseId,
            $"material={result.MaterialTransactionsConsidered};entries={result.CostEntriesCreated};labor={result.LaborEntriesProcessed};equipment={result.EquipmentUsageProcessed};batches={result.BatchesProcessed};issues={result.IssuesRecorded};resolved={result.IssuesResolved}", null, ct);
        if (result.CostEntriesCreated > 0)
        {
            await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.source.received", caseId, "costing-case", caseId,
                $"entries={result.CostEntriesCreated}", ct);
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
                NotificationEvents.CostingSourceReceived, "costing-case", caseId, caseId, ctx.MembershipId, null, ct);
        }
        if (result.IssuesRecorded > 0)
        {
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.entries.manual",
                NotificationEvents.CostingMissingData, "costing-case", caseId, caseId, ctx.MembershipId, null, ct);
        }
        return Result<CostSourceSyncView>.Ok(new CostSourceSyncView(
            caseId, result.MaterialTransactionsConsidered, result.CostEntriesCreated,
            result.LaborEntriesProcessed, result.EquipmentUsageProcessed, result.BatchesProcessed,
            result.IssuesRecorded, result.IssuesResolved, result.Messages));
    }

    public async Task<Result<CostSourceSyncView>> IntegrateAllSourcesAsync(Guid orgId, Guid actorMembershipId, CancellationToken ct = default)
    {
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, orgId, actorMembershipId, ct);
        var categories = await store.ListCategoriesAsync(orgId, ct);
        var policy = await catalog.EnsurePublishedPolicyAsync(orgId, actorMembershipId, ct);
        var foundation = new Foundation(settings, categories, policy);
        var ctx = new MembershipContext(Guid.Empty, actorMembershipId, orgId, null, false, [], 0);
        var result = await SyncCoreAsync(ctx, null, foundation, ct);
        await uow.SaveChangesAsync(ct);
        return Result<CostSourceSyncView>.Ok(new CostSourceSyncView(
            null, result.MaterialTransactionsConsidered, result.CostEntriesCreated,
            result.LaborEntriesProcessed, result.EquipmentUsageProcessed, result.BatchesProcessed,
            result.IssuesRecorded, result.IssuesResolved, result.Messages));
    }

    // Internal hooks used by labor/equipment services on approval.
    internal async Task<Result<CostEntry>> ReverseInternalAsync(
        Guid orgId, Guid actorMembershipId, CostEntry entry, string reason, DateOnly effectiveDate,
        string sourceSuffix, CancellationToken ct)
    {
        if (entry.ReversalOfEntryId is not null)
            return Result<CostEntry>.Fail(Errors.Conflict("A reversal entry cannot itself be reversed."));
        if (entry.EntryState == CostEntryStates.Reversed)
            return Result<CostEntry>.Fail(Errors.Conflict("Cost entry is already reversed."));
        if (entry.EntryState == CostEntryStates.Finalized)
            return Result<CostEntry>.Fail(Errors.Conflict("Finalized cost entries are immutable; use a cost adjustment."));
        if (entry.CaseId is { } caseId)
        {
            var activeFinalization = await store.GetActiveFinalizationAsync(orgId, caseId, ct);
            if (activeFinalization is { Status: FinalizationStatuses.Finalized })
                return Result<CostEntry>.Fail(Errors.Conflict("This job has a finalized cost snapshot; use a cost adjustment."));
        }
        var idempotency = $"reversal:{entry.EntryId:N}:{sourceSuffix}";
        if (await store.FindCostEntryByIdempotencyKeyAsync(orgId, idempotency, ct) is { } existing)
            return Result<CostEntry>.Ok(existing);
        var now = clock.UtcNow;
        var reversal = new CostEntry
        {
            EntryId = Guid.NewGuid(), OrgId = orgId, BranchId = entry.BranchId, CaseId = entry.CaseId,
            CaseLineId = entry.CaseLineId, ProductionTaskId = entry.ProductionTaskId,
            ProductionOperationId = entry.ProductionOperationId, WorkcenterId = entry.WorkcenterId,
            EquipmentId = entry.EquipmentId, TechnicianMembershipId = entry.TechnicianMembershipId,
            CostCategoryId = entry.CostCategoryId, CategoryCode = entry.CategoryCode,
            Classification = entry.Classification, CostKind = entry.CostKind, SourceModule = entry.SourceModule,
            SourceRecordType = "Reversal", SourceRecordId = entry.EntryId,
            SourceReference = $"REV:{entry.EntryId:N}", IdempotencyKey = idempotency,
            Description = $"Reversal: {entry.Description}", Quantity = entry.Quantity, Unit = entry.Unit,
            UnitRate = entry.UnitRate, OriginalAmount = -entry.OriginalAmount,
            OriginalCurrency = entry.OriginalCurrency, ExchangeRate = entry.ExchangeRate,
            ExchangeRateId = entry.ExchangeRateId, ExchangeRateDate = entry.ExchangeRateDate,
            ConvertedAmount = entry.ConvertedAmount.HasValue ? -entry.ConvertedAmount.Value : null,
            ReportingCurrency = entry.ReportingCurrency, RateId = entry.RateId, RateVersion = entry.RateVersion,
            CostPolicyId = entry.CostPolicyId, CostPolicyVersion = entry.CostPolicyVersion,
            EntryState = entry.ConvertedAmount.HasValue ? CostEntryStates.Verified : CostEntryStates.Provisional,
            IsAllocation = entry.IsAllocation, IsAdjustment = false, IsRework = entry.IsRework,
            IsManual = false, ReversalOfEntryId = entry.EntryId,
            RelatedNonconformanceId = entry.RelatedNonconformanceId, RelatedCapaActionId = entry.RelatedCapaActionId,
            RelatedInspectionId = entry.RelatedInspectionId, EffectiveDate = effectiveDate,
            RecordedAtUtc = now, RecordedByMembershipId = actorMembershipId, Notes = reason,
            CalculationSnapshotJson = CostingSupport.Serialize(new
            {
                reversalOfEntryId = entry.EntryId, originalAmount = entry.OriginalAmount,
                originalCurrency = entry.OriginalCurrency, reversalAmount = -entry.OriginalAmount,
                originalConvertedAmount = entry.ConvertedAmount,
                reversalConvertedAmount = entry.ConvertedAmount.HasValue ? -entry.ConvertedAmount.Value : (decimal?)null,
                exchangeRate = entry.ExchangeRate, exchangeRateId = entry.ExchangeRateId,
                reason, reversedAtUtc = now
            })
        };
        var priorState = entry.EntryState;
        entry.EntryState = CostEntryStates.Reversed; entry.ReversedByEntryId = reversal.EntryId;
        await store.UpdateCostEntryAsync(entry, ct);
        await store.AddCostEntryAsync(reversal, ct);
        await store.AddEntryHistoryAsync(new CostEntryHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = orgId, EntryId = entry.EntryId, Action = "Reversed",
            ActorMembershipId = actorMembershipId, OccurredAtUtc = now, Reason = reason,
            DetailsJson = CostingSupport.Serialize(new { reversalEntryId = reversal.EntryId, priorState, source = sourceSuffix })
        }, ct);
        await store.AddEntryHistoryAsync(new CostEntryHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = orgId, EntryId = reversal.EntryId, Action = "Created",
            ActorMembershipId = actorMembershipId, OccurredAtUtc = now, Reason = reason,
            DetailsJson = CostingSupport.Serialize(new { reversalOfEntryId = entry.EntryId, amount = reversal.OriginalAmount, currency = reversal.OriginalCurrency })
        }, ct);
        return Result<CostEntry>.Ok(reversal);
    }

    internal async Task<bool> EnsureLaborCostOnApprovalAsync(
        MembershipContext ctx, LaborEntry entry, CostingSettings settings, IReadOnlyList<CostCategory> categories,
        CostPolicy policy, CancellationToken ct)
    {
        var foundation = new Foundation(settings, categories, policy);
        var result = new CostSourceSyncViewBuilder();
        return await EnsureLaborCostEntryAsync(ctx, entry, foundation, result, ct);
    }

    internal async Task<bool> EnsureEquipmentUsageCostOnApprovalAsync(
        MembershipContext ctx, EquipmentUsageEntry usage, CostingSettings settings, IReadOnlyList<CostCategory> categories,
        CostPolicy policy, CancellationToken ct)
    {
        var foundation = new Foundation(settings, categories, policy);
        var result = new CostSourceSyncViewBuilder();
        return await EnsureEquipmentUsageCostEntryAsync(ctx, usage, new EquipmentUsageFactForCost(usage.CaseId, usage.EquipmentId), foundation, result, ct);
    }

    internal async Task<int> RecordMissingRateIssueAsync(
        MembershipContext ctx, Guid? caseId, string sourceModule, string sourceRecordType, Guid? sourceRecordId,
        string description, string snapshotJson, CancellationToken ct)
    {
        var issue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, caseId, sourceModule,
            sourceRecordType, sourceRecordId, CostIssueCategories.MissingRate, description, snapshotJson, ct);
        return issue.Created ? 1 : 0;
    }

    internal async Task ResolveSourceIssuesAsync(
        MembershipContext ctx, Guid? caseId, string sourceModule, string sourceRecordType, Guid? sourceRecordId, CancellationToken ct)
    {
        await CostingSupport.ResolveIssuesAsync(store, ctx.OrgId, caseId, sourceModule, sourceRecordType, sourceRecordId, ct);
    }

    internal async Task<int> RecordExchangeIssueAsync(
        MembershipContext ctx, Guid? caseId, string sourceModule, string sourceRecordType, Guid? sourceRecordId,
        string description, string snapshotJson, CancellationToken ct)
    {
        var issue = await CostingSupport.RecordIssueAsync(store, uow, clock, ctx.OrgId, caseId, sourceModule,
            sourceRecordType, sourceRecordId, CostIssueCategories.MissingExchangeRate, description, snapshotJson, ct);
        return issue.Created ? 1 : 0;
    }
}
