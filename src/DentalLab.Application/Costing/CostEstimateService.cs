// Module 09: versioned cost estimates. Estimates are calculated from explicit
// component assumptions and approved configuration; missing rates remain
// visible and are never invented. Submitted/approved revisions are immutable.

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

public sealed class CostEstimateService(
    ICostingStore store,
    ICostingSourceReader reader,
    IOrganizationStore orgs,
    CostingCatalogService catalog,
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

    private async Task<Result<CostingCaseFact>> LoadCaseAsync(MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        var fact = await reader.GetCaseAsync(ctx.OrgId, caseId, ct);
        if (fact is null) return Result<CostingCaseFact>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId)
            return Result<CostingCaseFact>.Fail(Errors.Forbidden());
        return Result<CostingCaseFact>.Ok(fact);
    }

    private async Task<Result<CostCostEstimateContext>> LoadEstimateAsync(MembershipContext ctx, Guid estimateId, CancellationToken ct)
    {
        var estimate = await store.GetEstimateAsync(ctx.OrgId, estimateId, ct);
        if (estimate is null) return Result<CostCostEstimateContext>.Fail(Errors.NotFound("cost-estimate", estimateId.ToString()));
        if (ctx.BranchId.HasValue && estimate.BranchId.HasValue && ctx.BranchId != estimate.BranchId)
            return Result<CostCostEstimateContext>.Fail(Errors.Forbidden());
        var version = estimate.CurrentVersionId.HasValue ? await store.GetEstimateVersionAsync(ctx.OrgId, estimate.CurrentVersionId.Value, ct) : null;
        if (version is null)
        {
            var versions = await store.ListEstimateVersionsAsync(ctx.OrgId, estimate.EstimateId, ct);
            version = versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
        }
        if (version is null) return Result<CostCostEstimateContext>.Fail(Errors.NotFound("cost-estimate-version", estimateId.ToString()));
        return Result<CostCostEstimateContext>.Ok(new CostCostEstimateContext(estimate, version));
    }

    private sealed record CostCostEstimateContext(CostEstimate Estimate, CostEstimateVersion Version);

    private static CostEstimateLineView ToLineView(CostEstimateLine l, IReadOnlyDictionary<Guid, string> categoryNames) => new(
        l.EstimateLineId, l.CostCategoryId, l.CategoryCode,
        categoryNames.TryGetValue(l.CostCategoryId, out var n) ? n : l.CategoryCode,
        l.Classification, l.Kind, l.Description, l.SourceType, l.SourceRecordId, l.ItemId,
        l.CaseLineId, l.Quantity, l.Unit, l.UnitRate, l.RateSource, l.AssumptionNote, l.Amount,
        l.MissingRate, l.SortOrder);

    private static CostEstimateVersionView ToVersionView(
        CostEstimateVersion v, IReadOnlyDictionary<Guid, string> names,
        IReadOnlyDictionary<Guid, string> categoryNames, IReadOnlyList<CostEstimateLine> lines) => new(
        v.EstimateVersionId, v.VersionNumber, v.Status, v.Completeness, v.CostingCurrency,
        v.TotalDirect, v.TotalIndirect, v.TotalCost, v.TotalMaterial, v.TotalConsumables,
        v.TotalLabor, v.TotalEquipment, v.TotalExternalServices, v.TotalRework, v.TotalScrap,
        v.TotalPackagingDelivery, v.TotalOverhead, CostingSupport.ParseStringList(v.MissingInputsJson),
        v.CalculationSnapshotJson, v.ChangeReason, v.SupersededByVersionId, v.SubmittedByMembershipId,
        v.SubmittedByMembershipId is { } sb && names.TryGetValue(sb, out var sbn) ? sbn : null, v.SubmittedAtUtc,
        v.ApprovedByMembershipId, v.ApprovedByMembershipId is { } ab && names.TryGetValue(ab, out var abn) ? abn : null,
        v.ApprovedAtUtc, v.RejectedByMembershipId,
        v.RejectedByMembershipId is { } rb && names.TryGetValue(rb, out var rbn) ? rbn : null, v.RejectedAtUtc,
        v.RejectionReason, v.CreatedByMembershipId,
        names.TryGetValue(v.CreatedByMembershipId, out var cn) ? cn : null, v.CreatedAtUtc, v.UpdatedAtUtc,
        RowVersionCodec.ToToken(v.RowVersion),
        lines.OrderBy(l => l.SortOrder).Select(l => ToLineView(l, categoryNames)).ToList());

    private async Task<CostEstimateVersionView> BuildVersionViewAsync(
        MembershipContext ctx, CostEstimateVersion v, IReadOnlyList<CostEstimateLine>? preloadedLines = null,
        IReadOnlyDictionary<Guid, string>? preloadedNames = null, CancellationToken ct = default)
    {
        var lines = preloadedLines ?? await store.ListEstimateLinesAsync(ctx.OrgId, v.EstimateVersionId, ct);
        var names = preloadedNames ?? await reader.GetMemberNamesAsync(ctx.OrgId,
            new[] { v.CreatedByMembershipId, v.SubmittedByMembershipId ?? Guid.Empty, v.ApprovedByMembershipId ?? Guid.Empty, v.RejectedByMembershipId ?? Guid.Empty }, ct);
        var categories = await store.ListCategoriesAsync(ctx.OrgId, ct);
        var categoryNames = categories.ToDictionary(c => c.CategoryId, c => c.Name);
        return ToVersionView(v, names, categoryNames, lines);
    }

    private async Task<CostEstimateView> BuildEstimateViewAsync(MembershipContext ctx, CostEstimate estimate, CancellationToken ct = default)
    {
        var caseNumber = (await reader.GetCaseAsync(ctx.OrgId, estimate.CaseId, ct))?.CaseNumber ?? estimate.CaseId.ToString("N")[..8];
        var policy = await store.GetPolicyAsync(ctx.OrgId, estimate.PolicyId, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [estimate.CreatedByMembershipId], ct);
        CostEstimateVersionView? current = null;
        if (estimate.CurrentVersionId.HasValue)
        {
            var version = await store.GetEstimateVersionAsync(ctx.OrgId, estimate.CurrentVersionId.Value, ct);
            if (version is not null) current = await BuildVersionViewAsync(ctx, version, null, null, ct);
        }
        return new CostEstimateView(
            estimate.EstimateId, estimate.CaseId, caseNumber, estimate.Title, estimate.Currency,
            estimate.PolicyId, policy?.Code ?? string.Empty, estimate.PolicyVersion, estimate.Status,
            estimate.CurrentVersionNumber, estimate.CurrentVersionId, current,
            estimate.CreatedByMembershipId, names.TryGetValue(estimate.CreatedByMembershipId, out var n) ? n : null,
            estimate.CreatedAtUtc, estimate.UpdatedAtUtc, RowVersionCodec.ToToken(estimate.RowVersion));
    }

    public async Task<Result<IReadOnlyList<CostEstimateView>>> ListCaseEstimatesAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.estimates.manage")) return Result<IReadOnlyList<CostEstimateView>>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var loaded = await LoadCaseAsync(ctx, caseId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CostEstimateView>>.Fail(loaded.Error);
        var rows = await store.ListEstimatesAsync(ctx.OrgId, caseId, ct);
        var result = new List<CostEstimateView>();
        foreach (var row in rows.OrderByDescending(r => r.UpdatedAtUtc)) result.Add(await BuildEstimateViewAsync(ctx, row, ct));
        return Result<IReadOnlyList<CostEstimateView>>.Ok(result);
    }

    public async Task<Result<CostEstimateView>> GetEstimateAsync(
        MembershipContext ctx, Guid estimateId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.estimates.manage")) return Result<CostEstimateView>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var loaded = await LoadEstimateAsync(ctx, estimateId, ct);
        if (loaded.IsFailure) return Result<CostEstimateView>.Fail(loaded.Error);
        return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, loaded.Value.Estimate, ct));
    }

    public async Task<Result<IReadOnlyList<CostEstimateVersionView>>> ListVersionsAsync(
        MembershipContext ctx, Guid estimateId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.estimates.manage")) return Result<IReadOnlyList<CostEstimateVersionView>>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var loaded = await LoadEstimateAsync(ctx, estimateId, ct);
        if (loaded.IsFailure) return Result<IReadOnlyList<CostEstimateVersionView>>.Fail(loaded.Error);
        var versions = await store.ListEstimateVersionsAsync(ctx.OrgId, estimateId, ct);
        var result = new List<CostEstimateVersionView>();
        foreach (var v in versions.OrderByDescending(v => v.VersionNumber))
            result.Add(await BuildVersionViewAsync(ctx, v, null, null, ct));
        return Result<IReadOnlyList<CostEstimateVersionView>>.Ok(result);
    }

    private async Task<Result<List<EstimateLineInput>>> ValidateLinesAsync(
        MembershipContext ctx, IReadOnlyList<CostEstimateLineInput>? inputs, CancellationToken ct)
    {
        if (inputs is null || inputs.Count == 0)
            return Result<List<EstimateLineInput>>.Fail(Errors.Validation("At least one estimate cost component is required."));
        if (inputs.Count > 200) return Result<List<EstimateLineInput>>.Fail(Errors.Validation("An estimate supports at most 200 cost components."));
        var categories = await store.ListCategoriesAsync(ctx.OrgId, ct);
        var result = new List<EstimateLineInput>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i];
            var code = CostingSupport.Trim(input.CostCategoryCode).ToUpperInvariant();
            var category = categories.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
            if (category is null || !category.IsActive)
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: cost category '{code}' is not active."));
            var desc = CostingSupport.Trim(input.Description);
            if (desc.Length is < 2 or > 300)
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: description must be 2-300 characters."));
            var sourceType = CostingSupport.BlankToNull(input.SourceType) ?? "ManualAssumption";
            if (sourceType.Length is < 2 or > 60)
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: source type must be 2-60 characters."));
            if (input.Quantity <= 0m || input.Quantity > 1_000_000m || ((decimal.GetBits(input.Quantity)[3] >> 16 & 0xFF) > 6))
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: quantity must be positive, at most 6 decimals and 1,000,000."));
            var unit = CostingSupport.Trim(input.Unit);
            if (unit.Length is < 1 or > 16)
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: unit is required (1-16 characters)."));
            decimal? rate = input.UnitRate;
            if (rate is <= 0m || rate > 999_999_999m || (rate.HasValue && ((decimal.GetBits(rate.Value)[3] >> 16 & 0xFF) > 6)))
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: unit rate must be positive, at most 6 decimals and within range."));
            var rateSource = rate.HasValue
                ? (CostingSupport.BlankToNull(input.RateSource) ?? EstimateRateSources.ManualAssumption)
                : EstimateRateSources.Missing;
            rateSource = EstimateRateSources.All.FirstOrDefault(s => string.Equals(s, rateSource, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
            if (rateSource.Length == 0 || (rate.HasValue && rateSource == EstimateRateSources.Missing) || (!rate.HasValue && rateSource != EstimateRateSources.Missing))
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: rate source is inconsistent with the supplied unit rate."));
            var note = CostingSupport.BlankToNull(input.AssumptionNote);
            if (note is { Length: > 500 }) return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: assumption note is limited to 500 characters."));
            if (rate.HasValue && rateSource == EstimateRateSources.ManualAssumption && (note is null || note.Length < 3))
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: manual assumption requires an explicit assumption note (3-500 characters)."));
            if (rate.HasValue && rateSource is not (EstimateRateSources.ManualAssumption or EstimateRateSources.ConfiguredRate or EstimateRateSources.RecordedCost))
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: rate source is invalid."));
            if (rate.HasValue && rateSource is EstimateRateSources.ConfiguredRate or EstimateRateSources.RecordedCost && input.SourceRecordId is null)
                return Result<List<EstimateLineInput>>.Fail(Errors.Validation($"Component {i + 1}: configured/recorded rate source requires a source record id."));
            result.Add(new EstimateLineInput(category.CategoryId, category.Code, category.Classification, category.Kind,
                desc, sourceType, input.SourceRecordId, input.ItemId, input.CaseLineId, input.Quantity, unit,
                rate.HasValue ? CostingSupport.Round6(rate.Value) : null, rateSource, note));
        }
        return Result<List<EstimateLineInput>>.Ok(result);
    }

    private async Task<List<CostEstimateLine>> BuildLinesAsync(
        MembershipContext ctx, Guid versionId, IReadOnlyList<EstimateLineInput> inputs, EstimateCalculationResult calc, DateTimeOffset now)
    {
        var rows = new List<CostEstimateLine>();
        for (var i = 0; i < calc.Lines.Count; i++)
        {
            var line = calc.Lines[i];
            var x = line.Input;
            rows.Add(new CostEstimateLine
            {
                EstimateLineId = Guid.NewGuid(), OrgId = ctx.OrgId, EstimateVersionId = versionId,
                CostCategoryId = x.CostCategoryId, CategoryCode = x.CategoryCode,
                Classification = x.Classification, Kind = x.Kind, Description = x.Description,
                SourceType = x.SourceType, SourceRecordId = x.SourceRecordId, ItemId = x.ItemId,
                CaseLineId = x.CaseLineId, Quantity = x.Quantity, Unit = x.Unit, UnitRate = x.UnitRate,
                RateSource = line.MissingRate ? EstimateRateSources.Missing : x.RateSource,
                AssumptionNote = line.MissingRate ? (line.MissingReason ?? x.AssumptionNote) : x.AssumptionNote,
                Amount = line.Amount, MissingRate = line.MissingRate, SortOrder = i, CreatedAtUtc = now
            });
        }
        return rows;
    }

    private static void ApplyCalculation(CostEstimateVersion version, EstimateCalculationResult calc, string? changeReason,
        CostPolicy policy, string currency)
    {
        version.Completeness = calc.Completeness;
        version.TotalDirect = calc.TotalDirect; version.TotalIndirect = calc.TotalIndirect;
        version.TotalCost = calc.TotalCost; version.TotalMaterial = calc.TotalMaterial;
        version.TotalConsumables = calc.TotalConsumables; version.TotalLabor = calc.TotalLabor;
        version.TotalEquipment = calc.TotalEquipment; version.TotalExternalServices = calc.TotalExternalServices;
        version.TotalRework = calc.TotalRework; version.TotalScrap = calc.TotalScrap;
        version.TotalPackagingDelivery = calc.TotalPackagingDelivery; version.TotalOverhead = calc.TotalOverhead;
        version.MissingInputsJson = CostingSupport.Serialize(calc.MissingInputs);
        version.CostingCurrency = currency;
        version.ChangeReason = CostingSupport.BlankToNull(changeReason) ?? version.ChangeReason;
        version.CalculationSnapshotJson = CostingSupport.Serialize(new
        {
            policyId = policy.PolicyId, policyCode = policy.Code, policyVersion = policy.Version,
            roundingPolicy = policy.RoundingPolicy, currency,
            calculatedAtUtc = DateTimeOffset.UtcNow,
            completeness = calc.Completeness,
            totals = new
            {
                direct = calc.TotalDirect, indirect = calc.TotalIndirect, total = calc.TotalCost,
                material = calc.TotalMaterial, consumables = calc.TotalConsumables, labor = calc.TotalLabor,
                equipment = calc.TotalEquipment, externalServices = calc.TotalExternalServices,
                rework = calc.TotalRework, scrap = calc.TotalScrap,
                packagingDelivery = calc.TotalPackagingDelivery, overhead = calc.TotalOverhead
            },
            missingInputs = calc.MissingInputs,
            lines = calc.Lines.Select(l => new
            {
                categoryCode = l.Input.CategoryCode, kind = l.Input.Kind, classification = l.Input.Classification,
                quantity = l.Input.Quantity, unit = l.Input.Unit, unitRate = l.Input.UnitRate,
                rateSource = l.Input.RateSource, amount = l.Amount, missingRate = l.MissingRate,
                missingReason = l.MissingReason, assumptionNote = l.Input.AssumptionNote
            })
        });
    }

    public async Task<Result<CostEstimateView>> CreateEstimateAsync(
        MembershipContext ctx, Guid caseId, CreateCostEstimateRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.estimates.manage")) return Result<CostEstimateView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEstimateView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.CostingEnabled || !settings.EstimatesEnabled)
            return Result<CostEstimateView>.Fail(Errors.Conflict("Cost estimation is disabled for this organization."));
        var loadedCase = await LoadCaseAsync(ctx, caseId, ct);
        if (loadedCase.IsFailure) return Result<CostEstimateView>.Fail(loadedCase.Error);
        var opKey = CostingSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 120 }) return Result<CostEstimateView>.Fail(Errors.Validation("Idempotency key is limited to 120 characters."));
        if (opKey is not null && await store.FindEstimateByOpKeyAsync(ctx.OrgId, opKey, ct) is { } replay)
            return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, replay, ct));
        var title = CostingSupport.Trim(input.Title);
        if (title.Length is < 2 or > 200) return Result<CostEstimateView>.Fail(Errors.Validation("Estimate title must be 2-200 characters."));
        CostPolicy policy;
        if (input.PolicyId.HasValue)
        {
            var chosen = await store.GetPolicyAsync(ctx.OrgId, input.PolicyId.Value, ct);
            if (chosen is null) return Result<CostEstimateView>.Fail(Errors.NotFound("cost-policy", input.PolicyId.Value.ToString()));
            if (chosen.Status != CostingStatuses.Published)
                return Result<CostEstimateView>.Fail(Errors.Validation("Estimates require a Published cost policy version."));
            policy = chosen;
        }
        else policy = await catalog.EnsurePublishedPolicyAsync(ctx.OrgId, ctx.MembershipId, ct);
        var validated = await ValidateLinesAsync(ctx, input.Lines, ct);
        if (validated.IsFailure) return Result<CostEstimateView>.Fail(validated.Error);
        var calc = CostEstimateCalculator.Calculate(validated.Value);
        var now = clock.UtcNow;
        var estimate = new CostEstimate
        {
            EstimateId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId,
            BranchId = loadedCase.Value.BranchId, Title = title, Currency = settings.ReportingCurrency,
            PolicyId = policy.PolicyId, PolicyVersion = policy.Version, Status = EstimateStatuses.Draft,
            CurrentVersionNumber = 1, IdempotencyKey = opKey,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var version = new CostEstimateVersion
        {
            EstimateVersionId = Guid.NewGuid(), OrgId = ctx.OrgId, EstimateId = estimate.EstimateId,
            VersionNumber = 1, Status = EstimateStatuses.Draft, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        ApplyCalculation(version, calc, input.ChangeReason, policy, estimate.Currency);
        estimate.CurrentVersionId = version.EstimateVersionId;
        var lines = await BuildLinesAsync(ctx, version.EstimateVersionId, validated.Value, calc, now);
        await store.AddEstimateAsync(estimate, ct);
        await store.AddEstimateVersionAsync(version, ct);
        await store.AddEstimateLinesAsync(lines, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            if (opKey is not null && await store.FindEstimateByOpKeyAsync(ctx.OrgId, opKey, ct) is { } raced)
                return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, raced, ct));
            return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate creation conflicted; retry."));
        }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.estimate.created", "cost-estimate", estimate.EstimateId,
            $"case={caseId};v={version.VersionNumber};completeness={version.Completeness};total={version.TotalCost}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.estimate.created", caseId, "cost-estimate", estimate.EstimateId, $"v{version.VersionNumber}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
            NotificationEvents.CostingEstimateCreated, "cost-estimate", estimate.EstimateId, caseId, ctx.MembershipId, null, ct);
        return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, estimate, ct));
    }

    async Task<Result<CostEstimateView>> UpdateDraftCoreAsync(
        MembershipContext ctx, Guid estimateId, string? title, IReadOnlyList<CostEstimateLineInput>? lineInputs,
        string? changeReason, string? expectedRowVersion, CancellationToken ct)
    {
        if (!ctx.Has("costing.estimates.manage")) return Result<CostEstimateView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEstimateView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.CostingEnabled || !settings.EstimatesEnabled)
            return Result<CostEstimateView>.Fail(Errors.Conflict("Cost estimation is disabled for this organization."));
        var loaded = await LoadEstimateAsync(ctx, estimateId, ct);
        if (loaded.IsFailure) return Result<CostEstimateView>.Fail(loaded.Error);
        var estimate = loaded.Value.Estimate; var version = loaded.Value.Version;
        if (!RowVersionCodec.Matches(expectedRowVersion, estimate.RowVersion))
            return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry."));
        if (version.Status != EstimateStatuses.Draft)
            return Result<CostEstimateView>.Fail(Errors.Conflict("Only the latest Draft estimate can be edited; use revise to create a new version."));
        if (title is not null)
        {
            var t = title.Trim();
            if (t.Length is < 2 or > 200) return Result<CostEstimateView>.Fail(Errors.Validation("Estimate title must be 2-200 characters."));
            estimate.Title = t;
        }
        if (lineInputs is not null)
        {
            var validated = await ValidateLinesAsync(ctx, lineInputs, ct);
            if (validated.IsFailure) return Result<CostEstimateView>.Fail(validated.Error);
            var calc = CostEstimateCalculator.Calculate(validated.Value);
            var policy = await store.GetPolicyAsync(ctx.OrgId, estimate.PolicyId, ct)
                ?? await catalog.EnsurePublishedPolicyAsync(ctx.OrgId, ctx.MembershipId, ct);
            ApplyCalculation(version, calc, changeReason, policy, estimate.Currency);
            var now = clock.UtcNow;
            await store.RemoveEstimateLinesAsync(ctx.OrgId, version.EstimateVersionId, ct);
            var lines = await BuildLinesAsync(ctx, version.EstimateVersionId, validated.Value, calc, now);
            await store.AddEstimateLinesAsync(lines, ct);
            version.UpdatedAtUtc = now;
            await store.UpdateEstimateVersionAsync(version, ct);
            await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.estimate.recalculated", "cost-estimate", estimate.EstimateId,
                $"v={version.VersionNumber};completeness={version.Completeness};total={version.TotalCost}", changeReason, ct);
        }
        estimate.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateEstimateAsync(estimate, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry.")); }
        return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, estimate, ct));
    }

    public Task<Result<CostEstimateView>> UpdateDraftAsync(
        MembershipContext ctx, Guid estimateId, UpdateCostEstimateDraftRequest input, CancellationToken ct = default) =>
        UpdateDraftCoreAsync(ctx, estimateId, input.Title, input.Lines, input.ChangeReason, input.ExpectedRowVersion, ct);

    public async Task<Result<CostEstimateView>> CalculateAsync(
        MembershipContext ctx, Guid estimateId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.estimates.manage")) return Result<CostEstimateView>.Fail(Errors.Forbidden());
        var loaded = await LoadEstimateAsync(ctx, estimateId, ct);
        if (loaded.IsFailure) return Result<CostEstimateView>.Fail(loaded.Error);
        if (loaded.Value.Version.Status != EstimateStatuses.Draft)
            return Result<CostEstimateView>.Fail(Errors.Conflict("Only a Draft estimate can be recalculated; submitted and approved versions are immutable."));
        var lines = await store.ListEstimateLinesAsync(ctx.OrgId, loaded.Value.Version.EstimateVersionId, ct);
        var inputs = lines.OrderBy(l => l.SortOrder).Select(l => new CostEstimateLineInput(
            l.CategoryCode, l.Description, l.SourceType, l.SourceRecordId, l.ItemId, l.CaseLineId,
            l.Quantity, l.Unit, l.UnitRate, l.RateSource, l.AssumptionNote)).ToList();
        return await UpdateDraftCoreAsync(ctx, estimateId, null, inputs, "Recalculated", expectedRowVersion, ct);
    }

    public async Task<Result<CostEstimateView>> ReviseAsync(
        MembershipContext ctx, Guid estimateId, ReviseCostEstimateRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.estimates.manage")) return Result<CostEstimateView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEstimateView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.CostingEnabled || !settings.EstimatesEnabled)
            return Result<CostEstimateView>.Fail(Errors.Conflict("Cost estimation is disabled for this organization."));
        var loaded = await LoadEstimateAsync(ctx, estimateId, ct);
        if (loaded.IsFailure) return Result<CostEstimateView>.Fail(loaded.Error);
        var estimate = loaded.Value.Estimate; var current = loaded.Value.Version;
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, estimate.RowVersion))
            return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry."));
        if (current.Status is EstimateStatuses.Draft or EstimateStatuses.Submitted)
            return Result<CostEstimateView>.Fail(Errors.Conflict("Revise is available after approval or rejection; edit or withdraw the draft instead."));
        var reason = CostingSupport.Trim(input.ChangeReason);
        if (reason.Length is < 3 or > 1000)
            return Result<CostEstimateView>.Fail(Errors.Validation("Change reason of 3-1000 characters is required for a revised estimate version."));
        IReadOnlyList<CostEstimateLineInput> lineInputs;
        if (input.Lines is not null) lineInputs = input.Lines;
        else
        {
            var oldLines = await store.ListEstimateLinesAsync(ctx.OrgId, current.EstimateVersionId, ct);
            lineInputs = oldLines.OrderBy(l => l.SortOrder).Select(l => new CostEstimateLineInput(
                l.CategoryCode, l.Description, l.SourceType, l.SourceRecordId, l.ItemId, l.CaseLineId,
                l.Quantity, l.Unit, l.UnitRate, l.RateSource == EstimateRateSources.Missing ? null : l.RateSource, l.AssumptionNote)).ToList();
        }
        var validated = await ValidateLinesAsync(ctx, lineInputs, ct);
        if (validated.IsFailure) return Result<CostEstimateView>.Fail(validated.Error);
        var versions = await store.ListEstimateVersionsAsync(ctx.OrgId, estimateId, ct);
        var nextNumber = versions.Max(v => v.VersionNumber) + 1;
        var policy = await store.GetPolicyAsync(ctx.OrgId, estimate.PolicyId, ct)
            ?? await catalog.EnsurePublishedPolicyAsync(ctx.OrgId, ctx.MembershipId, ct);
        var now = clock.UtcNow;
        var newVersion = new CostEstimateVersion
        {
            EstimateVersionId = Guid.NewGuid(), OrgId = ctx.OrgId, EstimateId = estimateId,
            VersionNumber = nextNumber, Status = EstimateStatuses.Draft, ChangeReason = reason,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var calc = CostEstimateCalculator.Calculate(validated.Value);
        ApplyCalculation(newVersion, calc, reason, policy, estimate.Currency);
        var lines = await BuildLinesAsync(ctx, newVersion.EstimateVersionId, validated.Value, calc, now);
        await store.AddEstimateVersionAsync(newVersion, ct);
        await store.AddEstimateLinesAsync(lines, ct);
        estimate.CurrentVersionNumber = nextNumber; estimate.CurrentVersionId = newVersion.EstimateVersionId;
        estimate.Status = EstimateStatuses.Draft; estimate.UpdatedAtUtc = now;
        await store.UpdateEstimateAsync(estimate, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.estimate.revised", "cost-estimate", estimate.EstimateId,
            $"fromV={current.VersionNumber};toV={nextNumber};completeness={newVersion.Completeness};total={newVersion.TotalCost}", reason, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.estimate.revised", estimate.CaseId, "cost-estimate", estimate.EstimateId, $"v{nextNumber}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
            NotificationEvents.CostingEstimateRevised, "cost-estimate", estimate.EstimateId, estimate.CaseId, ctx.MembershipId, $"v{nextNumber}", ct);
        return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, estimate, ct));
    }

    public async Task<Result<CostEstimateView>> SubmitAsync(
        MembershipContext ctx, Guid estimateId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.estimates.manage")) return Result<CostEstimateView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEstimateView>.Fail(active);
        var loaded = await LoadEstimateAsync(ctx, estimateId, ct);
        if (loaded.IsFailure) return Result<CostEstimateView>.Fail(loaded.Error);
        var estimate = loaded.Value.Estimate; var version = loaded.Value.Version;
        if (!RowVersionCodec.Matches(expectedRowVersion, estimate.RowVersion))
            return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry."));
        if (version.Status != EstimateStatuses.Draft)
            return Result<CostEstimateView>.Fail(Errors.Conflict($"Only a Draft estimate version can be submitted (current: {version.Status})."));
        if (version.Completeness == EstimateCompleteness.NotCalculable)
            return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate has no priced cost component and is not calculable; add at least one priced component."));
        var now = clock.UtcNow;
        version.Status = EstimateStatuses.Submitted; version.SubmittedByMembershipId = ctx.MembershipId;
        version.SubmittedAtUtc = now; version.UpdatedAtUtc = now;
        estimate.Status = EstimateStatuses.Submitted; estimate.UpdatedAtUtc = now;
        await store.UpdateEstimateVersionAsync(version, ct);
        await store.UpdateEstimateAsync(estimate, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.estimate.submitted", "cost-estimate", estimate.EstimateId, $"v={version.VersionNumber}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.estimate.submitted", estimate.CaseId, "cost-estimate", estimate.EstimateId, $"v{version.VersionNumber}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.estimates.approve",
            NotificationEvents.CostingEstimateSubmitted, "cost-estimate", estimate.EstimateId, estimate.CaseId, ctx.MembershipId, $"v{version.VersionNumber}", ct);
        return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, estimate, ct));
    }

    public async Task<Result<CostEstimateView>> ApproveAsync(
        MembershipContext ctx, Guid estimateId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.estimates.approve")) return Result<CostEstimateView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEstimateView>.Fail(active);
        var loaded = await LoadEstimateAsync(ctx, estimateId, ct);
        if (loaded.IsFailure) return Result<CostEstimateView>.Fail(loaded.Error);
        var estimate = loaded.Value.Estimate; var version = loaded.Value.Version;
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, estimate.RowVersion))
            return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry."));
        if (version.Status != EstimateStatuses.Submitted)
            return Result<CostEstimateView>.Fail(Errors.Conflict($"Only a Submitted estimate version can be approved (current: {version.Status})."));
        if (version.CreatedByMembershipId == ctx.MembershipId)
            return Result<CostEstimateView>.Fail(Errors.Forbidden("Estimate approval requires a different member than the estimate creator."));
        var now = clock.UtcNow;
        var versions = await store.ListEstimateVersionsAsync(ctx.OrgId, estimateId, ct);
        foreach (var old in versions.Where(v => v.Status == EstimateStatuses.Approved && v.EstimateVersionId != version.EstimateVersionId))
        {
            old.Status = EstimateStatuses.Superseded; old.SupersededByVersionId = version.EstimateVersionId; old.UpdatedAtUtc = now;
            await store.UpdateEstimateVersionAsync(old, ct);
        }
        version.Status = EstimateStatuses.Approved; version.ApprovedByMembershipId = ctx.MembershipId;
        version.ApprovedAtUtc = now; version.UpdatedAtUtc = now;
        estimate.Status = EstimateStatuses.Approved; estimate.UpdatedAtUtc = now;
        await store.UpdateEstimateVersionAsync(version, ct);
        await store.UpdateEstimateAsync(estimate, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.estimate.approved", "cost-estimate", estimate.EstimateId,
            $"v={version.VersionNumber};total={version.TotalCost};completeness={version.Completeness}", input.Note, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.estimate.approved", estimate.CaseId, "cost-estimate", estimate.EstimateId, $"v{version.VersionNumber}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
            NotificationEvents.CostingEstimateApproved, "cost-estimate", estimate.EstimateId, estimate.CaseId, ctx.MembershipId, $"v{version.VersionNumber}", ct);
        return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, estimate, ct));
    }

    public async Task<Result<CostEstimateView>> RejectAsync(
        MembershipContext ctx, Guid estimateId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.estimates.approve")) return Result<CostEstimateView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostEstimateView>.Fail(active);
        var loaded = await LoadEstimateAsync(ctx, estimateId, ct);
        if (loaded.IsFailure) return Result<CostEstimateView>.Fail(loaded.Error);
        var estimate = loaded.Value.Estimate; var version = loaded.Value.Version;
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, estimate.RowVersion))
            return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry."));
        if (version.Status != EstimateStatuses.Submitted)
            return Result<CostEstimateView>.Fail(Errors.Conflict("Only a Submitted estimate version can be rejected."));
        var reason = CostingSupport.Trim(input.Note);
        if (reason.Length < 3) return Result<CostEstimateView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
        var now = clock.UtcNow;
        version.Status = EstimateStatuses.Rejected; version.RejectedByMembershipId = ctx.MembershipId;
        version.RejectedAtUtc = now; version.RejectionReason = reason; version.UpdatedAtUtc = now;
        estimate.Status = EstimateStatuses.Rejected; estimate.UpdatedAtUtc = now;
        await store.UpdateEstimateVersionAsync(version, ct);
        await store.UpdateEstimateAsync(estimate, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostEstimateView>.Fail(Errors.Conflict("Estimate changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.estimate.rejected", "cost-estimate", estimate.EstimateId, $"v={version.VersionNumber}", reason, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.estimate.rejected", estimate.CaseId, "cost-estimate", estimate.EstimateId, $"v{version.VersionNumber}", ct);
        return Result<CostEstimateView>.Ok(await BuildEstimateViewAsync(ctx, estimate, ct));
    }
}
