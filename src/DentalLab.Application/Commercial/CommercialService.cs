// Feature 42: advanced commercial intelligence application service.
// One cohesive service for the commercial domain (rules, contracts, discounts,
// negotiated pricing, history, price changes, approvals, policies, org
// assignments) + the single authoritative evaluation entry point that feeds the
// pure CommercialPricingEngine. Invoicing stays in FinanceService: issued
// invoice amounts remain the A1 accept-time snapshots; this module stamps
// provenance and offers read-only estimates. Every mutation is audited; every
// read is org-scoped; cross-org ids answer NotFound (never existence leaks).

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Commercial.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Catalog;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Commercial;
using DentalLab.Domain.Common;
using DentalLab.Domain.Crm;
using DentalLab.Domain.Finance;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Commercial;

public sealed class CommercialService(
    ICommercialStore store,
    ICatalogStore catalog,
    IPriceListStore lists,
    IClinicStore clinics,
    IOrganizationStore orgs,
    ICaseStore cases,
    ICaseLineStore caseLines,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private const int MaxListCap = 500;

    // ─────────────────────────────────────────────────────────────────────
    // Pricing evaluation (single authoritative entry point)
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<CommercialQuote>> EvaluateAsync(
        MembershipContext ctx, Guid itemId, Guid? clinicId, int quantity, DateOnly? on,
        CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read"))
            return Result<CommercialQuote>.Fail(Errors.Forbidden());
        var resolved = await ResolveContextAsync(ctx.OrgId, itemId, clinicId, quantity, on, ct);
        if (resolved.IsFailure) return Result<CommercialQuote>.Fail(resolved.Error);
        return Result<CommercialQuote>.Ok(CommercialPricingEngine.Evaluate(resolved.Value, clock.UtcNow));
    }

    /// <summary>Provenance evaluation used ONLY by FinanceService while stamping
    /// an invoice line. It resolves the commercial terms that were in force on
    /// the given effective date (the case accept date) WITHOUT the pricing.read
    /// gate — the caller is the finance flow in the same application layer, and
    /// the result is informational: the charged amount always stays the A1
    /// accept-time snapshot. Never exposed through an endpoint.</summary>
    public async Task<Result<CommercialQuote>> EvaluateForProvenanceAsync(
        MembershipContext ctx, Guid itemId, Guid? clinicId, int quantity, DateOnly effectiveDate,
        CancellationToken ct = default)
    {
        var resolved = await ResolveContextAsync(ctx.OrgId, itemId, clinicId, quantity, effectiveDate, ct);
        if (resolved.IsFailure) return Result<CommercialQuote>.Fail(resolved.Error);
        return Result<CommercialQuote>.Ok(CommercialPricingEngine.Evaluate(resolved.Value, clock.UtcNow));
    }

    /// <summary>Authorized pricing simulation: substitutes proposed values into
    /// the resolved context and evaluates WITHOUT persisting anything.</summary>
    public async Task<Result<CommercialQuote>> SimulateAsync(
        MembershipContext ctx, Guid itemId, Guid? clinicId, int quantity, DateOnly? on,
        decimal? simulatedUnitPrice, decimal? simulatedDiscountPercent, decimal? simulatedRuleAdjustment,
        CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read"))
            return Result<CommercialQuote>.Fail(Errors.Forbidden());
        var resolved = await ResolveContextAsync(ctx.OrgId, itemId, clinicId, quantity, on, ct);
        if (resolved.IsFailure) return Result<CommercialQuote>.Fail(resolved.Error);
        var context = resolved.Value;

        if (simulatedUnitPrice is not null)
        {
            if (simulatedUnitPrice < 0 || simulatedUnitPrice > 999_999_999)
                return Result<CommercialQuote>.Fail(Errors.Validation(
                    "Simulated unit price must be between 0 and 999,999,999."));
            context = context with { NegotiatedUnitPrice = simulatedUnitPrice.Value, NegotiationId = "simulated" };
        }
        var simulated = new List<Discount>(context.Discounts);
        if (simulatedDiscountPercent is not null)
        {
            if (simulatedDiscountPercent < 0 || simulatedDiscountPercent > 100)
                return Result<CommercialQuote>.Fail(Errors.Validation(
                    "Simulated discount must be between 0 and 100 percent."));
            simulated.Add(new Discount
            {
                DiscountId = Guid.NewGuid(), OrgId = ctx.OrgId, Name = "Simulated discount",
                Type = DiscountTypes.Percentage, Value = simulatedDiscountPercent.Value,
                Stacking = DiscountStacking.All,
                ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue,
                Status = CommercialStatuses.Active
            });
        }
        var rules = new List<PriceRule>(context.Rules);
        if (simulatedRuleAdjustment is not null)
        {
            rules.Add(new PriceRule
            {
                RuleId = Guid.NewGuid(), OrgId = ctx.OrgId, Name = "Simulated rule",
                Type = PriceRuleTypes.Percentage, Value = simulatedRuleAdjustment.Value,
                Scope = PriceRuleScopes.All, Priority = 0,
                ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue,
                Status = CommercialStatuses.Active
            });
        }
        context = context with { Discounts = simulated, Rules = rules };
        return Result<CommercialQuote>.Ok(CommercialPricingEngine.Evaluate(context, clock.UtcNow));
    }

    /// <summary>Case-based commercial estimate (explicitly NOT an invoice).
    /// Live commercial configuration evaluated against the case clinic — the
    /// accept-time snapshot stays authoritative for real invoices (A1).</summary>
    public async Task<Result<CaseInvoicePreview>> PreviewCaseInvoiceAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.read") || !ctx.Has("pricing.read"))
            return Result<CaseInvoicePreview>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseInvoicePreview>.Fail(Errors.NotFound("case", caseId.ToString()));
        var lines = (await caseLines.ListByCaseAsync(ctx.OrgId, caseId, ct))
            .Where(l => l.Status == CaseLineStatus.Active).ToList();
        if (lines.Count == 0)
            return Result<CaseInvoicePreview>.Fail(Errors.Validation("Cases without active lines cannot be previewed."));

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var previewLines = new List<CaseInvoicePreviewLine>();
        string? currency = null;
        decimal listTotal = 0m;
        decimal payableTotal = 0m;
        foreach (var line in lines)
        {
            var quote = await EvaluateAsync(ctx, line.CatalogItemId, kase.ClinicId, line.Quantity, today, ct);
            if (quote.IsFailure)
                return Result<CaseInvoicePreview>.Fail(Errors.Validation(
                    $"Live pricing is unavailable for case line {line.CaseLineId}: {quote.Error.Message}"));
            var q = quote.Value;
            if (currency is null) currency = q.Currency;
            if (q.Currency != currency)
                return Result<CaseInvoicePreview>.Fail(Errors.Validation(
                    "Preview requires a single currency across lines (A2)."));
            previewLines.Add(new CaseInvoicePreviewLine(
                line.CaseLineId, line.CatalogItemId, q.ItemCode,
                $"{line.SnapshotItemName ?? q.ItemCode} - tooth {line.Tooth} - shade {line.Shade}",
                line.Quantity, q.UnitPrice, q.Source, q.SourceId, q.LineTotal));
            listTotal += q.ListAmount;
            payableTotal += q.LineTotal;
        }
        var clinic = await clinics.GetAsync(kase.ClinicId, ct);
        return Result<CaseInvoicePreview>.Ok(new CaseInvoicePreview(
            caseId, kase.CaseNumber, kase.ClinicId, clinic?.Name, currency ?? "USD",
            listTotal, listTotal - payableTotal, clock.UtcNow, true, previewLines,
            "Estimate only: live commercial configuration. Issued invoices use accept-time case snapshots."));
    }

    private async Task<Result<CommercialContext>> ResolveContextAsync(
        Guid orgId, Guid itemId, Guid? clinicId, int quantity, DateOnly? on, CancellationToken ct)
    {
        if (quantity < 1)
            return Result<CommercialContext>.Fail(Errors.Validation("Quantity must be at least 1."));
        var item = await catalog.GetAsync(itemId, ct);
        if (item is null || item.OrgId != orgId)
            return Result<CommercialContext>.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        if (!item.IsActive)
            return Result<CommercialContext>.Fail(Errors.Validation(
                "Live pricing is unavailable for retired catalog items."));
        var date = on ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        Clinic? clinic = null;
        if (clinicId is not null)
        {
            clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != orgId)
                return Result<CommercialContext>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
        }

        decimal? negotiatedPrice = null; string? negotiationId = null;
        decimal? contractPrice = null; decimal? contractDiscount = null; string? contractId = null;
        decimal? orgListPrice = null; string? orgListId = null;
        decimal? overridePrice = null;
        decimal? coveringListPrice = null; string? coveringListId = null;

        if (clinicId is not null)
        {
            // Precedence 1: approved negotiated price covering the date.
            var negotiated = (await store.ListNegotiationsAsync(orgId, clinicId, ct))
                .Where(n => n.ItemId == itemId && (n.Status == NegotiatedStatuses.Approved ||
                    n.Status == NegotiatedStatuses.Active) &&
                    n.ValidFrom <= date && date <= n.ValidTo)
                .OrderByDescending(n => n.ValidFrom).ThenByDescending(n => n.CreatedAtUtc)
                .ThenByDescending(n => n.NegotiationId)
                .FirstOrDefault();
            if (negotiated is not null)
            {
                if (!string.Equals(negotiated.Currency, item.Currency, StringComparison.OrdinalIgnoreCase))
                    return Result<CommercialContext>.Fail(Errors.Validation(
                        "Negotiated currency must match the catalog item currency."));
                negotiatedPrice = negotiated.UnitPrice;
                negotiationId = negotiated.NegotiationId.ToString();
            }

            // Precedence 2: active contract covering the date (conflict → 409, never arbitrary).
            var activeContracts = (await store.ListContractsAsync(orgId, clinicId, ct))
                .Where(c => c.Status == ContractStatuses.Active &&
                    c.StartDate <= date && date <= c.EndDate)
                .ToList();
            if (activeContracts.Count > 1)
            {
                var numbers = string.Join(", ", activeContracts.Select(c => c.Number));
                return Result<CommercialContext>.Fail(Errors.Conflict(
                    $"Multiple active contracts cover {date:yyyy-MM-dd} for this clinic ({numbers}); resolve the overlap before pricing."));
            }
            if (activeContracts.Count == 1)
            {
                var contract = activeContracts[0];
                if (!string.Equals(contract.Currency, item.Currency, StringComparison.OrdinalIgnoreCase))
                    return Result<CommercialContext>.Fail(Errors.Validation(
                        "Contract currency must match the catalog item currency."));
                contractId = contract.ContractId.ToString();
                var line = (await store.ListContractLinesAsync(contract.ContractId, ct))
                    .FirstOrDefault(l => l.ItemId == itemId);
                if (line is not null)
                {
                    contractPrice = line.UnitPrice;
                    contractDiscount = line.DiscountPercent;
                }
            }

            // Precedence 3: org price-list assignment covering the date.
            var coveringAssignments = await store.ListCoveringAssignmentsAsync(orgId, clinicId.Value, date, ct);
            if (coveringAssignments.Count > 1)
                return Result<CommercialContext>.Fail(Errors.Conflict(
                    "Multiple price-list assignments cover this date for the clinic; resolve before pricing."));
            if (coveringAssignments.Count == 1)
            {
                var row = await lists.GetItemAsync(coveringAssignments[0].ListId, itemId, ct);
                if (row is not null)
                {
                    orgListPrice = row.UnitPrice;
                    orgListId = coveringAssignments[0].ListId.ToString();
                }
            }

            // Precedence 4: legacy clinic override.
            var overrideRow = await lists.GetOverrideAsync(clinicId.Value, itemId, ct);
            if (overrideRow is not null) overridePrice = overrideRow.UnitPrice;
        }

        // Precedence 5: legacy covering price list.
        var coveringLists = (await lists.ListByOrgAsync(orgId, ct))
            .Where(l => l.IsActive && l.ValidFrom <= date && date <= l.ValidTo)
            .OrderBy(l => l.ValidFrom).ToList();
        foreach (var list in coveringLists)
        {
            var row = await lists.GetItemAsync(list.ListId, itemId, ct);
            if (row is not null)
            {
                coveringListPrice = row.UnitPrice;
                coveringListId = list.ListId.ToString();
                break;
            }
        }

        var rules = await store.ListRulesAsync(orgId, ct);
        var discounts = await store.ListDiscountsAsync(orgId, ct);

        return Result<CommercialContext>.Ok(new CommercialContext(
            itemId, item.Code, item.Category, item.BasePrice, item.Currency, date,
            clinicId, quantity, negotiatedPrice, negotiationId,
            contractPrice, contractDiscount, contractId,
            orgListPrice, orgListId, overridePrice, coveringListPrice, coveringListId,
            rules, discounts));
    }

    // ─────────────────────────────────────────────────────────────────────
    // Pricing rules
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<Guid>> CreateRuleAsync(
        MembershipContext ctx, string name, string type, decimal value, string scope,
        string targetJson, string clinicScopeJson, int priority, DateOnly validFrom, DateOnly validTo,
        CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var validated = ValidateRule(name, type, value, scope, targetJson, clinicScopeJson, validFrom, validTo);
        if (validated.IsFailure) return Result<Guid>.Fail(validated.Error);

        var rule = new PriceRule
        {
            OrgId = ctx.OrgId, Name = validated.Value.Name, Type = validated.Value.Type,
            Value = validated.Value.Value, Scope = validated.Value.Scope,
            TargetJson = validated.Value.TargetJson, ClinicScopeJson = validated.Value.ClinicScopeJson,
            Priority = priority, ValidFrom = validated.Value.ValidFrom, ValidTo = validated.Value.ValidTo,
            Status = CommercialStatuses.Active,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddRuleAsync(rule, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "commercial.rule.created",
            "price-rule", rule.RuleId.ToString(), "success", detail: $"{rule.Name} ({rule.Type} {rule.Value})", ct: ct);
        return Result<Guid>.Ok(rule.RuleId);
    }

    public async Task<Result> UpdateRuleAsync(
        MembershipContext ctx, Guid ruleId, string name, string type, decimal value, string scope,
        string targetJson, string clinicScopeJson, int priority, DateOnly validFrom, DateOnly validTo,
        CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var rule = await store.GetRuleAsync(ruleId, ct);
        if (rule is null || rule.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-rule", ruleId.ToString()));
        var validated = ValidateRule(name, type, value, scope, targetJson, clinicScopeJson, validFrom, validTo);
        if (validated.IsFailure) return Result.Fail(validated.Error);

        rule.Name = validated.Value.Name; rule.Type = validated.Value.Type; rule.Value = validated.Value.Value;
        rule.Scope = validated.Value.Scope; rule.TargetJson = validated.Value.TargetJson;
        rule.ClinicScopeJson = validated.Value.ClinicScopeJson; rule.Priority = priority;
        rule.ValidFrom = validated.Value.ValidFrom; rule.ValidTo = validated.Value.ValidTo;
        await store.UpdateRuleAsync(rule, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Rule changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "commercial.rule.updated",
            "price-rule", ruleId.ToString(), "success", detail: rule.Name, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> SetRuleStatusAsync(
        MembershipContext ctx, Guid ruleId, string status, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var rule = await store.GetRuleAsync(ruleId, ct);
        if (rule is null || rule.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-rule", ruleId.ToString()));
        if (status != CommercialStatuses.Active && status != CommercialStatuses.Archived)
            return Result.Fail(Errors.Validation("Status must be Active or Archived."));
        rule.Status = status;
        await store.UpdateRuleAsync(rule, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Rule changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            status == CommercialStatuses.Active ? "commercial.rule.activated" : "commercial.rule.archived",
            "price-rule", ruleId.ToString(), "success", detail: rule.Name, ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<PriceRuleDetails>>> ListRulesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<PriceRuleDetails>>.Fail(Errors.Forbidden());
        var rows = await store.ListRulesAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<PriceRuleDetails>>.Ok(rows
            .OrderBy(r => r.Priority).ThenBy(r => r.Name)
            .Select(r => new PriceRuleDetails(r.RuleId, r.Name, r.Type, r.Value, r.Scope,
                r.TargetJson, r.ClinicScopeJson, r.Priority, r.ValidFrom, r.ValidTo, r.Status, r.CreatedAtUtc))
            .ToList());
    }

    private static Result<(string Name, string Type, decimal Value, string Scope, string TargetJson,
        string ClinicScopeJson, DateOnly ValidFrom, DateOnly ValidTo)> ValidateRule(
        string name, string type, decimal value, string scope, string targetJson,
        string clinicScopeJson, DateOnly validFrom, DateOnly validTo)
    {
        name = (name ?? string.Empty).Trim();
        if (name.Length < 2 || name.Length > 200)
            return Result<(string, string, decimal, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Rule name is required (2-200 characters)."));
        if (!PriceRuleTypes.All.Contains(type, StringComparer.Ordinal))
            return Result<(string, string, decimal, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Rule type must be Percentage or FixedAmount."));
        if (value == 0 || value < -999_999 || value > 999_999)
            return Result<(string, string, decimal, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Rule value must be non-zero and between -999,999 and 999,999."));
        if (type == PriceRuleTypes.Percentage && value <= -100)
            return Result<(string, string, decimal, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Percentage rules below -100% are not allowed."));
        if (!PriceRuleScopes.All_.Contains(scope, StringComparer.Ordinal))
            return Result<(string, string, decimal, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Rule scope must be All, Service, or Category."));
        if (validFrom > validTo)
            return Result<(string, string, decimal, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Valid-from must be on or before valid-to."));
        if (!IsValidScopeJson(targetJson) || !IsValidScopeJson(clinicScopeJson))
            return Result<(string, string, decimal, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Scope lists must be JSON arrays of strings."));
        return Result<(string, string, decimal, string, string, string, DateOnly, DateOnly)>
            .Ok((name, type, value, scope, targetJson, clinicScopeJson, validFrom, validTo));
    }

    internal static bool IsValidScopeJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return true;
        try
        {
            var ids = JsonSerializer.Deserialize<List<string>>(json);
            return ids is not null;
        }
        catch { return false; }
    }

    // ─────────────────────────────────────────────────────────────────────
    // Contracts
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<Guid>> CreateContractAsync(
        MembershipContext ctx, Guid clinicId, string number, string title, string currency,
        DateOnly startDate, DateOnly endDate, Guid? priceListId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<Guid>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        number = (number ?? string.Empty).Trim();
        title = (title ?? string.Empty).Trim();
        if (number.Length < 2 || number.Length > 60)
            return Result<Guid>.Fail(Errors.Validation("Contract number is required (2-60 characters)."));
        if (title.Length < 2 || title.Length > 200)
            return Result<Guid>.Fail(Errors.Validation("Contract title is required (2-200 characters)."));
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            return Result<Guid>.Fail(Errors.Validation("Currency must be a 3-letter code."));
        if (startDate > endDate)
            return Result<Guid>.Fail(Errors.Validation("Start date must be on or before end date."));
        if (await store.ContractNumberExistsAsync(ctx.OrgId, number, null, ct))
            return Result<Guid>.Fail(Errors.Conflict($"Contract number '{number}' already exists."));

        var contract = new Contract
        {
            ContractId = Guid.NewGuid(),
            OrgId = ctx.OrgId, ClinicId = clinicId, Number = number, Title = title,
            Currency = currency.Trim().ToUpperInvariant(), StartDate = startDate, EndDate = endDate,
            Status = ContractStatuses.Draft, PriceListId = priceListId, Version = 1,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddContractAsync(contract, ct);
        await store.AddContractVersionAsync(new ContractVersion
        {
            ContractVersionId = Guid.NewGuid(),
            OrgId = ctx.OrgId, ContractId = contract.ContractId, Version = 1,
            SnapshotJson = SnapshotContract(contract, []), Reason = "Contract created",
            ChangedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException ex) when (ex.IndexName is not null &&
            ex.IndexName.Contains("CommercialContract_Org_Number", StringComparison.OrdinalIgnoreCase))
        { return Result<Guid>.Fail(Errors.Conflict($"Contract number '{number}' already exists.")); }
        catch (ConcurrencyConflictException)
        { return Result<Guid>.Fail(Errors.Conflict($"Contract number '{number}' already exists.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "commercial.contract.created",
            "contract", contract.ContractId.ToString(), "success", detail: number, ct: ct);
        return Result<Guid>.Ok(contract.ContractId);
    }

    public async Task<Result> AmendContractAsync(
        MembershipContext ctx, Guid contractId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 500)
            return Result.Fail(Errors.Validation("An amendment reason is required (3-500 characters)."));
        var contract = await store.GetContractAsync(contractId, ct);
        if (contract is null || contract.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("contract", contractId.ToString()));
        if (contract.Status is ContractStatuses.Terminated or ContractStatuses.Archived)
            return Result.Fail(Errors.Conflict("Terminated or archived contracts cannot be amended."));

        var nextVersion = contract.Version + 1;
        contract.Version = nextVersion;
        await store.UpdateContractAsync(contract, ct);
        var amendLines = await store.ListContractLinesAsync(contract.ContractId, ct);
        await store.AddContractVersionAsync(new ContractVersion
        {
            ContractVersionId = Guid.NewGuid(),
            OrgId = ctx.OrgId, ContractId = contract.ContractId, Version = nextVersion,
            SnapshotJson = SnapshotContract(contract, amendLines), Reason = reason,
            ChangedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Contract changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "commercial.contract.amended",
            "contract", contractId.ToString(), "success", detail: contract.Number, reason: reason, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> SetContractStatusAsync(
        MembershipContext ctx, Guid contractId, string status, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var contract = await store.GetContractAsync(contractId, ct);
        if (contract is null || contract.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("contract", contractId.ToString()));
        if (!ContractStatuses.All.Contains(status, StringComparer.Ordinal))
            return Result.Fail(Errors.Validation(
                "Status must be Draft, Active, Suspended, Expired, Terminated, or Archived."));
        if (!CommercialRules.IsValidContractTransition(contract.Status, status))
            return Result.Fail(Errors.Conflict(
                $"Contract transition {contract.Status} → {status} is not allowed."));
        if (status == ContractStatuses.Active)
        {
            // Activation must not create an overlap: two active contracts covering
            // the same clinic/date range would make pricing non-deterministic
            // (Evaluate answers conflict). Serializable closes the check-then-act race.
            await using var tx = await uow.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, ct);
            var siblings = await store.ListContractsAsync(ctx.OrgId, contract.ClinicId, ct);
            // Evaluation treats EndDate as inclusive, so the activation guard must
            // too: a contract starting on an existing contract's EndDate would make
            // Evaluate answer "multiple active contracts" on that shared day.
            var overlaps = siblings.Any(c => c.ContractId != contract.ContractId &&
                c.Status == ContractStatuses.Active &&
                CommercialMoney.OverlapsInclusive(c.StartDate, c.EndDate, contract.StartDate, contract.EndDate));
            if (overlaps)
                return Result.Fail(Errors.Conflict(
                    "An overlapping active contract already exists for this clinic and date range."));
            contract.Status = status;
            await store.UpdateContractAsync(contract, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result.Fail(Errors.Conflict("Contract changed concurrently; refresh and retry.")); }
            await tx.CommitAsync(ct);
        }
        else
        {
            contract.Status = status;
            await store.UpdateContractAsync(contract, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result.Fail(Errors.Conflict("Contract changed concurrently; refresh and retry.")); }
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            $"commercial.contract.{status.ToLowerInvariant()}",
            "contract", contractId.ToString(), "success", detail: contract.Number, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> UpsertContractLineAsync(
        MembershipContext ctx, Guid contractId, Guid itemId, decimal? unitPrice,
        decimal? discountPercent, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var contract = await store.GetContractAsync(contractId, ct);
        if (contract is null || contract.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("contract", contractId.ToString()));
        if (contract.Status != ContractStatuses.Draft)
            return Result.Fail(Errors.Conflict(
                "Contract lines can only change in Draft; amend the contract for active changes."));
        var item = await catalog.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        if (unitPrice is null && discountPercent is null)
            return Result.Fail(Errors.Validation("A unit price and/or discount percent is required."));
        if (unitPrice is not null && discountPercent is not null)
            return Result.Fail(Errors.Validation("Set either a custom unit price or a discount percent, not both."));
        if (unitPrice is not null && (unitPrice < 0 || unitPrice > 999_999_999))
            return Result.Fail(Errors.Validation("Unit price must be between 0 and 999,999,999."));
        if (discountPercent is not null && (discountPercent <= 0 || discountPercent > 100))
            return Result.Fail(Errors.Validation("Discount percent must be between 0 (exclusive) and 100."));
        if (discountPercent is not null)
        {
            var linePolicies = await store.ListPoliciesAsync(ctx.OrgId, ct);
            if (CommercialRules.RequiresApproval(
                    linePolicies, ApprovalDimensions.DiscountPercent, discountPercent.Value))
                return Result.Fail(Errors.Conflict(
                    $"Discount {discountPercent:0.##}% exceeds the approval threshold and cannot be set without approval."));
        }

        var line = await store.GetContractLineAsync(contractId, itemId, ct)
            ?? new ContractLine { ContractLineId = Guid.NewGuid(), OrgId = ctx.OrgId, ContractId = contractId, ItemId = itemId };
        line.UnitPrice = unitPrice;
        line.DiscountPercent = discountPercent;
        await store.UpsertContractLineAsync(line, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException ex) when (ex.IndexName is not null &&
            ex.IndexName.Contains("ContractLine_Contract_Item", StringComparison.OrdinalIgnoreCase))
        { return Result.Fail(Errors.Conflict("A line for this item already exists on the contract; refresh and retry.")); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Contract line changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "commercial.contract-line.set",
            "contract", contractId.ToString(), "success",
            detail: $"{item.Code}={unitPrice?.ToString() ?? "—"} / {discountPercent?.ToString() ?? "—"}%", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<ContractSummary>>> ListContractsAsync(
        MembershipContext ctx, Guid? clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<ContractSummary>>.Fail(Errors.Forbidden());
        if (clinicId is not null)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<IReadOnlyList<ContractSummary>>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
        }
        var rows = await store.ListContractsAsync(ctx.OrgId, clinicId, ct);
        var details = new List<ContractSummary>();
        foreach (var contract in rows.OrderByDescending(c => c.CreatedAtUtc))
        {
            var clinic = await clinics.GetAsync(contract.ClinicId, ct);
            details.Add(new ContractSummary(contract.ContractId, contract.Number, contract.Title,
                contract.ClinicId, clinic?.Name, contract.Currency, contract.StartDate, contract.EndDate,
                contract.Status, contract.PriceListId, contract.Version, contract.CreatedAtUtc));
        }
        return Result<IReadOnlyList<ContractSummary>>.Ok(details);
    }

    public async Task<Result<ContractDetails>> GetContractAsync(
        MembershipContext ctx, Guid contractId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<ContractDetails>.Fail(Errors.Forbidden());
        var contract = await store.GetContractAsync(contractId, ct);
        if (contract is null || contract.OrgId != ctx.OrgId)
            return Result<ContractDetails>.Fail(Errors.NotFound("contract", contractId.ToString()));
        var clinic = await clinics.GetAsync(contract.ClinicId, ct);
        var lines = await store.ListContractLinesAsync(contractId, ct);
        var lineDetails = new List<ContractLineDetails>();
        foreach (var line in lines)
        {
            var item = await catalog.GetAsync(line.ItemId, ct);
            if (item is null) continue;
            lineDetails.Add(new ContractLineDetails(line.ContractLineId, line.ItemId,
                item.Code, item.Name, line.UnitPrice, line.DiscountPercent));
        }
        var versions = (await store.ListContractVersionsAsync(contractId, ct))
            .OrderBy(v => v.Version)
            .Select(v => new ContractVersionDetails(v.Version, v.Reason, v.ChangedByMembershipId, v.CreatedAtUtc))
            .ToList();
        return Result<ContractDetails>.Ok(new ContractDetails(
            contract.ContractId, contract.Number, contract.Title, contract.ClinicId, clinic?.Name,
            contract.Currency, contract.StartDate, contract.EndDate, contract.Status,
            contract.PriceListId, contract.Version, contract.CreatedAtUtc, lineDetails, versions));
    }

    private static string SnapshotContract(Contract contract, IReadOnlyList<ContractLine> lines) => JsonSerializer.Serialize(new
    {
        contract.Number, contract.Title, contract.Currency,
        contract.StartDate, contract.EndDate, contract.Status,
        contract.PriceListId, contract.Version,
        lines = lines.Select(l => new { l.ItemId, l.UnitPrice, l.DiscountPercent })
    });

    // ─────────────────────────────────────────────────────────────────────
    // Discounts
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<Guid>> CreateDiscountAsync(
        MembershipContext ctx, string name, string type, decimal value, decimal minAmount, int minQuantity,
        string itemScopeJson, string categoryScopeJson, string clinicScopeJson, string stacking,
        DateOnly validFrom, DateOnly validTo, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var validated = ValidateDiscount(name, type, value, minAmount, minQuantity,
            itemScopeJson, categoryScopeJson, clinicScopeJson, stacking, validFrom, validTo);
        if (validated.IsFailure) return Result<Guid>.Fail(validated.Error);
        if (validated.Value.Type == DiscountTypes.Percentage)
        {
            var discountPolicies = await store.ListPoliciesAsync(ctx.OrgId, ct);
            if (CommercialRules.RequiresApproval(
                    discountPolicies, ApprovalDimensions.DiscountPercent, validated.Value.Value))
                return Result<Guid>.Fail(Errors.Conflict(
                    $"Discount {validated.Value.Value:0.##}% exceeds the approval threshold and cannot be created without approval."));
        }

        var discount = new Discount
        {
            OrgId = ctx.OrgId, Name = validated.Value.Name, Type = validated.Value.Type,
            Value = validated.Value.Value, MinAmount = validated.Value.MinAmount,
            MinQuantity = validated.Value.MinQuantity, ItemScopeJson = validated.Value.ItemScopeJson,
            CategoryScopeJson = validated.Value.CategoryScopeJson,
            ClinicScopeJson = validated.Value.ClinicScopeJson, Stacking = validated.Value.Stacking,
            ValidFrom = validated.Value.ValidFrom, ValidTo = validated.Value.ValidTo,
            Status = CommercialStatuses.Active,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddDiscountAsync(discount, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "commercial.discount.created",
            "discount", discount.DiscountId.ToString(), "success",
            detail: $"{discount.Name} ({discount.Type} {discount.Value})", ct: ct);
        return Result<Guid>.Ok(discount.DiscountId);
    }

    public async Task<Result> UpdateDiscountAsync(
        MembershipContext ctx, Guid discountId, string name, string type, decimal value,
        decimal minAmount, int minQuantity, string itemScopeJson, string categoryScopeJson,
        string clinicScopeJson, string stacking, DateOnly validFrom, DateOnly validTo,
        CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var discount = await store.GetDiscountAsync(discountId, ct);
        if (discount is null || discount.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("discount", discountId.ToString()));
        var validated = ValidateDiscount(name, type, value, minAmount, minQuantity,
            itemScopeJson, categoryScopeJson, clinicScopeJson, stacking, validFrom, validTo);
        if (validated.IsFailure) return Result.Fail(validated.Error);

        discount.Name = validated.Value.Name; discount.Type = validated.Value.Type;
        discount.Value = validated.Value.Value; discount.MinAmount = validated.Value.MinAmount;
        discount.MinQuantity = validated.Value.MinQuantity; discount.ItemScopeJson = validated.Value.ItemScopeJson;
        discount.CategoryScopeJson = validated.Value.CategoryScopeJson;
        discount.ClinicScopeJson = validated.Value.ClinicScopeJson; discount.Stacking = validated.Value.Stacking;
        discount.ValidFrom = validated.Value.ValidFrom; discount.ValidTo = validated.Value.ValidTo;
        await store.UpdateDiscountAsync(discount, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Discount changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "commercial.discount.updated",
            "discount", discountId.ToString(), "success", detail: discount.Name, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> SetDiscountStatusAsync(
        MembershipContext ctx, Guid discountId, string status, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var discount = await store.GetDiscountAsync(discountId, ct);
        if (discount is null || discount.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("discount", discountId.ToString()));
        if (status != CommercialStatuses.Active && status != CommercialStatuses.Archived)
            return Result.Fail(Errors.Validation("Status must be Active or Archived."));
        discount.Status = status;
        await store.UpdateDiscountAsync(discount, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Discount changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            status == CommercialStatuses.Active ? "commercial.discount.activated" : "commercial.discount.archived",
            "discount", discountId.ToString(), "success", detail: discount.Name, ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<DiscountDetails>>> ListDiscountsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<DiscountDetails>>.Fail(Errors.Forbidden());
        var rows = await store.ListDiscountsAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<DiscountDetails>>.Ok(rows
            .OrderBy(d => d.Name)
            .Select(d => new DiscountDetails(d.DiscountId, d.Name, d.Type, d.Value,
                d.MinAmount, d.MinQuantity, d.ItemScopeJson, d.CategoryScopeJson,
                d.ClinicScopeJson, d.Stacking, d.ValidFrom, d.ValidTo, d.Status, d.CreatedAtUtc))
            .ToList());
    }

    private static Result<(string Name, string Type, decimal Value, decimal MinAmount, int MinQuantity,
        string ItemScopeJson, string CategoryScopeJson, string ClinicScopeJson, string Stacking,
        DateOnly ValidFrom, DateOnly ValidTo)> ValidateDiscount(
        string name, string type, decimal value, decimal minAmount, int minQuantity,
        string itemScopeJson, string categoryScopeJson, string clinicScopeJson, string stacking,
        DateOnly validFrom, DateOnly validTo)
    {
        name = (name ?? string.Empty).Trim();
        if (name.Length < 2 || name.Length > 200)
            return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Discount name is required (2-200 characters)."));
        if (!DiscountTypes.All.Contains(type, StringComparer.Ordinal))
            return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Discount type must be Percentage or FixedAmount."));
        if (type == DiscountTypes.Percentage && (value <= 0 || value > 100))
            return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Percentage discounts must be between 0 (exclusive) and 100."));
        if (type == DiscountTypes.FixedAmount && value <= 0)
            return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Fixed discounts must be positive."));
        if (minAmount < 0 || minQuantity < 0)
            return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Minimum amount and quantity cannot be negative."));
        if (!DiscountStacking.All_.Contains(stacking, StringComparer.Ordinal))
            return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Stacking must be None, BestOnly, or All."));
        if (validFrom > validTo)
            return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Valid-from must be on or before valid-to."));
        if (!IsValidScopeJson(itemScopeJson) || !IsValidScopeJson(categoryScopeJson) || !IsValidScopeJson(clinicScopeJson))
            return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
                .Fail(Errors.Validation("Scope lists must be JSON arrays of strings."));
        return Result<(string, string, decimal, decimal, int, string, string, string, string, DateOnly, DateOnly)>
            .Ok((name, type, value, minAmount, minQuantity, itemScopeJson, categoryScopeJson,
                clinicScopeJson, stacking, validFrom, validTo));
    }

    // ─────────────────────────────────────────────────────────────────────
    // Negotiated pricing
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<Guid>> ProposeNegotiationAsync(
        MembershipContext ctx, Guid clinicId, Guid itemId, decimal unitPrice, string currency,
        DateOnly validFrom, DateOnly validTo, Guid? contractId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<Guid>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var item = await catalog.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<Guid>.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        if (unitPrice < 0 || unitPrice > 999_999_999)
            return Result<Guid>.Fail(Errors.Validation("Negotiated unit price must be between 0 and 999,999,999."));
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            return Result<Guid>.Fail(Errors.Validation("Currency must be a 3-letter code."));
        if (validFrom > validTo)
            return Result<Guid>.Fail(Errors.Validation("Valid-from must be on or before valid-to."));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
            return Result<Guid>.Fail(Errors.Validation("A negotiation reason is required (3-1000 characters)."));

        var negotiation = new NegotiatedPrice
        {
            OrgId = ctx.OrgId, ClinicId = clinicId, ItemId = itemId, UnitPrice = unitPrice,
            Currency = currency.Trim().ToUpperInvariant(), ValidFrom = validFrom, ValidTo = validTo,
            ContractId = contractId, Reason = reason, Status = NegotiatedStatuses.Proposed,
            Version = 1, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddNegotiationAsync(negotiation, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "commercial.negotiation.proposed",
            "negotiated-price", negotiation.NegotiationId.ToString(), "success",
            detail: $"{item.Code}={unitPrice} {currency}", reason: reason, ct: ct);
        return Result<Guid>.Ok(negotiation.NegotiationId);
    }

    public async Task<Result<SubmitChangeOutcome>> SubmitNegotiationAsync(
        MembershipContext ctx, Guid negotiationId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<SubmitChangeOutcome>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SubmitChangeOutcome>.Fail(writable.Error);
        var negotiation = await store.GetNegotiationAsync(negotiationId, ct);
        if (negotiation is null || negotiation.OrgId != ctx.OrgId)
            return Result<SubmitChangeOutcome>.Fail(Errors.NotFound("negotiated-price", negotiationId.ToString()));
        if (negotiation.Status != NegotiatedStatuses.Proposed)
            return Result<SubmitChangeOutcome>.Fail(Errors.Conflict(
                $"Only proposed negotiations can be submitted (current: {negotiation.Status})."));

        var policies = await store.ListPoliciesAsync(ctx.OrgId, ct);
        var current = await CurrentEffectivePriceAsync(ctx.OrgId, negotiation.ItemId, negotiation.ClinicId, ct);
        var deviation = current is null ? null
            : CommercialRules.PercentageDifference(current.Value, negotiation.UnitPrice);
        // No baseline (null deviation, e.g. zero/unknown base price) cannot prove
        // the change is below threshold — route to approval instead of auto-approving.
        var requiresApproval = deviation is null ||
            CommercialRules.RequiresApproval(policies,
                ApprovalDimensions.NegotiatedDeviationPercent, Math.Abs(deviation.Value));

        if (!requiresApproval)
        {
            negotiation.Status = NegotiatedStatuses.Approved;
            negotiation.ApprovedByMembershipId = ctx.MembershipId;
            negotiation.ApprovedAtUtc = clock.UtcNow;
            await store.UpdateNegotiationAsync(negotiation, ct);
            await SupersedeOverlappingNegotiationsAsync(ctx.OrgId, negotiation, ct);
            await WriteHistoryAsync(ctx.OrgId, negotiation.ItemId, negotiation.ClinicId, null,
                negotiation.ContractId, negotiation.NegotiationId, negotiation.UnitPrice,
                negotiation.Currency, "negotiated-price", negotiation.ValidFrom, null,
                negotiation.Reason, ctx.MembershipId, ct);
            await uow.SaveChangesAsync(ct);
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                "commercial.negotiation.auto-approved",
                "negotiated-price", negotiationId.ToString(), "success",
                detail: $"below approval threshold ({deviation:0.##}%)", ct: ct);
            return Result<SubmitChangeOutcome>.Ok(new SubmitChangeOutcome("Approved", null, false));
        }

        negotiation.Status = NegotiatedStatuses.PendingApproval;
        await store.UpdateNegotiationAsync(negotiation, ct);
        var approval = new CommercialApproval
        {
            OrgId = ctx.OrgId, TargetKind = ApprovalTargets.NegotiatedPrice,
            TargetId = negotiationId, Status = ApprovalStatuses.Pending,
            RequestedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddApprovalAsync(approval, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.negotiation.submitted",
            "negotiated-price", negotiationId.ToString(), "success",
            detail: $"deviation {deviation:0.##}%", ct: ct);
        return Result<SubmitChangeOutcome>.Ok(new SubmitChangeOutcome("PendingApproval", approval.ApprovalId, true));
    }

    public async Task<Result> ApproveNegotiationAsync(
        MembershipContext ctx, Guid negotiationId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.approve")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var negotiation = await store.GetNegotiationAsync(negotiationId, ct);
        if (negotiation is null || negotiation.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("negotiated-price", negotiationId.ToString()));
        if (negotiation.Status != NegotiatedStatuses.PendingApproval)
            return Result.Fail(Errors.Conflict(
                $"Only negotiations pending approval can be approved (current: {negotiation.Status})."));
        var approval = await store.GetPendingApprovalAsync(ApprovalTargets.NegotiatedPrice, negotiationId, ct);
        if (approval is null)
            return Result.Fail(Errors.Conflict("No pending approval record exists for this negotiation."));
        if (approval.RequestedByMembershipId == ctx.MembershipId)
            return Result.Fail(Errors.Forbidden("Self-approval is not allowed for negotiated pricing."));

        approval.Status = ApprovalStatuses.Approved;
        approval.DecidedByMembershipId = ctx.MembershipId;
        approval.DecidedAtUtc = clock.UtcNow;
        await store.UpdateApprovalAsync(approval, ct);

        negotiation.Status = NegotiatedStatuses.Approved;
        negotiation.ApprovedByMembershipId = ctx.MembershipId;
        negotiation.ApprovedAtUtc = clock.UtcNow;
        await store.UpdateNegotiationAsync(negotiation, ct);
        await SupersedeOverlappingNegotiationsAsync(ctx.OrgId, negotiation, ct);
        await WriteHistoryAsync(ctx.OrgId, negotiation.ItemId, negotiation.ClinicId, null,
            negotiation.ContractId, negotiation.NegotiationId, negotiation.UnitPrice,
            negotiation.Currency, "negotiated-price", negotiation.ValidFrom, null,
            negotiation.Reason, ctx.MembershipId, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Negotiation changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.negotiation.approved",
            "negotiated-price", negotiationId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> RejectNegotiationAsync(
        MembershipContext ctx, Guid negotiationId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.approve")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
            return Result.Fail(Errors.Validation("A rejection reason is required (3-1000 characters)."));
        var negotiation = await store.GetNegotiationAsync(negotiationId, ct);
        if (negotiation is null || negotiation.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("negotiated-price", negotiationId.ToString()));
        if (negotiation.Status != NegotiatedStatuses.PendingApproval)
            return Result.Fail(Errors.Conflict(
                $"Only negotiations pending approval can be rejected (current: {negotiation.Status})."));
        var approval = await store.GetPendingApprovalAsync(ApprovalTargets.NegotiatedPrice, negotiationId, ct);
        if (approval is not null)
        {
            approval.Status = ApprovalStatuses.Rejected;
            approval.DecidedByMembershipId = ctx.MembershipId;
            approval.DecisionReason = reason;
            approval.DecidedAtUtc = clock.UtcNow;
            await store.UpdateApprovalAsync(approval, ct);
        }
        negotiation.Status = NegotiatedStatuses.Rejected;
        await store.UpdateNegotiationAsync(negotiation, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.negotiation.rejected",
            "negotiated-price", negotiationId.ToString(), "success", reason: reason, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> RevokeNegotiationAsync(
        MembershipContext ctx, Guid negotiationId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
            return Result.Fail(Errors.Validation("A revocation reason is required (3-1000 characters)."));
        var negotiation = await store.GetNegotiationAsync(negotiationId, ct);
        if (negotiation is null || negotiation.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("negotiated-price", negotiationId.ToString()));
        if (negotiation.Status != NegotiatedStatuses.Approved)
            return Result.Fail(Errors.Conflict(
                $"Only approved negotiations can be revoked (current: {negotiation.Status})."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        negotiation.Status = NegotiatedStatuses.Superseded;
        if (negotiation.ValidTo > today) negotiation.ValidTo = today; // close the effective window
        await store.UpdateNegotiationAsync(negotiation, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.negotiation.revoked",
            "negotiated-price", negotiationId.ToString(), "success", reason: reason, ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<NegotiationDetails>>> ListNegotiationsAsync(
        MembershipContext ctx, Guid? clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<NegotiationDetails>>.Fail(Errors.Forbidden());
        if (clinicId is not null)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<IReadOnlyList<NegotiationDetails>>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
        }
        var rows = await store.ListNegotiationsAsync(ctx.OrgId, clinicId, ct);
        var details = new List<NegotiationDetails>();
        foreach (var row in rows.OrderByDescending(n => n.CreatedAtUtc))
        {
            var clinic = await clinics.GetAsync(row.ClinicId, ct);
            var item = await catalog.GetAsync(row.ItemId, ct);
            var current = await CurrentEffectivePriceAsync(ctx.OrgId, row.ItemId, row.ClinicId, ct);
            var deviation = current is null ? null
                : CommercialRules.PercentageDifference(current.Value, row.UnitPrice);
            details.Add(new NegotiationDetails(
                row.NegotiationId, row.ClinicId, clinic?.Name, row.ItemId, item?.Code, item?.Name,
                row.UnitPrice, row.Currency, row.ValidFrom, row.ValidTo, row.ContractId, row.Reason,
                row.Status, row.Version, row.CreatedByMembershipId, row.ApprovedByMembershipId,
                row.ApprovedAtUtc, row.CreatedAtUtc, current, deviation));
        }
        return Result<IReadOnlyList<NegotiationDetails>>.Ok(details);
    }

    private async Task SupersedeOverlappingNegotiationsAsync(
        Guid orgId, NegotiatedPrice incoming, CancellationToken ct)
    {
        var others = (await store.ListNegotiationsAsync(orgId, incoming.ClinicId, ct))
            .Where(n => n.NegotiationId != incoming.NegotiationId &&
                        n.ItemId == incoming.ItemId &&
                        (n.Status == NegotiatedStatuses.Approved || n.Status == NegotiatedStatuses.Active) &&
                        CommercialRules.Overlaps(n.ValidFrom, n.ValidTo, incoming.ValidFrom, incoming.ValidTo))
            .ToList();
        foreach (var other in others)
        {
            other.Status = NegotiatedStatuses.Superseded;
            await store.UpdateNegotiationAsync(other, ct);
        }
    }

    private async Task<decimal?> CurrentEffectivePriceAsync(
        Guid orgId, Guid itemId, Guid clinicId, CancellationToken ct)
    {
        var resolved = await ResolveContextAsync(orgId, itemId, clinicId, 1, null, ct);
        if (resolved.IsFailure) return null;
        var quote = CommercialPricingEngine.Evaluate(resolved.Value, clock.UtcNow);
        return quote.UnitPrice;
    }

    // ─────────────────────────────────────────────────────────────────────
    // Historical prices
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<IReadOnlyList<PriceHistoryRow>>> ListHistoryAsync(
        MembershipContext ctx, Guid itemId, Guid? clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<PriceHistoryRow>>.Fail(Errors.Forbidden());
        var item = await catalog.GetAsync(itemId, ct);
        if (item is null || item.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<PriceHistoryRow>>.Fail(Errors.NotFound("catalog-item", itemId.ToString()));
        if (clinicId is not null)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<IReadOnlyList<PriceHistoryRow>>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
        }
        var rows = await store.ListHistoryAsync(ctx.OrgId, itemId, clinicId, MaxListCap, ct);
        var details = rows
            .Where(r => r.ValidTo is null || r.ValidTo > r.ValidFrom) // hide zero-length superseded rows
            .OrderByDescending(r => r.ValidFrom).ThenByDescending(r => r.CreatedAtUtc)
            .Select(r => new PriceHistoryRow(r.HistoryId, r.ItemId, item.Code, r.ClinicId, r.ListId,
                r.ContractId, r.NegotiationId, r.UnitPrice, r.Currency, r.Source,
                r.ValidFrom, r.ValidTo, r.Version, r.Reason, r.CreatedAtUtc))
            .ToList();
        return Result<IReadOnlyList<PriceHistoryRow>>.Ok(details);
    }

    private async Task WriteHistoryAsync(
        Guid orgId, Guid itemId, Guid? clinicId, Guid? listId, Guid? contractId, Guid? negotiationId,
        decimal unitPrice, string currency, string source, DateOnly validFrom, DateOnly? validTo,
        string reason, Guid actorMembershipId, CancellationToken ct)
    {
        var existing = await store.ListHistoryAsync(orgId, itemId, clinicId, MaxListCap, ct);
        foreach (var row in existing.Where(r => r.ValidTo is null || r.ValidTo > validFrom))
        {
            if (row.ValidFrom < validFrom) row.ValidTo = validFrom;
            else row.ValidTo = row.ValidFrom; // fully superseded (zero-length)
            await store.UpdateHistoryAsync(row, ct);
        }
        await store.AddHistoryAsync(new CommercialPriceHistory
        {
            OrgId = orgId, ItemId = itemId, ClinicId = clinicId, ListId = listId,
            ContractId = contractId, NegotiationId = negotiationId, UnitPrice = unitPrice,
            Currency = currency, Source = source, ValidFrom = validFrom, ValidTo = validTo,
            Version = 1, Reason = reason, ChangedByMembershipId = actorMembershipId,
            CreatedAtUtc = clock.UtcNow
        }, ct);
    }

    // ─────────────────────────────────────────────────────────────────────
    // Price changes
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<Guid>> CreateChangeRequestAsync(
        MembershipContext ctx, Guid listId, DateOnly effectiveDate, string reason,
        IReadOnlyList<(Guid ItemId, decimal NewPrice)> lines, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var list = await lists.GetAsync(listId, ct);
        if (list is null || list.OrgId != ctx.OrgId)
            return Result<Guid>.Fail(Errors.NotFound("price-list", listId.ToString()));
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
            return Result<Guid>.Fail(Errors.Validation("A change reason is required (3-1000 characters)."));
        if (lines is null || lines.Count == 0)
            return Result<Guid>.Fail(Errors.Validation("At least one changed line is required."));
        var distinct = lines.Select(l => l.ItemId).Distinct().Count();
        if (distinct != lines.Count)
            return Result<Guid>.Fail(Errors.Validation("Duplicate catalog items in one change request are not allowed."));

        var request = new PriceChangeRequest
        {
            OrgId = ctx.OrgId, ListId = listId, EffectiveDate = effectiveDate, Reason = reason,
            Status = PriceChangeStatuses.Draft, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await store.AddChangeRequestAsync(request, ct);
        foreach (var line in lines)
        {
            var item = await catalog.GetAsync(line.ItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId)
                return Result<Guid>.Fail(Errors.NotFound("catalog-item", line.ItemId.ToString()));
            if (line.NewPrice < 0 || line.NewPrice > 999_999_999)
                return Result<Guid>.Fail(Errors.Validation(
                    $"New price for {item.Code} must be between 0 and 999,999,999."));
            var existing = await lists.GetItemAsync(listId, line.ItemId, ct);
            await store.AddChangeLineAsync(new PriceChangeLine
            {
                OrgId = ctx.OrgId, ChangeId = request.ChangeId, ItemId = line.ItemId,
                OldPrice = existing?.UnitPrice ?? item.BasePrice, NewPrice = line.NewPrice
            }, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException ex) when (ex.IndexName is not null &&
            ex.IndexName.Contains("PriceChangeLine_Change_Item", StringComparison.OrdinalIgnoreCase))
        { return Result<Guid>.Fail(Errors.Conflict("Duplicate catalog items in one change request are not allowed.")); }
        catch (ConcurrencyConflictException)
        { return Result<Guid>.Fail(Errors.Conflict("Change changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.price-change.created",
            "price-change", request.ChangeId.ToString(), "success",
            detail: $"{lines.Count} lines → {list.Name}", reason: reason, ct: ct);
        return Result<Guid>.Ok(request.ChangeId);
    }

    public async Task<Result<SubmitChangeOutcome>> SubmitChangeRequestAsync(
        MembershipContext ctx, Guid changeId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<SubmitChangeOutcome>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SubmitChangeOutcome>.Fail(writable.Error);
        var request = await store.GetChangeRequestAsync(changeId, ct);
        if (request is null || request.OrgId != ctx.OrgId)
            return Result<SubmitChangeOutcome>.Fail(Errors.NotFound("price-change", changeId.ToString()));
        if (request.Status != PriceChangeStatuses.Draft)
            return Result<SubmitChangeOutcome>.Fail(Errors.Conflict(
                $"Only draft changes can be submitted (current: {request.Status})."));
        var lines = await store.ListChangeLinesAsync(changeId, ct);
        if (lines.Count == 0)
            return Result<SubmitChangeOutcome>.Fail(Errors.Validation("A change without lines cannot be submitted."));

        var policies = await store.ListPoliciesAsync(ctx.OrgId, ct);
        var increases = lines.Where(l => l.NewPrice > l.OldPrice).ToList();
        decimal maxIncreasePercent = 0m;
        decimal maxIncreaseAbsolute = 0m;
        // A zero (or otherwise unknown) baseline cannot prove the change sits under
        // the configured percentage threshold. Route it to approval instead of
        // coalescing the null to "0 %" and auto-approving a 0 → max change.
        var unboundedPercent = false;
        foreach (var line in increases)
        {
            var percent = CommercialRules.PercentageDifference(line.OldPrice, line.NewPrice);
            if (percent is null) unboundedPercent = true;
            else maxIncreasePercent = Math.Max(maxIncreasePercent, percent.Value);
            maxIncreaseAbsolute = Math.Max(maxIncreaseAbsolute, line.NewPrice - line.OldPrice);
        }
        var percentPolicyConfigured = policies.Any(
            p => p.Enabled && p.Dimension == ApprovalDimensions.PriceChangePercent);
        var requiresApproval = (unboundedPercent && percentPolicyConfigured) ||
            CommercialRules.RequiresApproval(
                policies, ApprovalDimensions.PriceChangePercent, maxIncreasePercent) ||
            CommercialRules.RequiresApproval(
                policies, ApprovalDimensions.PriceChangeAbsolute, maxIncreaseAbsolute);

        var approval = new CommercialApproval
        {
            OrgId = ctx.OrgId, TargetKind = ApprovalTargets.PriceChange,
            TargetId = changeId, Status = requiresApproval ? ApprovalStatuses.Pending : ApprovalStatuses.Approved,
            RequestedByMembershipId = ctx.MembershipId,
            DecidedByMembershipId = requiresApproval ? null : ctx.MembershipId,
            DecisionReason = requiresApproval ? null : "Auto-approved by policy (below threshold).",
            DecidedAtUtc = requiresApproval ? null : clock.UtcNow,
            CreatedAtUtc = clock.UtcNow
        };
        await store.AddApprovalAsync(approval, ct);
        request.Status = requiresApproval ? PriceChangeStatuses.Submitted : PriceChangeStatuses.Approved;
        await store.UpdateChangeRequestAsync(request, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.price-change.submitted",
            "price-change", changeId.ToString(), "success",
            detail: $"max increase {maxIncreasePercent:0.##}%; approval {(requiresApproval ? "required" : "auto-approved")}", ct: ct);
        return Result<SubmitChangeOutcome>.Ok(new SubmitChangeOutcome(
            request.Status, approval.ApprovalId, requiresApproval));
    }

    public async Task<Result> ApproveChangeRequestAsync(
        MembershipContext ctx, Guid changeId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.approve")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var request = await store.GetChangeRequestAsync(changeId, ct);
        if (request is null || request.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-change", changeId.ToString()));
        if (request.Status != PriceChangeStatuses.Submitted)
            return Result.Fail(Errors.Conflict(
                $"Only submitted changes can be approved (current: {request.Status})."));
        var approval = await store.GetPendingApprovalAsync(ApprovalTargets.PriceChange, changeId, ct);
        if (approval is null)
            return Result.Fail(Errors.Conflict("No pending approval record exists for this change."));
        if (approval.RequestedByMembershipId == ctx.MembershipId)
            return Result.Fail(Errors.Forbidden("Self-approval is not allowed for price changes."));

        approval.Status = ApprovalStatuses.Approved;
        approval.DecidedByMembershipId = ctx.MembershipId;
        approval.DecidedAtUtc = clock.UtcNow;
        await store.UpdateApprovalAsync(approval, ct);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        request.Status = request.EffectiveDate > today ? PriceChangeStatuses.Scheduled : PriceChangeStatuses.Approved;
        await store.UpdateChangeRequestAsync(request, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Change changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.price-change.approved",
            "price-change", changeId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> RejectChangeRequestAsync(
        MembershipContext ctx, Guid changeId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.approve")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3 || reason.Length > 1000)
            return Result.Fail(Errors.Validation("A rejection reason is required (3-1000 characters)."));
        var request = await store.GetChangeRequestAsync(changeId, ct);
        if (request is null || request.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-change", changeId.ToString()));
        if (request.Status != PriceChangeStatuses.Submitted)
            return Result.Fail(Errors.Conflict(
                $"Only submitted changes can be rejected (current: {request.Status})."));
        var approval = await store.GetPendingApprovalAsync(ApprovalTargets.PriceChange, changeId, ct);
        if (approval is not null)
        {
            approval.Status = ApprovalStatuses.Rejected;
            approval.DecidedByMembershipId = ctx.MembershipId;
            approval.DecisionReason = reason;
            approval.DecidedAtUtc = clock.UtcNow;
            await store.UpdateApprovalAsync(approval, ct);
        }
        request.Status = PriceChangeStatuses.Rejected;
        await store.UpdateChangeRequestAsync(request, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.price-change.rejected",
            "price-change", changeId.ToString(), "success", reason: reason, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> CancelChangeRequestAsync(
        MembershipContext ctx, Guid changeId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var request = await store.GetChangeRequestAsync(changeId, ct);
        if (request is null || request.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-change", changeId.ToString()));
        if (request.Status is not (PriceChangeStatuses.Draft or PriceChangeStatuses.Submitted
            or PriceChangeStatuses.Approved or PriceChangeStatuses.Scheduled))
            return Result.Fail(Errors.Conflict(
                $"This change can no longer be cancelled (current: {request.Status})."));
        var approval = await store.GetPendingApprovalAsync(ApprovalTargets.PriceChange, changeId, ct);
        if (approval is not null)
        {
            approval.Status = ApprovalStatuses.Cancelled;
            approval.DecidedByMembershipId = ctx.MembershipId;
            approval.DecidedAtUtc = clock.UtcNow;
            await store.UpdateApprovalAsync(approval, ct);
        }
        request.Status = PriceChangeStatuses.Cancelled;
        await store.UpdateChangeRequestAsync(request, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.price-change.cancelled",
            "price-change", changeId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    /// <summary>Applies an approved/scheduled change to its target price list.
    /// Idempotent: a second call on an already-applied change returns Ok without
    /// writing any rows (never double-applies).</summary>
    public async Task<Result> ApplyChangeRequestAsync(
        MembershipContext ctx, Guid changeId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var request = await store.GetChangeRequestAsync(changeId, ct);
        if (request is null || request.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-change", changeId.ToString()));
        if (request.Status == PriceChangeStatuses.Applied)
        {
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                "commercial.price-change.apply-replayed",
                "price-change", changeId.ToString(), "success",
                detail: "already applied (idempotent replay)", ct: ct);
            return Result.Ok();
        }
        if (request.Status is not (PriceChangeStatuses.Approved or PriceChangeStatuses.Scheduled))
            return Result.Fail(Errors.Conflict(
                $"Only approved or scheduled changes can be applied (current: {request.Status})."));
        if (request.ListId is null)
            return Result.Fail(Errors.Validation("A target price list is required to apply a change."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (request.EffectiveDate > today)
            return Result.Fail(Errors.Conflict(
                $"The change is not effective yet ({request.EffectiveDate:yyyy-MM-dd})."));
        var list = await lists.GetAsync(request.ListId.Value, ct);
        if (list is null || list.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("price-list", request.ListId.Value.ToString()));

        var lines = await store.ListChangeLinesAsync(changeId, ct);
        foreach (var line in lines)
        {
            await lists.UpsertItemAsync(new PriceListItem
            {
                ListId = request.ListId.Value, ItemId = line.ItemId, UnitPrice = line.NewPrice
            }, ct);
            await WriteHistoryAsync(ctx.OrgId, line.ItemId, null, request.ListId.Value, null, null,
                line.NewPrice, list.Currency, "price-change", request.EffectiveDate, null,
                request.Reason, ctx.MembershipId, ct);
        }
        request.Status = PriceChangeStatuses.Applied;
        request.AppliedAtUtc = clock.UtcNow;
        await store.UpdateChangeRequestAsync(request, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Change changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.price-change.applied",
            "price-change", changeId.ToString(), "success",
            detail: $"{lines.Count} prices → {list.Name}", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<PriceChangeDetails>>> ListChangeRequestsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<PriceChangeDetails>>.Fail(Errors.Forbidden());
        var rows = await store.ListChangeRequestsAsync(ctx.OrgId, MaxListCap, ct);
        var details = new List<PriceChangeDetails>();
        foreach (var request in rows.OrderByDescending(r => r.CreatedAtUtc))
        {
            var list = request.ListId is null ? null : await lists.GetAsync(request.ListId.Value, ct);
            var lines = await store.ListChangeLinesAsync(request.ChangeId, ct);
            var lineDetails = new List<PriceChangeLineDetails>();
            decimal maxIncrease = 0m;
            decimal maxAbsolute = 0m;
            foreach (var line in lines)
            {
                var item = await catalog.GetAsync(line.ItemId, ct);
                if (line.NewPrice > line.OldPrice)
                {
                    maxIncrease = Math.Max(maxIncrease,
                        CommercialRules.PercentageDifference(line.OldPrice, line.NewPrice) ?? 0m);
                    maxAbsolute = Math.Max(maxAbsolute, line.NewPrice - line.OldPrice);
                }
                lineDetails.Add(new PriceChangeLineDetails(line.ItemId, item?.Code, item?.Name,
                    line.OldPrice, line.NewPrice));
            }
            var policies = await store.ListPoliciesAsync(ctx.OrgId, ct);
            var approvalNeeded = CommercialRules.RequiresApproval(policies, ApprovalDimensions.PriceChangePercent, maxIncrease) ||
                CommercialRules.RequiresApproval(policies, ApprovalDimensions.PriceChangeAbsolute, maxAbsolute);
            details.Add(new PriceChangeDetails(
                request.ChangeId, request.ListId, list?.Name, request.EffectiveDate, request.Reason,
                request.Status, request.CreatedByMembershipId, request.CreatedAtUtc, request.AppliedAtUtc,
                lineDetails, approvalNeeded,
                maxIncrease));
        }
        return Result<IReadOnlyList<PriceChangeDetails>>.Ok(details);
    }

    public async Task<Result<PriceChangeDetails>> GetChangeRequestAsync(
        MembershipContext ctx, Guid changeId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<PriceChangeDetails>.Fail(Errors.Forbidden());
        var all = await ListChangeRequestsAsync(ctx, ct);
        if (all.IsFailure) return Result<PriceChangeDetails>.Fail(all.Error);
        var match = all.Value.FirstOrDefault(r => r.ChangeId == changeId);
        return match is null
            ? Result<PriceChangeDetails>.Fail(Errors.NotFound("price-change", changeId.ToString()))
            : Result<PriceChangeDetails>.Ok(match);
    }

    // ─────────────────────────────────────────────────────────────────────
    // Approvals
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<IReadOnlyList<ApprovalDetails>>> ListApprovalsAsync(
        MembershipContext ctx, string? status, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read") && !ctx.Has("pricing.approve"))
            return Result<IReadOnlyList<ApprovalDetails>>.Fail(Errors.Forbidden());
        if (status is not null && !ApprovalStatuses.All.Contains(status, StringComparer.Ordinal))
            return Result<IReadOnlyList<ApprovalDetails>>.Fail(Errors.Validation(
                "Status must be Pending, Approved, Rejected, Cancelled, or Superseded."));
        var rows = await store.ListApprovalsAsync(ctx.OrgId, status, MaxListCap, ct);
        return Result<IReadOnlyList<ApprovalDetails>>.Ok(rows
            .OrderByDescending(a => a.CreatedAtUtc)
            .Select(a => new ApprovalDetails(a.ApprovalId, a.TargetKind, a.TargetId, a.Status,
                a.RequestedByMembershipId, a.DecidedByMembershipId, a.DecisionReason,
                a.CreatedAtUtc, a.DecidedAtUtc))
            .ToList());
    }

    // ─────────────────────────────────────────────────────────────────────
    // Approval policies
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<Guid>> CreatePolicyAsync(
        MembershipContext ctx, string dimension, decimal threshold, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.approve")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var validated = ValidatePolicy(dimension, threshold);
        if (validated.IsFailure) return Result<Guid>.Fail(validated.Error);
        var policy = new ApprovalPolicy
        {
            OrgId = ctx.OrgId, Dimension = validated.Value.Dimension, Threshold = validated.Value.Threshold,
            Enabled = true, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddPolicyAsync(policy, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.approval-policy.created",
            "approval-policy", policy.PolicyId.ToString(), "success",
            detail: $"{policy.Dimension} > {policy.Threshold}", ct: ct);
        return Result<Guid>.Ok(policy.PolicyId);
    }

    public async Task<Result> UpdatePolicyAsync(
        MembershipContext ctx, Guid policyId, string dimension, decimal threshold, bool enabled,
        CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.approve")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var policy = await store.GetPolicyAsync(policyId, ct);
        if (policy is null || policy.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("approval-policy", policyId.ToString()));
        var validated = ValidatePolicy(dimension, threshold);
        if (validated.IsFailure) return Result.Fail(validated.Error);
        policy.Dimension = validated.Value.Dimension;
        policy.Threshold = validated.Value.Threshold;
        policy.Enabled = enabled;
        await store.UpdatePolicyAsync(policy, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Policy changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.approval-policy.updated",
            "approval-policy", policyId.ToString(), "success",
            detail: $"{policy.Dimension} > {policy.Threshold} ({(policy.Enabled ? "enabled" : "disabled")})", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<PolicyDetails>>> ListPoliciesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read") && !ctx.Has("pricing.approve"))
            return Result<IReadOnlyList<PolicyDetails>>.Fail(Errors.Forbidden());
        var rows = await store.ListPoliciesAsync(ctx.OrgId, ct);
        return Result<IReadOnlyList<PolicyDetails>>.Ok(rows
            .OrderBy(p => p.Dimension)
            .Select(p => new PolicyDetails(p.PolicyId, p.Dimension, p.Threshold, p.Enabled, p.CreatedAtUtc))
            .ToList());
    }

    private static Result<(string Dimension, decimal Threshold)> ValidatePolicy(string dimension, decimal threshold)
    {
        if (!ApprovalDimensions.All.Contains(dimension, StringComparer.Ordinal))
            return Result<(string, decimal)>.Fail(Errors.Validation(
                $"Dimension must be one of: {string.Join(", ", ApprovalDimensions.All)}."));
        if (threshold < 0 || threshold > 1000)
            return Result<(string, decimal)>.Fail(Errors.Validation("Threshold must be between 0 and 1000."));
        return Result<(string, decimal)>.Ok((dimension, threshold));
    }

    // ─────────────────────────────────────────────────────────────────────
    // Organization price-list assignments
    // ─────────────────────────────────────────────────────────────────────

    public async Task<Result<Guid>> AssignPriceListAsync(
        MembershipContext ctx, Guid clinicId, Guid listId, DateOnly validFrom, DateOnly? validTo,
        CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<Guid>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        var list = await lists.GetAsync(listId, ct);
        if (list is null || list.OrgId != ctx.OrgId)
            return Result<Guid>.Fail(Errors.NotFound("price-list", listId.ToString()));
        if (validTo is not null && validFrom > validTo)
            return Result<Guid>.Fail(Errors.Validation("Valid-from must be on or before valid-to."));
        var existing = await store.ListAssignmentsAsync(ctx.OrgId, clinicId, ct);
        var overlapping = existing.Where(a => a.Status == CommercialStatuses.Active &&
            CommercialRules.Overlaps(a.ValidFrom, a.ValidTo, validFrom, validTo));
        if (overlapping.Any())
            return Result<Guid>.Fail(Errors.Conflict(
                "An overlapping active price-list assignment already exists for this clinic."));

        var assignment = new OrgPriceListAssignment
        {
            OrgId = ctx.OrgId, ClinicId = clinicId, ListId = listId,
            ValidFrom = validFrom, ValidTo = validTo, Status = CommercialStatuses.Active,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddAssignmentAsync(assignment, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.assignment.created",
            "price-list-assignment", assignment.AssignmentId.ToString(), "success",
            detail: $"{clinic.Name} → {list.Name} ({validFrom:yyyy-MM-dd})", ct: ct);
        return Result<Guid>.Ok(assignment.AssignmentId);
    }

    public async Task<Result> EndAssignmentAsync(
        MembershipContext ctx, Guid assignmentId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var assignments = await store.ListAssignmentsAsync(ctx.OrgId, null, ct);
        var assignment = assignments.FirstOrDefault(a => a.AssignmentId == assignmentId);
        if (assignment is null)
            return Result.Fail(Errors.NotFound("price-list-assignment", assignmentId.ToString()));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (assignment.ValidTo is not null && assignment.ValidTo <= today)
            return Result.Ok(); // already ended — idempotent
        assignment.ValidTo = today; // half-open: [ValidFrom, today) no longer covers today
        await store.UpdateAssignmentAsync(assignment, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "commercial.assignment.ended",
            "price-list-assignment", assignmentId.ToString(), "success",
            detail: $"ended {today:yyyy-MM-dd}", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<AssignmentDetails>>> ListAssignmentsAsync(
        MembershipContext ctx, Guid? clinicId, CancellationToken ct = default)
    {
        if (!ctx.Has("pricing.read")) return Result<IReadOnlyList<AssignmentDetails>>.Fail(Errors.Forbidden());
        if (clinicId is not null)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<IReadOnlyList<AssignmentDetails>>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
        }
        var rows = await store.ListAssignmentsAsync(ctx.OrgId, clinicId, ct);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var details = new List<AssignmentDetails>();
        foreach (var row in rows.OrderByDescending(a => a.ValidFrom))
        {
            var clinic = await clinics.GetAsync(row.ClinicId, ct);
            var list = await lists.GetAsync(row.ListId, ct);
            var effectiveStatus = row.Status == CommercialStatuses.Active &&
                row.ValidFrom <= today && (row.ValidTo is null || today < row.ValidTo)
                ? "Active" : "Ended";
            details.Add(new AssignmentDetails(row.AssignmentId, row.ClinicId, clinic?.Name,
                row.ListId, list?.Name, row.ValidFrom, row.ValidTo, effectiveStatus, row.CreatedAtUtc));
        }
        return Result<IReadOnlyList<AssignmentDetails>>.Ok(details);
    }

    // ─────────────────────────────────────────────────────────────────────
    // Shared guards
    // ─────────────────────────────────────────────────────────────────────

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }
}

/// <summary>Provenance stamp for invoice lines (Feature 42). The charged amount
/// always comes from the accept-time case snapshot (A1); this JSON records where
/// the snapshot came from and — when the engine can still resolve them — the
/// commercial terms that were in force on the effective (accept) date, so a
/// historical invoice keeps showing exactly which price and which commercial
/// configuration applied when it was issued.</summary>
public static class CommercialSnapshot
{
    public static string AcceptTime(
        Guid caseLineId, decimal unitPrice, string? currency, DateTimeOffset now,
        CommercialQuote? terms = null) =>
        JsonSerializer.Serialize(new
        {
            engine = "accept-time-case-snapshot",
            version = 1,
            caseLineId,
            unitPrice,
            currency,
            capturedAtUtc = now,
            note = "Authoritative A1 snapshot; never recalculated from live commercial configuration.",
            commercialTerms = terms is null
                ? null
                : new
                {
                    effectiveDate = terms.EffectiveDate,
                    evaluatedAtUtc = terms.CalculatedAtUtc,
                    source = terms.Source,
                    sourceId = terms.SourceId,
                    engineUnitPrice = terms.UnitPrice,
                    quantity = terms.Quantity,
                    breakdown = terms.Breakdown.Select(s => new
                    {
                        s.Kind,
                        s.Label,
                        s.Detail,
                        s.SourceId,
                        s.Excluded
                    })
                }
        });
}
