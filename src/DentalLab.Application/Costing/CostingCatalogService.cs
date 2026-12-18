// Module 09: costing settings, configurable cost category catalog, versioned
// costing policies, effective-dated cost rates and exchange-rate snapshots.

using System.Text.RegularExpressions;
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

public sealed partial class CostingCatalogService(
    ICostingStore store,
    ICostingSourceReader reader,
    IOrganizationStore orgs,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{1,39}$")]
    private static partial Regex CodeRegex();

    private static Error? EnsureOrgActive(Organization? org) =>
        org is null ? Errors.NotFound("organization", "current")
        : org.Status != OrgStatus.Active ? Errors.Forbidden("This organization is suspended; costing writes are blocked.")
        : null;

    private async Task<Result<CostingSettings>> EnsureFoundationAsync(MembershipContext ctx, CancellationToken ct)
    {
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        return Result<CostingSettings>.Ok(settings);
    }

    private async Task<Result<CostingSettings>> EnsureWritableFoundationAsync(MembershipContext ctx, CancellationToken ct)
    {
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<CostingSettings>.Fail(active);
        return await EnsureFoundationAsync(ctx, ct);
    }

    public async Task<Result<CostingSettingsView>> GetSettingsAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.settings.manage")) return Result<CostingSettingsView>.Fail(Errors.Forbidden());
        var settings = await EnsureFoundationAsync(ctx, ct);
        return Result<CostingSettingsView>.Ok(ToSettingsView(settings.Value));
    }

    public async Task<Result<CostingSettingsView>> UpdateSettingsAsync(
        MembershipContext ctx, CostingSettingsInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.settings.manage")) return Result<CostingSettingsView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostingSettingsView>.Fail(foundation.Error);
        var row = foundation.Value;
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CostingSettingsView>.Fail(Errors.Conflict("Costing settings changed concurrently; refresh and retry."));
        if (input.ReportingCurrency is not null)
        {
            var cur = CostingSupport.NormalizeCurrency(input.ReportingCurrency);
            if (!CostingSupport.IsValidCurrency(cur))
                return Result<CostingSettingsView>.Fail(Errors.Validation("Reporting currency must be a 3-letter ISO code."));
            if (!string.Equals(cur, row.ReportingCurrency, StringComparison.Ordinal))
            {
                var existingEntries = await store.ListCostEntriesAsync(ctx.OrgId, null, ct);
                if (existingEntries.Count > 0)
                    return Result<CostingSettingsView>.Fail(Errors.Conflict(
                        "Reporting currency cannot be changed once cost entries exist; historical cost snapshots and conversions stay in the existing reporting currency."));
            }
            row.ReportingCurrency = cur;
        }
        if (input.RevenueBasis is not null)
        {
            var basis = RevenueBases.All.FirstOrDefault(b => string.Equals(b, input.RevenueBasis.Trim(), StringComparison.OrdinalIgnoreCase));
            if (basis is null) return Result<CostingSettingsView>.Fail(Errors.Validation("Revenue basis must be ApprovedSellingPrice or IssuedInvoiceNet."));
            row.RevenueBasis = basis;
        }
        if (input.TargetGrossMarginPercent is < -1000m or > 100m)
            return Result<CostingSettingsView>.Fail(Errors.Validation("Target gross margin must be between 0 and 100."));
        if (input.TargetGrossMarginPercent is < 0m || input.TargetGrossMarginPercent > 100m)
            return Result<CostingSettingsView>.Fail(Errors.Validation("Target gross margin must be between 0 and 100."));
        if (input.LowMarginThresholdPercent is < 0m or > 100m)
            return Result<CostingSettingsView>.Fail(Errors.Validation("Low-margin threshold must be between 0 and 100."));
        if (input.VarianceTolerancePercent is < 0m or > 100m)
            return Result<CostingSettingsView>.Fail(Errors.Validation("Variance tolerance must be between 0 and 100."));
        if (input.TargetGrossMarginPercent.HasValue) row.TargetGrossMarginPercent = input.TargetGrossMarginPercent.Value;
        if (input.LowMarginThresholdPercent.HasValue) row.LowMarginThresholdPercent = input.LowMarginThresholdPercent.Value;
        if (input.VarianceTolerancePercent.HasValue) row.VarianceTolerancePercent = input.VarianceTolerancePercent.Value;
        if (row.LowMarginThresholdPercent > row.TargetGrossMarginPercent)
            return Result<CostingSettingsView>.Fail(Errors.Validation("Low-margin threshold cannot exceed target gross margin."));
        if (input.CostingEnabled.HasValue) row.CostingEnabled = input.CostingEnabled.Value;
        if (input.EstimatesEnabled.HasValue) row.EstimatesEnabled = input.EstimatesEnabled.Value;
        if (input.LaborCostingEnabled.HasValue) row.LaborCostingEnabled = input.LaborCostingEnabled.Value;
        if (input.EquipmentCostingEnabled.HasValue) row.EquipmentCostingEnabled = input.EquipmentCostingEnabled.Value;
        if (input.OverheadEnabled.HasValue) row.OverheadEnabled = input.OverheadEnabled.Value;
        if (input.AnalyticsEnabled.HasValue) row.AnalyticsEnabled = input.AnalyticsEnabled.Value;
        if (input.WipEnabled.HasValue) row.WipEnabled = input.WipEnabled.Value;
        if (input.RequireApprovedEstimateForFinalization.HasValue) row.RequireApprovedEstimateForFinalization = input.RequireApprovedEstimateForFinalization.Value;
        if (input.RequireProductionCompletionForFinalization.HasValue) row.RequireProductionCompletionForFinalization = input.RequireProductionCompletionForFinalization.Value;
        if (input.RequireFinalizationApproval.HasValue) row.RequireFinalizationApproval = input.RequireFinalizationApproval.Value;
        if (input.RequireOverheadAllocationForFinalization.HasValue) row.RequireOverheadAllocationForFinalization = input.RequireOverheadAllocationForFinalization.Value;
        var categories = await store.ListCategoriesAsync(ctx.OrgId, ct);
        if (input.RequiredCostCategories is not null)
        {
            var normalized = input.RequiredCostCategories
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim().ToUpperInvariant()).Distinct().ToList();
            var unknown = normalized.FirstOrDefault(c => categories.All(x => !string.Equals(x.Code, c, StringComparison.OrdinalIgnoreCase) || !x.IsActive));
            if (unknown is not null) return Result<CostingSettingsView>.Fail(Errors.Validation($"Required cost category '{unknown}' is not an active category."));
            row.RequiredCostCategoriesJson = CostingSupport.SerializeStringList(normalized);
        }
        if (input.MaterialCategoryRules is not null)
        {
            var clean = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in input.MaterialCategoryRules)
            {
                if (string.IsNullOrWhiteSpace(key) || key.Trim().Length > 80)
                    return Result<CostingSettingsView>.Fail(Errors.Validation("Material category rule keys must be 1-80 characters."));
                var code = (value ?? string.Empty).Trim().ToUpperInvariant();
                if (categories.All(c => !string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase) || !c.IsActive))
                    return Result<CostingSettingsView>.Fail(Errors.Validation($"Material category rule target '{code}' is not an active cost category."));
                clean[key.Trim()] = code;
            }
            row.MaterialCategoryRulesJson = CostingSupport.SerializeStringMap(clean);
        }
        row.UpdatedAtUtc = clock.UtcNow;
        row.UpdatedByMembershipId = ctx.MembershipId;
        await store.UpdateSettingsAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostingSettingsView>.Fail(Errors.Conflict("Costing settings changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.settings.updated",
            "costing-settings", ctx.OrgId, $"reporting={row.ReportingCurrency};revenueBasis={row.RevenueBasis};target={row.TargetGrossMarginPercent}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.settings.updated", null, "costing-settings", ctx.OrgId,
            $"reporting={row.ReportingCurrency};revenueBasis={row.RevenueBasis}", ct);
        return Result<CostingSettingsView>.Ok(ToSettingsView(row));
    }

    public static CostingSettingsView ToSettingsView(CostingSettings s) => new(
        s.ReportingCurrency, s.RevenueBasis, s.TargetGrossMarginPercent, s.LowMarginThresholdPercent,
        s.VarianceTolerancePercent, s.CostingEnabled, s.EstimatesEnabled, s.LaborCostingEnabled,
        s.EquipmentCostingEnabled, s.OverheadEnabled, s.AnalyticsEnabled, s.WipEnabled,
        s.RequireApprovedEstimateForFinalization, s.RequireProductionCompletionForFinalization,
        s.RequireFinalizationApproval, s.RequireOverheadAllocationForFinalization,
        CostingSupport.ParseStringList(s.RequiredCostCategoriesJson),
        CostingSupport.ParseStringMap(s.MaterialCategoryRulesJson),
        s.UpdatedAtUtc, RowVersionCodec.ToToken(s.RowVersion));

    private static CostCategoryView ToCategoryView(CostCategory c) => new(
        c.CategoryId, c.Code, c.Name, c.Description, c.Classification, c.Kind, c.CostBehavior,
        c.DefaultAllocationMethod, c.IsActive, c.IsSystemDefault, c.EffectiveFrom, c.EffectiveTo,
        c.SortOrder, c.UpdatedAtUtc, RowVersionCodec.ToToken(c.RowVersion));

    public async Task<Result<IReadOnlyList<CostCategoryView>>> ListCategoriesAsync(
        MembershipContext ctx, bool activeOnly = false, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.settings.manage")) return Result<IReadOnlyList<CostCategoryView>>.Fail(Errors.Forbidden());
        var foundation = await EnsureFoundationAsync(ctx, ct);
        var rows = await store.ListCategoriesAsync(ctx.OrgId, ct);
        var filtered = activeOnly ? rows.Where(c => c.IsActive).ToList() : rows;
        return Result<IReadOnlyList<CostCategoryView>>.Ok(filtered.OrderBy(c => c.SortOrder).ThenBy(c => c.Code).Select(ToCategoryView).ToList());
    }

    public async Task<Result<CostCategoryView>> CreateCategoryAsync(
        MembershipContext ctx, CostCategoryInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.settings.manage")) return Result<CostCategoryView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostCategoryView>.Fail(foundation.Error);
        var code = CostingSupport.Trim(input.Code).ToUpperInvariant();
        if (!CodeRegex().IsMatch(code))
            return Result<CostCategoryView>.Fail(Errors.Validation("Category code must be 2-40 uppercase letters, digits, hyphen or underscore."));
        var name = CostingSupport.Trim(input.Name);
        if (name.Length is < 2 or > 120) return Result<CostCategoryView>.Fail(Errors.Validation("Category name must be 2-120 characters."));
        if (input.Description is { Length: > 1000 }) return Result<CostCategoryView>.Fail(Errors.Validation("Description is limited to 1000 characters."));
        var classification = CostClassifications.All.FirstOrDefault(c => string.Equals(c, input.Classification?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (classification is null) return Result<CostCategoryView>.Fail(Errors.Validation("Classification must be Direct or Indirect."));
        var kind = CostCategoryKinds.All.FirstOrDefault(k => string.Equals(k, input.Kind?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (kind is null) return Result<CostCategoryView>.Fail(Errors.Validation("Unknown cost category kind."));
        if (classification == CostClassifications.Indirect && kind != CostCategoryKinds.Overhead)
            return Result<CostCategoryView>.Fail(Errors.Validation("Indirect categories must use the Overhead kind."));
        if (classification == CostClassifications.Direct && kind == CostCategoryKinds.Overhead)
            return Result<CostCategoryView>.Fail(Errors.Validation("Overhead categories must be classified Indirect."));
        var behavior = CostBehaviors.All.FirstOrDefault(b => string.Equals(b, input.CostBehavior?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (behavior is null) return Result<CostCategoryView>.Fail(Errors.Validation("Cost behavior must be Variable, Fixed or SemiVariable."));
        var allocation = CostAllocationMethods.All.FirstOrDefault(a => string.Equals(a, input.DefaultAllocationMethod?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? CostAllocationMethods.Direct;
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var effectiveFrom = input.EffectiveFrom ?? today;
        if (input.EffectiveTo is { } to && to < effectiveFrom)
            return Result<CostCategoryView>.Fail(Errors.Validation("Effective end cannot precede effective start."));
        if (await store.GetCategoryByCodeAsync(ctx.OrgId, code, ct) is not null)
            return Result<CostCategoryView>.Fail(Errors.Conflict($"Cost category code '{code}' already exists."));
        var row = new CostCategory
        {
            CategoryId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            Description = CostingSupport.BlankToNull(input.Description), Classification = classification,
            Kind = kind, CostBehavior = behavior, DefaultAllocationMethod = allocation,
            IsActive = input.IsActive ?? true, IsSystemDefault = false, EffectiveFrom = effectiveFrom,
            EffectiveTo = input.EffectiveTo, SortOrder = input.SortOrder ?? 100,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddCategoryAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.category.created",
            "cost-category", row.CategoryId, $"{row.Code}:{row.Kind}:{row.Classification}", null, ct);
        return Result<CostCategoryView>.Ok(ToCategoryView(row));
    }

    public async Task<Result<CostCategoryView>> UpdateCategoryAsync(
        MembershipContext ctx, Guid categoryId, CostCategoryInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.settings.manage")) return Result<CostCategoryView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostCategoryView>.Fail(foundation.Error);
        var row = await store.GetCategoryAsync(ctx.OrgId, categoryId, ct);
        if (row is null) return Result<CostCategoryView>.Fail(Errors.NotFound("cost-category", categoryId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CostCategoryView>.Fail(Errors.Conflict("Cost category changed concurrently; refresh and retry."));
        var code = CostingSupport.Trim(input.Code).ToUpperInvariant();
        if (!string.Equals(code, row.Code, StringComparison.Ordinal))
            return Result<CostCategoryView>.Fail(Errors.Validation("Category code is immutable once created."));
        var name = CostingSupport.Trim(input.Name);
        if (name.Length is < 2 or > 120) return Result<CostCategoryView>.Fail(Errors.Validation("Category name must be 2-120 characters."));
        if (input.Description is { Length: > 1000 }) return Result<CostCategoryView>.Fail(Errors.Validation("Description is limited to 1000 characters."));
        var classification = CostClassifications.All.FirstOrDefault(c => string.Equals(c, input.Classification?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (classification is null) return Result<CostCategoryView>.Fail(Errors.Validation("Classification must be Direct or Indirect."));
        var kind = CostCategoryKinds.All.FirstOrDefault(k => string.Equals(k, input.Kind?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (kind is null) return Result<CostCategoryView>.Fail(Errors.Validation("Unknown cost category kind."));
        if (classification == CostClassifications.Indirect && kind != CostCategoryKinds.Overhead)
            return Result<CostCategoryView>.Fail(Errors.Validation("Indirect categories must use the Overhead kind."));
        if (classification == CostClassifications.Direct && kind == CostCategoryKinds.Overhead)
            return Result<CostCategoryView>.Fail(Errors.Validation("Overhead categories must be classified Indirect."));
        var behavior = CostBehaviors.All.FirstOrDefault(b => string.Equals(b, input.CostBehavior?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (behavior is null) return Result<CostCategoryView>.Fail(Errors.Validation("Cost behavior must be Variable, Fixed or SemiVariable."));
        var allocation = CostAllocationMethods.All.FirstOrDefault(a => string.Equals(a, input.DefaultAllocationMethod?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? row.DefaultAllocationMethod;
        if (input.EffectiveTo is { } to && to < (input.EffectiveFrom ?? row.EffectiveFrom))
            return Result<CostCategoryView>.Fail(Errors.Validation("Effective end cannot precede effective start."));
        row.Name = name; row.Description = CostingSupport.BlankToNull(input.Description);
        row.Classification = classification; row.Kind = kind; row.CostBehavior = behavior;
        row.DefaultAllocationMethod = allocation;
        if (input.IsActive.HasValue) row.IsActive = input.IsActive.Value;
        if (input.EffectiveFrom.HasValue) row.EffectiveFrom = input.EffectiveFrom.Value;
        row.EffectiveTo = input.EffectiveTo;
        if (input.SortOrder.HasValue) row.SortOrder = input.SortOrder.Value;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateCategoryAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostCategoryView>.Fail(Errors.Conflict("Cost category changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.category.updated",
            "cost-category", row.CategoryId, $"{row.Code};active={row.IsActive}", null, ct);
        return Result<CostCategoryView>.Ok(ToCategoryView(row));
    }

    // ---- Policies ----
    private static IReadOnlyList<string> PolicySourceList(CostPolicy p) => CostingSupport.ParseStringList(p.RequiredSourceDataJson);

    private static CostPolicyView ToPolicyView(CostPolicy p, IReadOnlyDictionary<Guid, string> names) => new(
        p.PolicyId, p.Code, p.Name, p.Description, p.Version, p.Status, p.CostingMethod,
        p.RoundingPolicy, p.VarianceThresholdPercent, PolicySourceList(p), p.ChangeReason,
        p.EffectiveFrom, p.EffectiveTo, p.ApprovedByMembershipId,
        p.ApprovedByMembershipId is { } ab && names.TryGetValue(ab, out var an) ? an : null,
        p.ApprovedAtUtc, p.SubmittedAtUtc, p.PublishedAtUtc, p.CreatedByMembershipId,
        names.TryGetValue(p.CreatedByMembershipId, out var cn) ? cn : null,
        p.CreatedAtUtc, p.UpdatedAtUtc, RowVersionCodec.ToToken(p.RowVersion));

    private static Error? ValidatePolicyFields(CostPolicyInput input, bool requireCode)
    {
        if (requireCode)
        {
            var code = CostingSupport.Trim(input.Code).ToUpperInvariant();
            if (!CodeRegex().IsMatch(code)) return Errors.Validation("Policy code must be 2-40 uppercase letters, digits, hyphen or underscore.");
        }
        var name = CostingSupport.Trim(input.Name);
        if (name.Length is < 2 or > 160) return Errors.Validation("Policy name must be 2-160 characters.");
        if (input.Description is { Length: > 2000 }) return Errors.Validation("Description is limited to 2000 characters.");
        if (input.VarianceThresholdPercent is < 0m or > 100m) return Errors.Validation("Variance threshold must be between 0 and 100.");
        if (input.EffectiveTo is { } to && input.EffectiveFrom is { } from && to < from)
            return Errors.Validation("Effective end cannot precede effective start.");
        return null;
    }

    private async Task<CostPolicy> EnsureDefaultPolicyAsync(MembershipContext ctx, CancellationToken ct)
    {
        var all = await store.ListPoliciesAsync(ctx.OrgId, null, ct);
        if (all.Count > 0) return all.OrderByDescending(p => p.PublishedAtUtc ?? p.CreatedAtUtc).First();
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var row = new CostPolicy
        {
            PolicyId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = "STANDARD", Name = "Standard actual costing",
            Description = "Default organization costing policy: actual direct cost, explicit overhead policy, reporting-currency conversion with historical snapshots.",
            Version = 1, Status = CostingStatuses.Published, CostingMethod = "Actual", RoundingPolicy = "AwayFromZero4",
            VarianceThresholdPercent = 5m, RequiredSourceDataJson = "[]", EffectiveFrom = today,
            ApprovedByMembershipId = ctx.MembershipId, ApprovedAtUtc = now, SubmittedAtUtc = now,
            PublishedAtUtc = now, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddPolicyAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            var reload = await store.ListPoliciesAsync(ctx.OrgId, null, ct);
            return reload.FirstOrDefault() ?? row;
        }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.policy.default-created",
            "cost-policy", row.PolicyId, "code=STANDARD;version=1;status=Published", null, ct);
        return row;
    }

    public async Task<Result<IReadOnlyList<CostPolicyView>>> ListPoliciesAsync(
        MembershipContext ctx, string? code = null, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.settings.manage")) return Result<IReadOnlyList<CostPolicyView>>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(ctx, ct);
        await EnsureDefaultPolicyAsync(ctx, ct);
        var rows = await store.ListPoliciesAsync(ctx.OrgId, CostingSupport.BlankToNull(code)?.ToUpperInvariant(), ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, rows.SelectMany(r => new[] { r.CreatedByMembershipId, r.ApprovedByMembershipId ?? Guid.Empty }).ToList(), ct);
        return Result<IReadOnlyList<CostPolicyView>>.Ok(rows.OrderBy(r => r.Code).ThenByDescending(r => r.Version).Select(r => ToPolicyView(r, names)).ToList());
    }

    public async Task<Result<CostPolicyView>> GetPolicyAsync(MembershipContext ctx, Guid policyId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.settings.manage")) return Result<CostPolicyView>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(ctx, ct);
        var row = await store.GetPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<CostPolicyView>.Fail(Errors.NotFound("cost-policy", policyId.ToString()));
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [row.CreatedByMembershipId, row.ApprovedByMembershipId ?? Guid.Empty], ct);
        return Result<CostPolicyView>.Ok(ToPolicyView(row, names));
    }

    public async Task<Result<IReadOnlyList<CostPolicyView>>> ListPolicyVersionsAsync(
        MembershipContext ctx, Guid policyId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.settings.manage")) return Result<IReadOnlyList<CostPolicyView>>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(ctx, ct);
        var row = await store.GetPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<IReadOnlyList<CostPolicyView>>.Fail(Errors.NotFound("cost-policy", policyId.ToString()));
        var rows = await store.ListPoliciesAsync(ctx.OrgId, row.Code, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, rows.SelectMany(r => new[] { r.CreatedByMembershipId, r.ApprovedByMembershipId ?? Guid.Empty }).ToList(), ct);
        return Result<IReadOnlyList<CostPolicyView>>.Ok(rows.OrderByDescending(r => r.Version).Select(r => ToPolicyView(r, names)).ToList());
    }

    public async Task<Result<CostPolicyView>> CreatePolicyAsync(
        MembershipContext ctx, CostPolicyInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.policies.manage")) return Result<CostPolicyView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostPolicyView>.Fail(foundation.Error);
        var validation = ValidatePolicyFields(input, true);
        if (validation is not null) return Result<CostPolicyView>.Fail(validation);
        var code = CostingSupport.Trim(input.Code).ToUpperInvariant();
        var existing = await store.ListPoliciesAsync(ctx.OrgId, code, ct);
        if (existing.Count > 0)
            return Result<CostPolicyView>.Fail(Errors.Conflict($"Policy code '{code}' already exists; update it to create a new draft version."));
        var now = clock.UtcNow;
        var row = new CostPolicy
        {
            PolicyId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = CostingSupport.Trim(input.Name),
            Description = CostingSupport.BlankToNull(input.Description), Version = 1, Status = CostingStatuses.Draft,
            CostingMethod = "Actual", RoundingPolicy = "AwayFromZero4",
            VarianceThresholdPercent = input.VarianceThresholdPercent ?? foundation.Value.VarianceTolerancePercent,
            RequiredSourceDataJson = CostingSupport.SerializeStringList(input.RequiredSourceData ?? []),
            ChangeReason = CostingSupport.BlankToNull(input.ChangeReason),
            EffectiveFrom = input.EffectiveFrom ?? DateOnly.FromDateTime(now.UtcDateTime),
            EffectiveTo = input.EffectiveTo, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddPolicyAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.policy.created",
            "cost-policy", row.PolicyId, $"{row.Code};v{row.Version}", null, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<CostPolicyView>.Ok(ToPolicyView(row, names));
    }

    public async Task<Result<CostPolicyView>> UpdatePolicyAsync(
        MembershipContext ctx, Guid policyId, CostPolicyInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.policies.manage")) return Result<CostPolicyView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostPolicyView>.Fail(foundation.Error);
        var row = await store.GetPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<CostPolicyView>.Fail(Errors.NotFound("cost-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CostPolicyView>.Fail(Errors.Conflict("Cost policy changed concurrently; refresh and retry."));
        var validation = ValidatePolicyFields(input, false);
        if (validation is not null) return Result<CostPolicyView>.Fail(validation);
        var now = clock.UtcNow;
        var sources = input.RequiredSourceData is null ? row.RequiredSourceDataJson : CostingSupport.SerializeStringList(input.RequiredSourceData);
        if (row.Status == CostingStatuses.Draft)
        {
            row.Name = CostingSupport.Trim(input.Name);
            row.Description = CostingSupport.BlankToNull(input.Description);
            row.VarianceThresholdPercent = input.VarianceThresholdPercent ?? row.VarianceThresholdPercent;
            row.RequiredSourceDataJson = sources;
            row.ChangeReason = CostingSupport.BlankToNull(input.ChangeReason) ?? row.ChangeReason;
            if (input.EffectiveFrom.HasValue) row.EffectiveFrom = input.EffectiveFrom.Value;
            row.EffectiveTo = input.EffectiveTo;
            row.UpdatedAtUtc = now;
            await store.UpdatePolicyAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.policy.draft-updated",
                "cost-policy", row.PolicyId, $"{row.Code};v{row.Version}", row.ChangeReason, ct);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(input.ChangeReason) || input.ChangeReason.Trim().Length < 3)
                return Result<CostPolicyView>.Fail(Errors.Validation("A change reason of at least 3 characters is required when revising a non-draft policy."));
            var all = await store.ListPoliciesAsync(ctx.OrgId, row.Code, ct);
            var max = all.Max(p => p.Version);
            var next = new CostPolicy
            {
                PolicyId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = row.Code, Name = CostingSupport.Trim(input.Name),
                Description = CostingSupport.BlankToNull(input.Description), Version = max + 1, Status = CostingStatuses.Draft,
                CostingMethod = row.CostingMethod, RoundingPolicy = row.RoundingPolicy,
                VarianceThresholdPercent = input.VarianceThresholdPercent ?? row.VarianceThresholdPercent,
                RequiredSourceDataJson = sources, ChangeReason = CostingSupport.Trim(input.ChangeReason),
                EffectiveFrom = input.EffectiveFrom ?? row.EffectiveFrom, EffectiveTo = input.EffectiveTo,
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await store.AddPolicyAsync(next, ct);
            await uow.SaveChangesAsync(ct);
            await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.policy.revised",
                "cost-policy", next.PolicyId, $"{next.Code};v{next.Version}", next.ChangeReason, ct);
            row = next;
        }
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [row.CreatedByMembershipId, row.ApprovedByMembershipId ?? Guid.Empty], ct);
        return Result<CostPolicyView>.Ok(ToPolicyView(row, names));
    }

    public async Task<Result<CostPolicyView>> SubmitPolicyAsync(
        MembershipContext ctx, Guid policyId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.policies.manage")) return Result<CostPolicyView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostPolicyView>.Fail(foundation.Error);
        var row = await store.GetPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<CostPolicyView>.Fail(Errors.NotFound("cost-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CostPolicyView>.Fail(Errors.Conflict("Cost policy changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Draft) return Result<CostPolicyView>.Fail(Errors.Conflict($"Only Draft policies can be submitted (current: {row.Status})."));
        row.Status = CostingStatuses.Submitted; row.SubmittedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdatePolicyAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostPolicyView>.Fail(Errors.Conflict("Cost policy changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.policy.submitted", "cost-policy", row.PolicyId, $"{row.Code};v{row.Version}", null, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [row.CreatedByMembershipId, row.ApprovedByMembershipId ?? Guid.Empty], ct);
        return Result<CostPolicyView>.Ok(ToPolicyView(row, names));
    }

    public async Task<Result<CostPolicyView>> ApprovePolicyAsync(
        MembershipContext ctx, Guid policyId, string? note, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.policies.approve")) return Result<CostPolicyView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostPolicyView>.Fail(foundation.Error);
        var row = await store.GetPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<CostPolicyView>.Fail(Errors.NotFound("cost-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CostPolicyView>.Fail(Errors.Conflict("Cost policy changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Submitted) return Result<CostPolicyView>.Fail(Errors.Conflict($"Only Submitted policies can be approved (current: {row.Status})."));
        if (row.CreatedByMembershipId == ctx.MembershipId)
            return Result<CostPolicyView>.Fail(Errors.Forbidden("Policy approval requires a different member than the policy creator."));
        row.Status = CostingStatuses.Approved; row.ApprovedByMembershipId = ctx.MembershipId;
        row.ApprovedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdatePolicyAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostPolicyView>.Fail(Errors.Conflict("Cost policy changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.policy.approved", "cost-policy", row.PolicyId, $"{row.Code};v{row.Version}", note, ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.policies.manage",
            NotificationEvents.CostingPolicyApproved, "cost-policy", row.PolicyId, null, ctx.MembershipId, null, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [row.CreatedByMembershipId, row.ApprovedByMembershipId ?? Guid.Empty], ct);
        return Result<CostPolicyView>.Ok(ToPolicyView(row, names));
    }

    public async Task<Result<CostPolicyView>> PublishPolicyAsync(
        MembershipContext ctx, Guid policyId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.policies.manage")) return Result<CostPolicyView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostPolicyView>.Fail(foundation.Error);
        var row = await store.GetPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<CostPolicyView>.Fail(Errors.NotFound("cost-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CostPolicyView>.Fail(Errors.Conflict("Cost policy changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Approved) return Result<CostPolicyView>.Fail(Errors.Conflict($"Only Approved policies can be published (current: {row.Status})."));
        var siblings = await store.ListPoliciesAsync(ctx.OrgId, row.Code, ct);
        var published = siblings.Where(p => p.Status == CostingStatuses.Published && p.PolicyId != row.PolicyId).ToList();
        foreach (var old in published)
        {
            if (row.EffectiveFrom <= old.EffectiveFrom && (old.EffectiveTo is null || row.EffectiveFrom <= old.EffectiveTo.Value))
                return Result<CostPolicyView>.Fail(Errors.Validation("New policy version effective date must be after the currently published version's effective date."));
            old.Status = CostingStatuses.Superseded;
            old.EffectiveTo = row.EffectiveFrom.AddDays(-1);
            old.UpdatedAtUtc = clock.UtcNow;
            await store.UpdatePolicyAsync(old, ct);
        }
        row.Status = CostingStatuses.Published; row.PublishedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdatePolicyAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostPolicyView>.Fail(Errors.Conflict("Cost policy changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.policy.published", "cost-policy", row.PolicyId, $"{row.Code};v{row.Version}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.policy.published", null, "cost-policy", row.PolicyId, $"{row.Code};v{row.Version}", ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [row.CreatedByMembershipId, row.ApprovedByMembershipId ?? Guid.Empty], ct);
        return Result<CostPolicyView>.Ok(ToPolicyView(row, names));
    }

    public async Task<Result<CostPolicyView>> RejectPolicyAsync(
        MembershipContext ctx, Guid policyId, string? note, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.policies.approve")) return Result<CostPolicyView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostPolicyView>.Fail(foundation.Error);
        var row = await store.GetPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<CostPolicyView>.Fail(Errors.NotFound("cost-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<CostPolicyView>.Fail(Errors.Conflict("Cost policy changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Submitted) return Result<CostPolicyView>.Fail(Errors.Conflict("Only Submitted policies can be rejected."));
        var reason = CostingSupport.Trim(note);
        if (reason.Length < 3) return Result<CostPolicyView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
        row.Status = CostingStatuses.Rejected; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdatePolicyAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.policy.rejected", "cost-policy", row.PolicyId, $"{row.Code};v{row.Version}", reason, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [row.CreatedByMembershipId, row.ApprovedByMembershipId ?? Guid.Empty], ct);
        return Result<CostPolicyView>.Ok(ToPolicyView(row, names));
    }

    public async Task<CostPolicy?> GetActivePublishedPolicyAsync(Guid orgId, CancellationToken ct = default) =>
        await store.GetActivePublishedPolicyAsync(orgId, ct);

    public async Task<CostPolicy> EnsurePublishedPolicyAsync(Guid orgId, Guid actorMembershipId, CancellationToken ct = default)
    {
        var policy = await store.GetActivePublishedPolicyAsync(orgId, ct);
        if (policy is not null) return policy;
        var all = await store.ListPoliciesAsync(orgId, null, ct);
        if (all.Count > 0) return all.OrderByDescending(p => p.PublishedAtUtc ?? p.CreatedAtUtc).First();
        var now = clock.UtcNow;
        var row = new CostPolicy
        {
            PolicyId = Guid.NewGuid(), OrgId = orgId, Code = "STANDARD", Name = "Standard actual costing",
            Description = "Default organization costing policy.", Version = 1, Status = CostingStatuses.Published,
            CostingMethod = "Actual", RoundingPolicy = "AwayFromZero4", VarianceThresholdPercent = 5m,
            EffectiveFrom = DateOnly.FromDateTime(now.UtcDateTime), ApprovedByMembershipId = actorMembershipId,
            ApprovedAtUtc = now, SubmittedAtUtc = now, PublishedAtUtc = now,
            CreatedByMembershipId = actorMembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddPolicyAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            return (await store.GetActivePublishedPolicyAsync(orgId, ct))
                ?? (await store.ListPoliciesAsync(orgId, null, ct)).FirstOrDefault()
                ?? row;
        }
        return row;
    }

    // ---- Rates ----
    private static CostRateView ToRateView(CostRate r, IReadOnlyDictionary<Guid, string> memberNames, IReadOnlyDictionary<Guid, string> equipmentNames, IReadOnlyDictionary<Guid, string> workcenterNames)
    {
        string? resourceName = null;
        if (r.ResourceId is { } rid)
        {
            if (r.ScopeType == CostRateScopes.Technician) memberNames.TryGetValue(rid, out resourceName);
            else if (r.ScopeType == CostRateScopes.Equipment) equipmentNames.TryGetValue(rid, out resourceName);
            else if (r.ScopeType == CostRateScopes.Workcenter) workcenterNames.TryGetValue(rid, out resourceName);
        }
        return new CostRateView(
            r.RateId, r.Name, r.Description, r.RateType, r.ScopeType, r.ResourceId, resourceName,
            r.WorkcellId, r.CostCategoryCode, r.Amount, r.Currency, r.RateUnit, r.Version, r.Status,
            r.EffectiveFrom, r.EffectiveTo, r.SourceDocument, r.Notes, r.ApprovedByMembershipId,
            r.ApprovedByMembershipId is { } ab && memberNames.TryGetValue(ab, out var an) ? an : null,
            r.ApprovedAtUtc, r.PublishedAtUtc, r.CreatedByMembershipId,
            memberNames.TryGetValue(r.CreatedByMembershipId, out var cn) ? cn : null,
            r.CreatedAtUtc, r.UpdatedAtUtc, RowVersionCodec.ToToken(r.RowVersion));
    }

    private async Task<Result<CostRateView>> RateViewAsync(MembershipContext ctx, CostRate row, CancellationToken ct)
    {
        var memberNames = await reader.GetMemberNamesAsync(ctx.OrgId, [row.CreatedByMembershipId, row.ApprovedByMembershipId ?? Guid.Empty], ct);
        var equipmentNames = row.ScopeType == CostRateScopes.Equipment && row.ResourceId.HasValue
            ? await reader.GetEquipmentNamesAsync(ctx.OrgId, [row.ResourceId.Value], ct) : new Dictionary<Guid, string>();
        var workcenterNames = row.ScopeType == CostRateScopes.Workcenter && row.ResourceId.HasValue
            ? await reader.GetWorkcenterNamesAsync(ctx.OrgId, [row.ResourceId.Value], ct) : new Dictionary<Guid, string>();
        return Result<CostRateView>.Ok(ToRateView(row, memberNames, equipmentNames, workcenterNames));
    }

    private async Task<Error?> ValidateRateAsync(MembershipContext ctx, CostRateInput input, Guid? excludeRateId, CancellationToken ct)
    {
        var name = CostingSupport.Trim(input.Name);
        if (name.Length is < 2 or > 160) return Errors.Validation("Rate name must be 2-160 characters.");
        var type = CostRateTypes.All.FirstOrDefault(t => string.Equals(t, input.RateType?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (type is null) return Errors.Validation("Rate type must be Labor or Equipment.");
        var scope = CostRateScopes.All.FirstOrDefault(s => string.Equals(s, input.ScopeType?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (scope is null) return Errors.Validation("Rate scope must be Organization, Technician, Equipment or Workcenter.");
        if (scope == CostRateScopes.Organization && input.ResourceId.HasValue) return Errors.Validation("Organization-scope rate cannot carry a resource id.");
        if (scope != CostRateScopes.Organization && (input.ResourceId is null || input.ResourceId == Guid.Empty))
            return Errors.Validation($"{scope}-scope rate requires a resource id.");
        if (scope == CostRateScopes.Technician && type != CostRateTypes.Labor)
            return Errors.Validation("Technician-scope rates apply to labor only.");
        if (scope == CostRateScopes.Equipment && type != CostRateTypes.Equipment)
            return Errors.Validation("Equipment-scope rates apply to equipment usage only.");
        if (scope == CostRateScopes.Technician && !await reader.IsActiveMemberAsync(ctx.OrgId, input.ResourceId!.Value, ct))
            return Errors.Validation("Technician rate resource must be an active member of this organization.");
        if (scope == CostRateScopes.Equipment && await reader.GetEquipmentAsync(ctx.OrgId, input.ResourceId!.Value, ct) is null)
            return Errors.Validation("Equipment rate resource does not exist in this organization.");
        if (scope == CostRateScopes.Workcenter && await reader.GetWorkcenterAsync(ctx.OrgId, input.ResourceId!.Value, ct) is null)
            return Errors.Validation("Workcenter rate resource does not exist in this organization.");
        if (input.WorkcellId is { } wc && await reader.GetWorkcenterAsync(ctx.OrgId, wc, ct) is null)
            return Errors.Validation("Workcell does not exist in this organization.");
        if (input.RateType == CostRateTypes.Labor && input.CostCategoryCode is { Length: > 0 })
            return Errors.Validation("Labor rates do not carry a cost category; the labor entry category selects the cost category.");
        if (input.CostCategoryCode is { Length: > 40 } || (input.CostCategoryCode is not null && input.CostCategoryCode.Trim().Length > 0
            && await store.GetCategoryByCodeAsync(ctx.OrgId, input.CostCategoryCode.Trim().ToUpperInvariant(), ct) is null))
            return Errors.Validation("Cost category code does not exist.");
        if (input.Amount <= 0m || input.Amount > 999_999_999m) return Errors.Validation("Rate amount must be positive and within range.");
        if ((decimal.GetBits(input.Amount)[3] >> 16 & 0xFF) > 6) return Errors.Validation("Rate supports at most 6 decimal places.");
        if (!CostingSupport.IsValidCurrency(input.Currency)) return Errors.Validation("Rate currency must be a 3-letter ISO code.");
        var unit = CostRateUnits.All.FirstOrDefault(u => string.Equals(u, input.RateUnit?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (unit is null) return Errors.Validation("Rate unit must be hour or minute.");
        if (input.EffectiveTo is { } to && to < input.EffectiveFrom) return Errors.Validation("Effective end cannot precede effective start.");
        var source = CostingSupport.Trim(input.SourceDocument);
        if (source.Length is < 3 or > 500) return Errors.Validation("Source document/reference of 3-500 characters is required.");
        if (input.Notes is { Length: > 1000 }) return Errors.Validation("Notes are limited to 1000 characters.");
        return null;
    }

    public async Task<Result<IReadOnlyList<CostRateView>>> ListRatesAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.rates.manage")) return Result<IReadOnlyList<CostRateView>>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(ctx, ct);
        var rows = await store.ListRatesAsync(ctx.OrgId, ct);
        var memberIds = rows.SelectMany(r => new[] { r.CreatedByMembershipId, r.ApprovedByMembershipId ?? Guid.Empty, r.ScopeType == CostRateScopes.Technician ? r.ResourceId ?? Guid.Empty : Guid.Empty }).ToList();
        var equipmentIds = rows.Where(r => r.ScopeType == CostRateScopes.Equipment && r.ResourceId.HasValue).Select(r => r.ResourceId!.Value).ToList();
        var workcenterIds = rows.Where(r => r.ScopeType == CostRateScopes.Workcenter && r.ResourceId.HasValue).Select(r => r.ResourceId!.Value)
            .Concat(rows.Where(r => r.WorkcellId.HasValue).Select(r => r.WorkcellId!.Value)).ToList();
        var memberNames = await reader.GetMemberNamesAsync(ctx.OrgId, memberIds, ct);
        var equipmentNames = await reader.GetEquipmentNamesAsync(ctx.OrgId, equipmentIds, ct);
        var workcenterNames = await reader.GetWorkcenterNamesAsync(ctx.OrgId, workcenterIds, ct);
        return Result<IReadOnlyList<CostRateView>>.Ok(rows.OrderBy(r => r.RateType).ThenBy(r => r.ScopeType).ThenBy(r => r.Name).ThenByDescending(r => r.Version)
            .Select(r => ToRateView(r, memberNames, equipmentNames, workcenterNames)).ToList());
    }

    public async Task<Result<CostRateView>> GetRateAsync(MembershipContext ctx, Guid rateId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.rates.manage")) return Result<CostRateView>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(ctx, ct);
        var row = await store.GetRateAsync(ctx.OrgId, rateId, ct);
        return row is null ? Result<CostRateView>.Fail(Errors.NotFound("cost-rate", rateId.ToString()))
            : await RateViewAsync(ctx, row, ct);
    }

    public async Task<Result<CostRateView>> CreateRateAsync(MembershipContext ctx, CostRateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.rates.manage")) return Result<CostRateView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostRateView>.Fail(foundation.Error);
        var error = await ValidateRateAsync(ctx, input, null, ct);
        if (error is not null) return Result<CostRateView>.Fail(error);
        var type = CostRateTypes.All.First(t => string.Equals(t, input.RateType.Trim(), StringComparison.OrdinalIgnoreCase));
        var scope = CostRateScopes.All.First(s => string.Equals(s, input.ScopeType.Trim(), StringComparison.OrdinalIgnoreCase));
        var resourceId = scope == CostRateScopes.Organization ? (Guid?)null : input.ResourceId;
        var now = clock.UtcNow;
        var row = new CostRate
        {
            RateId = Guid.NewGuid(), OrgId = ctx.OrgId, Name = CostingSupport.Trim(input.Name),
            Description = CostingSupport.BlankToNull(input.Description), RateType = type, ScopeType = scope,
            ResourceId = resourceId, WorkcellId = input.WorkcellId,
            CostCategoryCode = CostingSupport.BlankToNull(input.CostCategoryCode)?.ToUpperInvariant(),
            Amount = CostingSupport.Round6(input.Amount), Currency = CostingSupport.NormalizeCurrency(input.Currency),
            RateUnit = CostRateUnits.All.First(u => string.Equals(u, input.RateUnit.Trim(), StringComparison.OrdinalIgnoreCase)),
            Version = await store.MaxRateVersionAsync(ctx.OrgId, type, scope, resourceId, ct) + 1,
            Status = CostingStatuses.Draft, EffectiveFrom = input.EffectiveFrom, EffectiveTo = input.EffectiveTo,
            SourceDocument = CostingSupport.Trim(input.SourceDocument), Notes = CostingSupport.BlankToNull(input.Notes),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddRateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.rate.created", "cost-rate", row.RateId,
            $"{row.RateType};{row.ScopeType};v{row.Version};amount={row.Amount};currency={row.Currency}", null, ct);
        return await RateViewAsync(ctx, row, ct);
    }

    public async Task<Result<CostRateView>> UpdateRateAsync(MembershipContext ctx, Guid rateId, CostRateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.rates.manage")) return Result<CostRateView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostRateView>.Fail(foundation.Error);
        var row = await store.GetRateAsync(ctx.OrgId, rateId, ct);
        if (row is null) return Result<CostRateView>.Fail(Errors.NotFound("cost-rate", rateId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Draft)
            return Result<CostRateView>.Fail(Errors.Conflict("Only Draft rates can be edited; create a new version for changes."));
        var error = await ValidateRateAsync(ctx, input, rateId, ct);
        if (error is not null) return Result<CostRateView>.Fail(error);
        var type = CostRateTypes.All.First(t => string.Equals(t, input.RateType.Trim(), StringComparison.OrdinalIgnoreCase));
        var scope = CostRateScopes.All.First(s => string.Equals(s, input.ScopeType.Trim(), StringComparison.OrdinalIgnoreCase));
        row.Name = CostingSupport.Trim(input.Name); row.Description = CostingSupport.BlankToNull(input.Description);
        row.RateType = type; row.ScopeType = scope; row.ResourceId = scope == CostRateScopes.Organization ? null : input.ResourceId;
        row.WorkcellId = input.WorkcellId; row.CostCategoryCode = CostingSupport.BlankToNull(input.CostCategoryCode)?.ToUpperInvariant();
        row.Amount = CostingSupport.Round6(input.Amount); row.Currency = CostingSupport.NormalizeCurrency(input.Currency);
        row.RateUnit = CostRateUnits.All.First(u => string.Equals(u, input.RateUnit.Trim(), StringComparison.OrdinalIgnoreCase));
        row.EffectiveFrom = input.EffectiveFrom; row.EffectiveTo = input.EffectiveTo;
        row.SourceDocument = CostingSupport.Trim(input.SourceDocument); row.Notes = CostingSupport.BlankToNull(input.Notes);
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.rate.updated", "cost-rate", row.RateId, $"v{row.Version};amount={row.Amount}", null, ct);
        return await RateViewAsync(ctx, row, ct);
    }

    public async Task<Result<CostRateView>> SubmitRateAsync(MembershipContext ctx, Guid rateId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.rates.manage")) return Result<CostRateView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostRateView>.Fail(foundation.Error);
        var row = await store.GetRateAsync(ctx.OrgId, rateId, ct);
        if (row is null) return Result<CostRateView>.Fail(Errors.NotFound("cost-rate", rateId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion)) return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Draft) return Result<CostRateView>.Fail(Errors.Conflict($"Only Draft rates can be submitted (current: {row.Status})."));
        row.Status = CostingStatuses.Submitted; row.SubmittedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.rate.submitted", "cost-rate", row.RateId, $"v{row.Version}", null, ct);
        return await RateViewAsync(ctx, row, ct);
    }

    public async Task<Result<CostRateView>> ApproveRateAsync(MembershipContext ctx, Guid rateId, string? note, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.rates.approve")) return Result<CostRateView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostRateView>.Fail(foundation.Error);
        var row = await store.GetRateAsync(ctx.OrgId, rateId, ct);
        if (row is null) return Result<CostRateView>.Fail(Errors.NotFound("cost-rate", rateId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion)) return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Submitted) return Result<CostRateView>.Fail(Errors.Conflict($"Only Submitted rates can be approved (current: {row.Status})."));
        if (row.CreatedByMembershipId == ctx.MembershipId)
            return Result<CostRateView>.Fail(Errors.Forbidden("Rate approval requires a different member than the rate creator."));
        row.Status = CostingStatuses.Approved; row.ApprovedByMembershipId = ctx.MembershipId;
        row.ApprovedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.rate.approved", "cost-rate", row.RateId, $"v{row.Version}", note, ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.rates.manage",
            NotificationEvents.CostingRateApproved, "cost-rate", row.RateId, null, ctx.MembershipId, null, ct);
        return await RateViewAsync(ctx, row, ct);
    }

    public async Task<Result<CostRateView>> PublishRateAsync(MembershipContext ctx, Guid rateId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.rates.manage")) return Result<CostRateView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostRateView>.Fail(foundation.Error);
        var row = await store.GetRateAsync(ctx.OrgId, rateId, ct);
        if (row is null) return Result<CostRateView>.Fail(Errors.NotFound("cost-rate", rateId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion)) return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Approved) return Result<CostRateView>.Fail(Errors.Conflict($"Only Approved rates can be published (current: {row.Status})."));
        var overlaps = await store.FindOverlappingRatesAsync(ctx.OrgId, row.RateType, row.ScopeType, row.ResourceId,
            row.EffectiveFrom, row.EffectiveTo, row.RateId, ct);
        if (overlaps.Count > 0)
            return Result<CostRateView>.Fail(Errors.Conflict("The effective window overlaps an already published rate for the same resource. Close the prior rate's effective window by publishing a replacement starting after it ends."));
        row.Status = CostingStatuses.Published; row.PublishedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.rate.published", "cost-rate", row.RateId, $"v{row.Version};effective={row.EffectiveFrom:yyyy-MM-dd}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.rate.published", null, "cost-rate", row.RateId, $"{row.RateType};{row.ScopeType};v{row.Version}", ct);
        return await RateViewAsync(ctx, row, ct);
    }

    public async Task<Result<CostRateView>> RejectRateAsync(MembershipContext ctx, Guid rateId, string? note, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.rates.approve")) return Result<CostRateView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<CostRateView>.Fail(foundation.Error);
        var row = await store.GetRateAsync(ctx.OrgId, rateId, ct);
        if (row is null) return Result<CostRateView>.Fail(Errors.NotFound("cost-rate", rateId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion)) return Result<CostRateView>.Fail(Errors.Conflict("Cost rate changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Submitted) return Result<CostRateView>.Fail(Errors.Conflict("Only Submitted rates can be rejected."));
        var reason = CostingSupport.Trim(note);
        if (reason.Length < 3) return Result<CostRateView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
        row.Status = CostingStatuses.Rejected; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateRateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.rate.rejected", "cost-rate", row.RateId, $"v{row.Version}", reason, ct);
        return await RateViewAsync(ctx, row, ct);
    }

    // ---- Exchange rates ----
    private static ExchangeRateView ToExchangeRateView(ExchangeRate r, IReadOnlyDictionary<Guid, string> names) => new(
        r.ExchangeRateId, r.FromCurrency, r.ToCurrency, r.Rate, r.EffectiveDate, r.Source, r.Notes,
        r.Version, r.Status, r.CreatedByMembershipId,
        names.TryGetValue(r.CreatedByMembershipId, out var n) ? n : null, r.CreatedAtUtc,
        RowVersionCodec.ToToken(r.RowVersion));

    public async Task<Result<IReadOnlyList<ExchangeRateView>>> ListExchangeRatesAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.rates.manage")) return Result<IReadOnlyList<ExchangeRateView>>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(ctx, ct);
        var rows = await store.ListExchangeRatesAsync(ctx.OrgId, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, rows.Select(r => r.CreatedByMembershipId).ToList(), ct);
        return Result<IReadOnlyList<ExchangeRateView>>.Ok(rows.OrderBy(r => r.FromCurrency).ThenBy(r => r.ToCurrency).ThenByDescending(r => r.EffectiveDate).ThenByDescending(r => r.Version)
            .Select(r => ToExchangeRateView(r, names)).ToList());
    }

    public async Task<Result<ExchangeRateView>> CreateExchangeRateAsync(MembershipContext ctx, ExchangeRateInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.rates.manage")) return Result<ExchangeRateView>.Fail(Errors.Forbidden());
        var foundation = await EnsureWritableFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<ExchangeRateView>.Fail(foundation.Error);
        var from = CostingSupport.NormalizeCurrency(input.FromCurrency);
        var to = CostingSupport.NormalizeCurrency(input.ToCurrency);
        if (!CostingSupport.IsValidCurrency(from) || !CostingSupport.IsValidCurrency(to))
            return Result<ExchangeRateView>.Fail(Errors.Validation("Both currencies must be 3-letter ISO codes."));
        if (from == to) return Result<ExchangeRateView>.Fail(Errors.Validation("Exchange rate requires two different currencies; same-currency conversion is always 1."));
        if (input.Rate <= 0m || input.Rate > 1_000_000_000m) return Result<ExchangeRateView>.Fail(Errors.Validation("Exchange rate must be positive and within range."));
        if ((decimal.GetBits(input.Rate)[3] >> 16 & 0xFF) > 10) return Result<ExchangeRateView>.Fail(Errors.Validation("Exchange rate supports at most 10 decimal places."));
        var source = CostingSupport.Trim(input.Source);
        if (source.Length is < 2 or > 200) return Result<ExchangeRateView>.Fail(Errors.Validation("Exchange-rate source of 2-200 characters is required."));
        if (input.Notes is { Length: > 1000 }) return Result<ExchangeRateView>.Fail(Errors.Validation("Notes are limited to 1000 characters."));
        var version = await store.NextExchangeRateVersionAsync(ctx.OrgId, from, to, input.EffectiveDate, ct);
        var row = new ExchangeRate
        {
            ExchangeRateId = Guid.NewGuid(), OrgId = ctx.OrgId, FromCurrency = from, ToCurrency = to,
            Rate = CostingSupport.Round10(input.Rate), EffectiveDate = input.EffectiveDate,
            Source = source, Notes = CostingSupport.BlankToNull(input.Notes), Version = version,
            Status = CostingStatuses.Approved, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddExchangeRateAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.exchange-rate.recorded", "exchange-rate", row.ExchangeRateId,
            $"{from}->{to};rate={row.Rate};effective={row.EffectiveDate:yyyy-MM-dd};source={source}", null, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, [ctx.MembershipId], ct);
        return Result<ExchangeRateView>.Ok(ToExchangeRateView(row, names));
    }
}
