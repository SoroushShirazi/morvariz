// Module 09: configurable versioned overhead allocation policies and period
// allocation runs. Allocation bases are derived only from approved labor,
// equipment usage, verified direct cost entries, recorded production operations
// and case volume. Pool amounts come from an explicit source expense or the
// policy's approved rate/formula; shares reconcile exactly to the pool.

using System.Data;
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

public sealed partial class CostOverheadService(
    ICostingStore store,
    ICostingSourceReader reader,
    IOrganizationStore orgs,
    CostingCatalogService catalog,
    CostEntryWriter writer,
    CostLedgerService ledger,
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

    private sealed record Foundation(CostingSettings Settings, IReadOnlyList<CostCategory> Categories, CostPolicy Policy);
    private async Task<Result<Foundation>> LoadFoundationAsync(MembershipContext ctx, CancellationToken ct)
    {
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var categories = await store.ListCategoriesAsync(ctx.OrgId, ct);
        var policy = await catalog.EnsurePublishedPolicyAsync(ctx.OrgId, ctx.MembershipId, ct);
        return Result<Foundation>.Ok(new Foundation(settings, categories, policy));
    }

    // ---- Policies ----
    private async Task<OverheadPolicyView> ToViewAsync(MembershipContext ctx, OverheadPolicy p, CancellationToken ct)
    {
        var category = await store.GetCategoryAsync(ctx.OrgId, p.CategoryId, ct);
        var names = await reader.GetMemberNamesAsync(ctx.OrgId,
            new[] { p.CreatedByMembershipId, p.ApprovedByMembershipId ?? Guid.Empty }, ct);
        return new OverheadPolicyView(
            p.PolicyId, p.Code, p.Name, p.Description, p.CategoryId, p.CategoryCode,
            category?.Name ?? p.CategoryCode, p.Classification, p.AllocationMethod, p.Rate,
            p.FormulaJson, p.Currency, p.SourceDocument, p.EffectiveFrom, p.EffectiveTo,
            p.Version, p.Status, p.ChangeReason, p.ApprovedByMembershipId,
            p.ApprovedByMembershipId is { } ab && names.TryGetValue(ab, out var abn) ? abn : null,
            p.ApprovedAtUtc, p.SubmittedAtUtc, p.PublishedAtUtc, p.CreatedByMembershipId,
            names.TryGetValue(p.CreatedByMembershipId, out var cn) ? cn : null,
            p.CreatedAtUtc, p.UpdatedAtUtc, RowVersionCodec.ToToken(p.RowVersion));
    }

    private async Task<Error?> ValidatePolicyAsync(MembershipContext ctx, OverheadPolicyInput input, CostingSettings settings, CancellationToken ct)
    {
        var code = CostingSupport.Trim(input.Code).ToUpperInvariant();
        if (!CodeRegex().IsMatch(code)) return Errors.Validation("Overhead policy code must be 2-40 uppercase letters, digits, hyphen or underscore.");
        var name = CostingSupport.Trim(input.Name);
        if (name.Length is < 2 or > 160) return Errors.Validation("Overhead policy name must be 2-160 characters.");
        if (input.Description is { Length: > 2000 }) return Errors.Validation("Description is limited to 2000 characters.");
        var category = await store.GetCategoryByCodeAsync(ctx.OrgId, CostingSupport.Trim(input.CategoryCode).ToUpperInvariant(), ct);
        if (category is null || !category.IsActive) return Errors.Validation("Overhead policy requires an active cost category.");
        if (category.Kind != CostCategoryKinds.Overhead || category.Classification != CostClassifications.Indirect)
            return Errors.Validation("Overhead policies must use an Indirect category with the Overhead kind.");
        var method = CostAllocationMethods.OverheadMethods.FirstOrDefault(m => string.Equals(m, input.AllocationMethod?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (method is null) return Errors.Validation("Overhead allocation method is invalid.");
        if (method == CostAllocationMethods.DeclarativeFormula)
        {
            if (string.IsNullOrWhiteSpace(input.FormulaJson)) return Errors.Validation("DeclarativeFormula requires a validated formula JSON definition.");
            if (input.FormulaJson.Length > 4000) return Errors.Validation("Formula definition is limited to 4000 characters.");
            var test = OverheadAllocationEngine.Allocate(method, null, null, input.FormulaJson,
                [new OverheadBasisInput(Guid.NewGuid(), null, 1m, 1m, 1m, 1m, 1m)]);
            if (!test.Valid) return Errors.Validation(test.Error ?? "Formula definition is invalid.");
        }
        else if (input.Rate is null or <= 0m)
            return Errors.Validation("A positive approved overhead rate is required for non-formula allocation methods.");
        if (input.Rate is { } r)
        {
            if (r <= 0m || r > 999_999_999m) return Errors.Validation("Overhead rate must be positive and within range.");
            if ((decimal.GetBits(r)[3] >> 16 & 0xFF) > 6) return Errors.Validation("Overhead rate supports at most 6 decimal places.");
            if (method == CostAllocationMethods.DirectCost && r > 100m) return Errors.Validation("DirectCost overhead rate is a percentage between 0 and 100.");
        }
        var currency = CostingSupport.NormalizeCurrency(input.Currency);
        if (!CostingSupport.IsValidCurrency(currency)) return Errors.Validation("Currency must be a 3-letter ISO code.");
        if (currency != settings.ReportingCurrency)
            return Errors.Validation($"Overhead policy currency must match the reporting currency {settings.ReportingCurrency}.");
        var source = CostingSupport.Trim(input.SourceDocument);
        if (source.Length is < 3 or > 500) return Errors.Validation("Source document/reference of 3-500 characters is required.");
        var effectiveFrom = input.EffectiveFrom ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (input.EffectiveTo is { } to && to < effectiveFrom) return Errors.Validation("Effective end cannot precede effective start.");
        return null;
    }

    public async Task<Result<IReadOnlyList<OverheadPolicyView>>> ListPoliciesAsync(
        MembershipContext ctx, string? code = null, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.overhead.manage")) return Result<IReadOnlyList<OverheadPolicyView>>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var rows = await store.ListOverheadPoliciesAsync(ctx.OrgId, CostingSupport.BlankToNull(code)?.ToUpperInvariant(), ct);
        var result = new List<OverheadPolicyView>();
        foreach (var row in rows.OrderBy(r => r.Code).ThenByDescending(r => r.Version)) result.Add(await ToViewAsync(ctx, row, ct));
        return Result<IReadOnlyList<OverheadPolicyView>>.Ok(result);
    }

    public async Task<Result<OverheadPolicyView>> GetPolicyAsync(MembershipContext ctx, Guid policyId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.overhead.manage")) return Result<OverheadPolicyView>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var row = await store.GetOverheadPolicyAsync(ctx.OrgId, policyId, ct);
        return row is null ? Result<OverheadPolicyView>.Fail(Errors.NotFound("overhead-policy", policyId.ToString()))
            : Result<OverheadPolicyView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<IReadOnlyList<OverheadPolicyView>>> ListPolicyVersionsAsync(MembershipContext ctx, Guid policyId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.overhead.manage")) return Result<IReadOnlyList<OverheadPolicyView>>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var row = await store.GetOverheadPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<IReadOnlyList<OverheadPolicyView>>.Fail(Errors.NotFound("overhead-policy", policyId.ToString()));
        var rows = await store.ListOverheadPoliciesAsync(ctx.OrgId, row.Code, ct);
        var result = new List<OverheadPolicyView>();
        foreach (var p in rows.OrderByDescending(r => r.Version)) result.Add(await ToViewAsync(ctx, p, ct));
        return Result<IReadOnlyList<OverheadPolicyView>>.Ok(result);
    }

    public async Task<Result<OverheadPolicyView>> CreatePolicyAsync(MembershipContext ctx, OverheadPolicyInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.overhead.manage")) return Result<OverheadPolicyView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<OverheadPolicyView>.Fail(active);
        var foundation = await LoadFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<OverheadPolicyView>.Fail(foundation.Error);
        if (!foundation.Value.Settings.CostingEnabled || !foundation.Value.Settings.OverheadEnabled)
            return Result<OverheadPolicyView>.Fail(Errors.Conflict("Overhead costing is disabled for this organization."));
        var error = await ValidatePolicyAsync(ctx, input, foundation.Value.Settings, ct);
        if (error is not null) return Result<OverheadPolicyView>.Fail(error);
        var code = CostingSupport.Trim(input.Code).ToUpperInvariant();
        if ((await store.ListOverheadPoliciesAsync(ctx.OrgId, code, ct)).Count > 0)
            return Result<OverheadPolicyView>.Fail(Errors.Conflict($"Overhead policy code '{code}' already exists; update it to create a new draft version."));
        var category = (await store.GetCategoryByCodeAsync(ctx.OrgId, CostingSupport.Trim(input.CategoryCode).ToUpperInvariant(), ct))!;
        var method = CostAllocationMethods.OverheadMethods.First(m => string.Equals(m, input.AllocationMethod!.Trim(), StringComparison.OrdinalIgnoreCase));
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var row = new OverheadPolicy
        {
            PolicyId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = CostingSupport.Trim(input.Name),
            Description = CostingSupport.BlankToNull(input.Description), CategoryId = category.CategoryId,
            CategoryCode = category.Code, Classification = category.Classification, AllocationMethod = method,
            Rate = input.Rate.HasValue ? CostingSupport.Round6(input.Rate.Value) : null,
            FormulaJson = CostingSupport.BlankToNull(input.FormulaJson),
            Currency = CostingSupport.NormalizeCurrency(input.Currency), SourceDocument = CostingSupport.Trim(input.SourceDocument),
            EffectiveFrom = input.EffectiveFrom ?? today, EffectiveTo = input.EffectiveTo,
            Version = 1, Status = CostingStatuses.Draft, ChangeReason = CostingSupport.BlankToNull(input.ChangeReason),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddOverheadPolicyAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead-policy.created", "overhead-policy", row.PolicyId,
            $"{row.Code};v{row.Version};method={row.AllocationMethod}", null, ct);
        return Result<OverheadPolicyView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<OverheadPolicyView>> UpdatePolicyAsync(
        MembershipContext ctx, Guid policyId, OverheadPolicyInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.overhead.manage")) return Result<OverheadPolicyView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<OverheadPolicyView>.Fail(active);
        var foundation = await LoadFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<OverheadPolicyView>.Fail(foundation.Error);
        var row = await store.GetOverheadPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<OverheadPolicyView>.Fail(Errors.NotFound("overhead-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<OverheadPolicyView>.Fail(Errors.Conflict("Overhead policy changed concurrently; refresh and retry."));
        var error = await ValidatePolicyAsync(ctx, input, foundation.Value.Settings, ct);
        if (error is not null) return Result<OverheadPolicyView>.Fail(error);
        var inputCode = CostingSupport.Trim(input.Code).ToUpperInvariant();
        if (!string.Equals(inputCode, row.Code, StringComparison.Ordinal))
            return Result<OverheadPolicyView>.Fail(Errors.Validation("Overhead policy code is immutable; update fields or create a new policy."));
        var category = (await store.GetCategoryByCodeAsync(ctx.OrgId, CostingSupport.Trim(input.CategoryCode).ToUpperInvariant(), ct))!;
        var method = CostAllocationMethods.OverheadMethods.First(m => string.Equals(m, input.AllocationMethod!.Trim(), StringComparison.OrdinalIgnoreCase));
        var now = clock.UtcNow;
        if (row.Status == CostingStatuses.Draft)
        {
            row.Name = CostingSupport.Trim(input.Name); row.Description = CostingSupport.BlankToNull(input.Description);
            row.CategoryId = category.CategoryId; row.CategoryCode = category.Code; row.Classification = category.Classification;
            row.AllocationMethod = method; row.Rate = input.Rate.HasValue ? CostingSupport.Round6(input.Rate.Value) : null;
            row.FormulaJson = CostingSupport.BlankToNull(input.FormulaJson); row.Currency = CostingSupport.NormalizeCurrency(input.Currency);
            row.SourceDocument = CostingSupport.Trim(input.SourceDocument); row.EffectiveFrom = input.EffectiveFrom ?? row.EffectiveFrom;
            row.EffectiveTo = input.EffectiveTo; row.ChangeReason = CostingSupport.BlankToNull(input.ChangeReason) ?? row.ChangeReason;
            row.UpdatedAtUtc = now;
            await store.UpdateOverheadPolicyAsync(row, ct);
            await uow.SaveChangesAsync(ct);
            await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead-policy.updated", "overhead-policy", row.PolicyId, $"v{row.Version}", row.ChangeReason, ct);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(input.ChangeReason) || input.ChangeReason.Trim().Length < 3)
                return Result<OverheadPolicyView>.Fail(Errors.Validation("A change reason of at least 3 characters is required when revising a non-draft overhead policy."));
            var siblings = await store.ListOverheadPoliciesAsync(ctx.OrgId, row.Code, ct);
            var next = new OverheadPolicy
            {
                PolicyId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = row.Code, Name = CostingSupport.Trim(input.Name),
                Description = CostingSupport.BlankToNull(input.Description), CategoryId = category.CategoryId,
                CategoryCode = category.Code, Classification = category.Classification, AllocationMethod = method,
                Rate = input.Rate.HasValue ? CostingSupport.Round6(input.Rate.Value) : null,
                FormulaJson = CostingSupport.BlankToNull(input.FormulaJson), Currency = CostingSupport.NormalizeCurrency(input.Currency),
                SourceDocument = CostingSupport.Trim(input.SourceDocument),
                EffectiveFrom = input.EffectiveFrom ?? row.EffectiveFrom, EffectiveTo = input.EffectiveTo,
                Version = siblings.Max(p => p.Version) + 1, Status = CostingStatuses.Draft,
                ChangeReason = CostingSupport.Trim(input.ChangeReason), CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = now, UpdatedAtUtc = now
            };
            await store.AddOverheadPolicyAsync(next, ct);
            await uow.SaveChangesAsync(ct);
            await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead-policy.revised", "overhead-policy", next.PolicyId, $"v{next.Version}", next.ChangeReason, ct);
            row = next;
        }
        return Result<OverheadPolicyView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<OverheadPolicyView>> SubmitPolicyAsync(MembershipContext ctx, Guid policyId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.overhead.manage")) return Result<OverheadPolicyView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<OverheadPolicyView>.Fail(active);
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var row = await store.GetOverheadPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<OverheadPolicyView>.Fail(Errors.NotFound("overhead-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion)) return Result<OverheadPolicyView>.Fail(Errors.Conflict("Overhead policy changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Draft) return Result<OverheadPolicyView>.Fail(Errors.Conflict($"Only Draft overhead policies can be submitted (current: {row.Status})."));
        row.Status = CostingStatuses.Submitted; row.SubmittedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateOverheadPolicyAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead-policy.submitted", "overhead-policy", row.PolicyId, $"v{row.Version}", null, ct);
        return Result<OverheadPolicyView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<OverheadPolicyView>> ApprovePolicyAsync(MembershipContext ctx, Guid policyId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.overhead.approve")) return Result<OverheadPolicyView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<OverheadPolicyView>.Fail(active);
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var row = await store.GetOverheadPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<OverheadPolicyView>.Fail(Errors.NotFound("overhead-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion)) return Result<OverheadPolicyView>.Fail(Errors.Conflict("Overhead policy changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Submitted) return Result<OverheadPolicyView>.Fail(Errors.Conflict($"Only Submitted overhead policies can be approved (current: {row.Status})."));
        if (row.CreatedByMembershipId == ctx.MembershipId) return Result<OverheadPolicyView>.Fail(Errors.Forbidden("Overhead policy approval requires a different member than the creator."));
        row.Status = CostingStatuses.Approved; row.ApprovedByMembershipId = ctx.MembershipId; row.ApprovedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateOverheadPolicyAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead-policy.approved", "overhead-policy", row.PolicyId, $"v{row.Version}", input.Note, ct);
        return Result<OverheadPolicyView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<OverheadPolicyView>> PublishPolicyAsync(MembershipContext ctx, Guid policyId, string? expectedRowVersion, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.overhead.manage")) return Result<OverheadPolicyView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<OverheadPolicyView>.Fail(active);
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var row = await store.GetOverheadPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<OverheadPolicyView>.Fail(Errors.NotFound("overhead-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion)) return Result<OverheadPolicyView>.Fail(Errors.Conflict("Overhead policy changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Approved) return Result<OverheadPolicyView>.Fail(Errors.Conflict($"Only Approved overhead policies can be published (current: {row.Status})."));
        var siblings = await store.ListOverheadPoliciesAsync(ctx.OrgId, row.Code, ct);
        foreach (var old in siblings.Where(p => p.Status == CostingStatuses.Published && p.PolicyId != row.PolicyId))
        {
            if (row.EffectiveFrom <= old.EffectiveFrom && (old.EffectiveTo is null || row.EffectiveFrom <= old.EffectiveTo.Value))
                return Result<OverheadPolicyView>.Fail(Errors.Validation("New overhead policy version effective date must be after the currently published version's effective date."));
            old.Status = CostingStatuses.Superseded; old.EffectiveTo = row.EffectiveFrom.AddDays(-1); old.UpdatedAtUtc = clock.UtcNow;
            await store.UpdateOverheadPolicyAsync(old, ct);
        }
        row.Status = CostingStatuses.Published; row.PublishedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateOverheadPolicyAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead-policy.published", "overhead-policy", row.PolicyId, $"v{row.Version}", null, ct);
        return Result<OverheadPolicyView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    public async Task<Result<OverheadPolicyView>> RejectPolicyAsync(MembershipContext ctx, Guid policyId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.overhead.approve")) return Result<OverheadPolicyView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<OverheadPolicyView>.Fail(active);
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var row = await store.GetOverheadPolicyAsync(ctx.OrgId, policyId, ct);
        if (row is null) return Result<OverheadPolicyView>.Fail(Errors.NotFound("overhead-policy", policyId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion)) return Result<OverheadPolicyView>.Fail(Errors.Conflict("Overhead policy changed concurrently; refresh and retry."));
        if (row.Status != CostingStatuses.Submitted) return Result<OverheadPolicyView>.Fail(Errors.Conflict("Only Submitted overhead policies can be rejected."));
        var note = CostingSupport.Trim(input.Note);
        if (note.Length < 3) return Result<OverheadPolicyView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
        row.Status = CostingStatuses.Rejected; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateOverheadPolicyAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead-policy.rejected", "overhead-policy", row.PolicyId, $"v{row.Version}", note, ct);
        return Result<OverheadPolicyView>.Ok(await ToViewAsync(ctx, row, ct));
    }

    // ---- Allocation runs ----
    private async Task<OverheadAllocationView> ToAllocationViewAsync(Guid orgId, OverheadAllocation a, IReadOnlyDictionary<Guid, string> caseNumbers, CancellationToken ct)
    {
        if (!caseNumbers.TryGetValue(a.CaseId ?? Guid.Empty, out var cn) && a.CaseId.HasValue)
        {
            var fact = await reader.GetCaseAsync(orgId, a.CaseId.Value, ct);
            cn = fact?.CaseNumber;
        }
        return new OverheadAllocationView(
            a.AllocationId, a.PolicyId, a.PolicyVersion, a.RunKey, a.CaseId,
            a.CaseId.HasValue && cn is not null ? cn : null, a.TaskId, a.PeriodStart, a.PeriodEnd,
            a.CategoryCode, a.AllocationMethod, a.SourceExpenseAmount, a.SourceReference,
            a.BasisTotal, a.BasisValue, a.TotalPool, a.AllocatedAmount, a.Currency, a.Status,
            a.CostEntryId, a.CalculationSnapshotJson, a.CreatedAtUtc, RowVersionCodec.ToToken(a.RowVersion));
    }

    public async Task<Result<IReadOnlyList<OverheadAllocationView>>> ListAllocationsAsync(
        MembershipContext ctx, Guid? policyId = null, Guid? caseId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.overhead.run")) return Result<IReadOnlyList<OverheadAllocationView>>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (caseId.HasValue)
        {
            var fact = await reader.GetCaseAsync(ctx.OrgId, caseId.Value, ct);
            if (fact is null) return Result<IReadOnlyList<OverheadAllocationView>>.Fail(Errors.NotFound("case", caseId.ToString()));
            if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId)
                return Result<IReadOnlyList<OverheadAllocationView>>.Fail(Errors.Forbidden());
        }
        var rows = await store.ListOverheadAllocationsAsync(ctx.OrgId, policyId, caseId, ct);
        var caseIds = rows.Where(r => r.CaseId.HasValue).Select(r => r.CaseId!.Value).Distinct().ToList();
        var caseNumbers = await reader.GetCaseNumbersAsync(ctx.OrgId, caseIds, ct);
        if (ctx.BranchId.HasValue)
        {
            var visible = new List<OverheadAllocation>();
            foreach (var row in rows)
            {
                if (!row.CaseId.HasValue) continue;
                var fact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId.Value, ct);
                if (fact?.BranchId is null || fact.BranchId == ctx.BranchId) visible.Add(row);
            }
            rows = visible;
        }
        var result = new List<OverheadAllocationView>();
        foreach (var row in rows.OrderByDescending(r => r.CreatedAtUtc)) result.Add(await ToAllocationViewAsync(ctx.OrgId, row, caseNumbers, ct));
        return Result<IReadOnlyList<OverheadAllocationView>>.Ok(result);
    }

    public async Task<Result<OverheadAllocationView>> GetAllocationAsync(MembershipContext ctx, Guid allocationId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read") && !ctx.Has("costing.overhead.run")) return Result<OverheadAllocationView>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var row = await store.GetOverheadAllocationAsync(ctx.OrgId, allocationId, ct);
        if (row is null) return Result<OverheadAllocationView>.Fail(Errors.NotFound("overhead-allocation", allocationId.ToString()));
        if (ctx.BranchId.HasValue && row.CaseId.HasValue)
        {
            var fact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId.Value, ct);
            if (fact?.BranchId is { } b && b != ctx.BranchId) return Result<OverheadAllocationView>.Fail(Errors.Forbidden());
        }
        var caseNumbers = row.CaseId.HasValue ? await reader.GetCaseNumbersAsync(ctx.OrgId, [row.CaseId.Value], ct) : new Dictionary<Guid, string>();
        return Result<OverheadAllocationView>.Ok(await ToAllocationViewAsync(ctx.OrgId, row, caseNumbers, ct));
    }

    public async Task<Result<OverheadAllocationRunView>> CalculateAsync(
        MembershipContext ctx, CalculateOverheadRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.overhead.run")) return Result<OverheadAllocationRunView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<OverheadAllocationRunView>.Fail(active);
        var foundation = await LoadFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<OverheadAllocationRunView>.Fail(foundation.Error);
        var settings = foundation.Value.Settings;
        if (!settings.CostingEnabled || !settings.OverheadEnabled)
            return Result<OverheadAllocationRunView>.Fail(Errors.Conflict("Overhead costing is disabled for this organization."));
        if (input.PeriodEnd < input.PeriodStart) return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Period end cannot precede period start."));
        if (input.PeriodEnd.DayNumber - input.PeriodStart.DayNumber > 366) return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Overhead allocation period cannot exceed 366 days."));
        var sourceRef = CostingSupport.Trim(input.SourceReference);
        if (sourceRef.Length is < 3 or > 300) return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Source reference for the overhead expense/rate basis must be 3-300 characters."));
        if (input.SourceExpenseAmount is <= 0m)
            return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Source expense amount must be positive when supplied."));
        if (input.SourceExpenseAmount is { } pool && ((decimal.GetBits(pool)[3] >> 16 & 0xFF) > 4))
            return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Source expense amount supports at most 4 decimals."));
        var policy = await store.GetOverheadPolicyAsync(ctx.OrgId, input.PolicyId, ct);
        if (policy is null) return Result<OverheadAllocationRunView>.Fail(Errors.NotFound("overhead-policy", input.PolicyId.ToString()));
        if (policy.Status != CostingStatuses.Published)
            return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Overhead allocations require a Published policy version."));
        if (policy.Currency != settings.ReportingCurrency)
            return Result<OverheadAllocationRunView>.Fail(Errors.Validation($"Policy currency {policy.Currency} does not match reporting currency {settings.ReportingCurrency}."));
        if (input.PeriodEnd < policy.EffectiveFrom || (policy.EffectiveTo.HasValue && input.PeriodStart > policy.EffectiveTo.Value))
            return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Allocation period is outside the policy's effective dates."));
        var category = await store.GetCategoryAsync(ctx.OrgId, policy.CategoryId, ct);
        if (category is null || !category.IsActive)
            return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Overhead policy category is no longer active."));
        var idem = CostingSupport.BlankToNull(input.IdempotencyKey);
        if (idem is { Length: > 120 }) return Result<OverheadAllocationRunView>.Fail(Errors.Validation("Idempotency key is limited to 120 characters."));
        var runKey = idem is not null
            ? $"overhead:{policy.PolicyId:N}:{idem}"
            : $"overhead:{policy.PolicyId:N}:v{policy.Version}:{input.PeriodStart:yyyyMMdd}:{input.PeriodEnd:yyyyMMdd}:{Guid.NewGuid():N}";
        if (idem is not null)
        {
            var prior = await store.FindOverheadAllocationsByRunKeyAsync(ctx.OrgId, runKey, ct);
            if (prior.Count > 0) return Result<OverheadAllocationRunView>.Ok(await BuildRunViewAsync(ctx, policy, prior, ct));
        }
        var activeExisting = await store.FindActiveOverheadAllocationsForPeriodAsync(ctx.OrgId, policy.CategoryCode, input.PeriodStart, input.PeriodEnd, ct);
        if (activeExisting.Count > 0)
            return Result<OverheadAllocationRunView>.Fail(Errors.Conflict(
                "Active overhead allocations already exist for this category and overlapping period. Reverse them before reallocating."));

        // Gather all eligible open cases with period activity.
        var cases = await reader.ListCasesAsync(ctx.OrgId, null, null, null, null, null, null, ct);
        if (ctx.BranchId.HasValue) cases = cases.Where(c => !c.BranchId.HasValue || c.BranchId == ctx.BranchId).ToList();
        cases = cases.Where(c => c.Status is not ("Rejected" or "Cancelled")).ToList();
        var finalizations = await store.ListFinalizationsAsync(ctx.OrgId, null, ct);
        var finalizedCases = finalizations.Where(f => f.Status == FinalizationStatuses.Finalized).Select(f => f.CaseId).ToHashSet();
        cases = cases.Where(c => !finalizedCases.Contains(c.CaseId)).ToList();
        var caseIds = cases.Select(c => c.CaseId).ToHashSet();
        var labor = (await store.ListLaborEntriesAsync(ctx.OrgId, null, ct))
            .Where(l => l.Status == LaborEntryStatuses.Approved && l.WorkDate >= input.PeriodStart && l.WorkDate <= input.PeriodEnd && caseIds.Contains(l.CaseId)).ToList();
        var usages = (await store.ListEquipmentUsageAsync(ctx.OrgId, null, ct))
            .Where(u => u.Status == EquipmentUsageStatuses.Approved && u.WorkDate >= input.PeriodStart && u.WorkDate <= input.PeriodEnd && caseIds.Contains(u.CaseId)).ToList();
        var batches = (await store.ListSharedBatchesAsync(ctx.OrgId, ct))
            .Where(b => b.Status == EquipmentUsageStatuses.Approved && b.WorkDate >= input.PeriodStart && b.WorkDate <= input.PeriodEnd).ToList();
        var batchAllocs = await store.ListSharedBatchAllocationsAsync(ctx.OrgId, null, ct);
        var operations = await reader.ListOperationsAsync(ctx.OrgId, input.PeriodStart, input.PeriodEnd, ct);
        var entries = (await store.ListCostEntriesAsync(ctx.OrgId, null, ct))
            .Where(e => e.EntryState == CostEntryStates.Verified && e.CaseId.HasValue && caseIds.Contains(e.CaseId.Value)
                && e.EffectiveDate >= input.PeriodStart && e.EffectiveDate <= input.PeriodEnd
                && e.Classification == CostClassifications.Direct && !e.IsAllocation && e.SourceModule != CostSourceModules.Overhead
                && e.ReversalOfEntryId is null && !e.IsAdjustment && e.ConvertedAmount.HasValue).ToList();
        var basisInputs = new List<OverheadBasisInput>();
        foreach (var c in cases)
        {
            var laborMinutes = labor.Where(l => l.CaseId == c.CaseId).Sum(l => l.DurationMinutes);
            var machineMinutes = usages.Where(u => u.CaseId == c.CaseId).Sum(u => u.SetupMinutes + u.RuntimeMinutes);
            foreach (var batch in batches)
            {
                var allocs = batchAllocs.Where(a => a.BatchId == batch.BatchId && a.CaseId == c.CaseId).ToList();
                foreach (var alloc in allocs)
                {
                    if (batch.AllocationMethod == SharedBatchAllocationMethods.ProRataRuntime)
                        machineMinutes += (int)Math.Floor(alloc.RuntimeMinutes ?? 0m);
                    else
                        machineMinutes += (int)Math.Floor(batch.RuntimeMinutes * (alloc.ShareFactor ?? 0m));
                }
            }
            var directCost = entries.Where(e => e.CaseId == c.CaseId).Sum(e => e.ConvertedAmount ?? 0m);
            var opCount = operations.Where(o => o.CaseId == c.CaseId).Select(o => o.OperationId).Distinct().Count();
            var volume = c.Lines.Where(l => l.Status == "Active").Sum(l => l.Quantity);
            var hasActivity = laborMinutes > 0 || machineMinutes > 0 || directCost > 0m || opCount > 0;
            if (!hasActivity) continue;
            basisInputs.Add(new OverheadBasisInput(c.CaseId, null,
                CostingSupport.Round6(laborMinutes / 60m), CostingSupport.Round6(machineMinutes / 60m),
                CostingSupport.Round4(directCost), volume, opCount));
        }
        var allocation = OverheadAllocationEngine.Allocate(policy.AllocationMethod, policy.Rate,
            input.SourceExpenseAmount, policy.FormulaJson, basisInputs);
        if (!allocation.Valid) return Result<OverheadAllocationRunView>.Fail(Errors.Validation(allocation.Error ?? "Overhead allocation could not be calculated."));
        var now = clock.UtcNow;
        var rows = new List<OverheadAllocation>();
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        foreach (var share in allocation.Shares)
        {
            var fact = cases.First(c => c.CaseId == share.CaseId);
            var allocId = Guid.NewGuid();
            var snapshot = CostingSupport.Serialize(new
            {
                policyId = policy.PolicyId, policyVersion = policy.Version, method = policy.AllocationMethod,
                rate = policy.Rate, formulaJson = policy.FormulaJson,
                sourcePool = input.SourceExpenseAmount, computedPool = allocation.TotalPool,
                poolOrigin = input.SourceExpenseAmount.HasValue ? "SuppliedPeriodExpensePool" : "ConfiguredPolicyRate",
                sourceReference = sourceRef, periodStart = input.PeriodStart, periodEnd = input.PeriodEnd,
                basisTotal = allocation.BasisTotal, basisValue = share.BasisValue, shareDetail = share.Detail,
                allocatedAmount = share.Amount, currency = policy.Currency, calculatedAtUtc = now
            });
            var entrySeed = new CostEntry
            {
                EntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = fact.BranchId, CaseId = share.CaseId,
                CostCategoryId = policy.CategoryId, CategoryCode = policy.CategoryCode,
                SourceModule = CostSourceModules.Overhead, SourceRecordType = "OverheadAllocation",
                SourceRecordId = allocId, SourceReference = sourceRef,
                IdempotencyKey = $"overhead:{allocId:N}",
                Description = $"Overhead allocation: {policy.Code} v{policy.Version} ({input.PeriodStart:yyyy-MM-dd}..{input.PeriodEnd:yyyy-MM-dd})",
                Quantity = 1m, Unit = "allocation", UnitRate = share.Amount, OriginalAmount = share.Amount,
                OriginalCurrency = policy.Currency, IsAllocation = true, EffectiveDate = input.PeriodEnd,
                Notes = $"method={policy.AllocationMethod};basis={share.BasisValue};{share.Detail}",
                CostPolicyId = foundation.Value.Policy.PolicyId, CostPolicyVersion = foundation.Value.Policy.Version
            };
            var created = await writer.CreateAsync(ctx.OrgId, ctx.MembershipId, entrySeed, settings, foundation.Value.Categories, true, ct);
            if (created.IsFailure) { await tx.DisposeAsync(); return Result<OverheadAllocationRunView>.Fail(created.Error); }
            var entry = created.Value.Entry;
            if (!entry.ConvertedAmount.HasValue)
            {
                return Result<OverheadAllocationRunView>.Fail(Errors.Conflict("Overhead allocation could not be converted to reporting currency."));
            }
            var row = new OverheadAllocation
            {
                AllocationId = allocId, OrgId = ctx.OrgId, PolicyId = policy.PolicyId, PolicyVersion = policy.Version,
                RunKey = runKey, CaseId = share.CaseId, TaskId = share.TaskId, PeriodStart = input.PeriodStart,
                PeriodEnd = input.PeriodEnd, CategoryCode = policy.CategoryCode, AllocationMethod = policy.AllocationMethod,
                SourceExpenseAmount = allocation.TotalPool, SourceReference = sourceRef,
                BasisTotal = allocation.BasisTotal, BasisValue = share.BasisValue, TotalPool = allocation.TotalPool,
                AllocatedAmount = share.Amount, Currency = policy.Currency, Status = "Allocated",
                CostEntryId = entry.EntryId, CalculationSnapshotJson = snapshot,
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
            };
            rows.Add(row);
        }
        await store.AddOverheadAllocationsAsync(rows, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead.allocated", "overhead-policy", policy.PolicyId,
            $"run={runKey};pool={allocation.TotalPool};currency={policy.Currency};allocations={rows.Count};basis={allocation.BasisDescription}", sourceRef, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.overhead.allocated", null, "overhead-policy", policy.PolicyId,
            $"run={runKey};allocations={rows.Count};pool={allocation.TotalPool}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
            NotificationEvents.CostingOverheadAllocated, "overhead-policy", policy.PolicyId, null, ctx.MembershipId, runKey, ct);
        return Result<OverheadAllocationRunView>.Ok(await BuildRunViewAsync(ctx, policy, rows, ct));
    }

    private async Task<OverheadAllocationRunView> BuildRunViewAsync(
        MembershipContext ctx, OverheadPolicy policy, List<OverheadAllocation> rows, CancellationToken ct)
    {
        var caseNumbers = await reader.GetCaseNumbersAsync(ctx.OrgId, rows.Where(r => r.CaseId.HasValue).Select(r => r.CaseId!.Value).Distinct().ToList(), ct);
        var views = new List<OverheadAllocationView>();
        foreach (var row in rows.OrderBy(r => r.CreatedAtUtc).ThenBy(r => r.AllocationId)) views.Add(await ToAllocationViewAsync(ctx.OrgId, row, caseNumbers, ct));
        var first = rows.FirstOrDefault();
        var basisDesc = policy.AllocationMethod;
        if (first is not null)
        {
            var snap = CostingSupport.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(first.CalculationSnapshotJson);
            if (snap is not null && snap.TryGetValue("shareDetail", out var d)) basisDesc = $"{policy.AllocationMethod} ({d.GetString()})";
        }
        return new OverheadAllocationRunView(
            policy.PolicyId, policy.Code, policy.Version, first?.PeriodStart ?? default, first?.PeriodEnd ?? default,
            first?.RunKey ?? string.Empty, policy.CategoryCode, policy.AllocationMethod,
            first?.TotalPool ?? 0m, first?.BasisTotal ?? 0m, policy.Currency, first?.SourceReference ?? string.Empty,
            basisDesc, views, first?.CreatedAtUtc ?? clock.UtcNow);
    }

    public async Task<Result<OverheadAllocationView>> ReverseAllocationAsync(
        MembershipContext ctx, Guid allocationId, ReverseOverheadAllocationRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.overhead.run")) return Result<OverheadAllocationView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<OverheadAllocationView>.Fail(active);
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var row = await store.GetOverheadAllocationAsync(ctx.OrgId, allocationId, ct);
        if (row is null) return Result<OverheadAllocationView>.Fail(Errors.NotFound("overhead-allocation", allocationId.ToString()));
        if (row.Status == "Reversed") return Result<OverheadAllocationView>.Fail(Errors.Conflict("Overhead allocation is already reversed."));
        var reason = CostingSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 1000) return Result<OverheadAllocationView>.Fail(Errors.Validation("Reversal reason must be 3-1000 characters."));
        if (ctx.BranchId.HasValue && row.CaseId.HasValue)
        {
            var fact = await reader.GetCaseAsync(ctx.OrgId, row.CaseId.Value, ct);
            if (fact?.BranchId is { } b && b != ctx.BranchId) return Result<OverheadAllocationView>.Fail(Errors.Forbidden());
        }
        if (row.CostEntryId is { } entryId)
        {
            var entry = await store.GetCostEntryAsync(ctx.OrgId, entryId, ct);
            if (entry is not null)
            {
                var reversal = await ledger.ReverseInternalAsync(ctx.OrgId, ctx.MembershipId, entry, reason,
                    input.EffectiveDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), $"overhead-{row.AllocationId:N}", ct);
                if (reversal.IsFailure) return Result<OverheadAllocationView>.Fail(reversal.Error);
            }
        }
        row.Status = "Reversed";
        await store.UpdateOverheadAllocationAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<OverheadAllocationView>.Fail(Errors.Conflict("Overhead allocation changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.overhead.reversed", "overhead-allocation", row.AllocationId,
            $"amount={row.AllocatedAmount};currency={row.Currency};case={row.CaseId}", reason, ct);
        var caseNumbers = row.CaseId.HasValue ? await reader.GetCaseNumbersAsync(ctx.OrgId, [row.CaseId.Value], ct) : new Dictionary<Guid, string>();
        return Result<OverheadAllocationView>.Ok(await ToAllocationViewAsync(ctx.OrgId, row, caseNumbers, ct));
    }
}
