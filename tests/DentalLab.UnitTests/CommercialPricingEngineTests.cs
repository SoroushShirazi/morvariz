// Feature 42: pure pricing-engine and commercial-rule tests (no I/O).
// Covers precedence, rule ordering, discount stacking, rounding, clamping,
// explanation steps, approval thresholds, and contract transitions.

using DentalLab.Application.Commercial;
using DentalLab.Domain.Commercial;

namespace DentalLab.UnitTests;

public sealed class CommercialPricingEngineTests
{
    private static readonly DateOnly Day = new(2026, 11, 10);
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 10, 0, 0, TimeSpan.Zero);

    private static CommercialContext Base(
        decimal basePrice = 100m,
        decimal? negotiated = null, string? negotiationId = null,
        decimal? contractPrice = null, decimal? contractDiscount = null, string? contractId = null,
        decimal? orgListPrice = null, string? orgListId = null,
        decimal? overridePrice = null,
        decimal? coveringListPrice = null, string? coveringListId = null,
        IReadOnlyList<PriceRule>? rules = null, IReadOnlyList<Discount>? discounts = null,
        int quantity = 2, Guid? clinicId = null) =>
        new(
            Guid.NewGuid(), "ZIR-CRWN", "Crown", basePrice, "USD", Day, clinicId, quantity,
            negotiated, negotiationId, contractPrice, contractDiscount, contractId,
            orgListPrice, orgListId, overridePrice, coveringListPrice, coveringListId,
            rules ?? [], discounts ?? []);

    private static PriceRule PercentRule(int priority, decimal value, Guid? id = null, string scope = PriceRuleScopes.All) => new()
    {
        RuleId = id ?? Guid.NewGuid(), Name = $"R{priority}", Type = PriceRuleTypes.Percentage,
        Value = value, Scope = scope, Priority = priority,
        ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue, Status = CommercialStatuses.Active
    };

    private static Discount PercentDiscount(decimal value, string stacking = DiscountStacking.All,
        Guid? id = null, decimal minAmount = 0, int minQuantity = 0) => new()
    {
        DiscountId = id ?? Guid.NewGuid(), Name = $"D{value}", Type = DiscountTypes.Percentage,
        Value = value, MinAmount = minAmount, MinQuantity = minQuantity,
        Stacking = stacking, ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue,
        Status = CommercialStatuses.Active
    };

    // ── Precedence ─────────────────────────────────────────────────────────

    [Fact]
    public void Negotiated_price_wins_over_everything()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(
            negotiated: 40m, negotiationId: "n1",
            contractPrice: 50m, contractId: "c1",
            orgListPrice: 60m, orgListId: "l1",
            overridePrice: 70m, coveringListPrice: 80m), Now);
        Assert.Equal(40m, quote.UnitPrice);
        Assert.Equal("negotiated-price", quote.Source);
        Assert.Equal("n1", quote.SourceId);
    }

    [Fact]
    public void Contract_price_wins_over_lists_and_override()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(
            contractPrice: 50m, contractId: "c1",
            orgListPrice: 60m, overridePrice: 70m, coveringListPrice: 80m), Now);
        Assert.Equal(50m, quote.UnitPrice);
        Assert.Equal("contract", quote.Source);
    }

    [Fact]
    public void Org_list_assignment_wins_over_legacy_sources()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(
            orgListPrice: 60m, orgListId: "l1", overridePrice: 70m, coveringListPrice: 80m), Now);
        Assert.Equal(60m, quote.UnitPrice);
        Assert.Equal("org-price-list", quote.Source);
    }

    [Fact]
    public void Legacy_order_override_then_covering_list_then_base()
    {
        var o = CommercialPricingEngine.Evaluate(Base(overridePrice: 70m, coveringListPrice: 80m), Now);
        Assert.Equal(70m, o.UnitPrice);
        Assert.Equal("clinic-override", o.Source);

        var l = CommercialPricingEngine.Evaluate(Base(coveringListPrice: 80m), Now);
        Assert.Equal(80m, l.UnitPrice);
        Assert.Equal("price-list", l.Source);

        var b = CommercialPricingEngine.Evaluate(Base(100m), Now);
        Assert.Equal(100m, b.UnitPrice);
        Assert.Equal("base-price", b.Source);
    }

    [Fact]
    public void Rules_apply_on_top_of_the_chosen_base_but_never_replace_it()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(
            negotiated: 40m, rules: [PercentRule(1, 10m)]), Now);
        Assert.Equal(44m, quote.UnitPrice); // 40 + 10%
        Assert.Equal("negotiated-price", quote.Source);
    }

    // ── Rule evaluation ────────────────────────────────────────────────────

    [Fact]
    public void Rules_apply_in_priority_then_id_order()
    {
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var quote = CommercialPricingEngine.Evaluate(Base(100m, rules:
        [
            PercentRule(2, 10m, id: id2),
            PercentRule(1, 10m, id: id1)
        ]), Now);
        // Priority 1 first: 100 → 110; priority 2: 110 → 121.
        Assert.Equal(121m, quote.UnitPrice);
    }

    [Fact]
    public void Equal_priority_ties_break_on_rule_id()
    {
        var first = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var second = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var quote = CommercialPricingEngine.Evaluate(Base(100m, rules:
        [
            PercentRule(1, 10m, id: second),
            PercentRule(1, 20m, id: first)
        ]), Now);
        // first (id 1) applies 20% → 120; second applies 10% → 132.
        Assert.Equal(132m, quote.UnitPrice);
    }

    [Fact]
    public void Fixed_rules_add_and_never_go_negative()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(100m, rules:
        [
            new PriceRule
            {
                RuleId = Guid.NewGuid(), Name = "Fix", Type = PriceRuleTypes.FixedAmount,
                Value = -500m, Scope = PriceRuleScopes.All, Priority = 1,
                ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue,
                Status = CommercialStatuses.Active
            }
        ]), Now);
        Assert.Equal(0m, quote.UnitPrice);
    }

    [Fact]
    public void Expired_and_archived_rules_are_excluded_with_reasons()
    {
        var expired = PercentRule(1, 10m);
        expired.ValidTo = Day.AddDays(-1);
        var archived = PercentRule(2, 20m);
        archived.Status = CommercialStatuses.Archived;
        var quote = CommercialPricingEngine.Evaluate(Base(100m, rules: [expired, archived]), Now);
        Assert.Equal(100m, quote.UnitPrice);
        Assert.Contains(quote.Breakdown, s => s.Kind == "excluded" && s.Excluded);
    }

    [Fact]
    public void Service_scoped_rule_only_applies_to_matching_item()
    {
        var itemId = Guid.NewGuid();
        var ctx = Base(100m, rules: [PercentRule(1, 10m, scope: PriceRuleScopes.Service)]);
        ctx = ctx with { ItemId = itemId };
        var rule = ctx.Rules[0] as PriceRule;
        var targetJson = System.Text.Json.JsonSerializer.Serialize(new List<string> { itemId.ToString() });
        var scoped = new CommercialContext(
            ctx.ItemId, ctx.ItemCode, ctx.ItemCategory, ctx.BasePrice, ctx.Currency, ctx.EffectiveDate,
            ctx.ClinicId, ctx.Quantity, ctx.NegotiatedUnitPrice, ctx.NegotiationId,
            ctx.ContractUnitPrice, ctx.ContractDiscountPercent, ctx.ContractId,
            ctx.OrgListUnitPrice, ctx.OrgListId, ctx.ClinicOverrideUnitPrice,
            ctx.CoveringListUnitPrice, ctx.CoveringListId,
            [new PriceRule
            {
                RuleId = rule!.RuleId, Name = rule.Name, Type = rule.Type, Value = rule.Value,
                Scope = rule.Scope, TargetJson = targetJson, ClinicScopeJson = "[]",
                Priority = rule.Priority, ValidFrom = rule.ValidFrom, ValidTo = rule.ValidTo,
                Status = rule.Status
            }],
            ctx.Discounts);
        var applied = CommercialPricingEngine.Evaluate(scoped, Now);
        Assert.Equal(110m, applied.UnitPrice);
        // The same rule against a DIFFERENT item id must not apply.
        var other = scoped with { ItemId = Guid.NewGuid() };
        Assert.Equal(100m, CommercialPricingEngine.Evaluate(other, Now).UnitPrice);
    }

    // ── Discounts ──────────────────────────────────────────────────────────

    [Fact]
    public void Percentage_discount_applies_to_line_amount()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(100m, quantity: 2,
            discounts: [PercentDiscount(10m)]), Now);
        Assert.Equal(200m, quote.ListAmount);
        Assert.Equal(20m, quote.DiscountTotal);
        Assert.Equal(180m, quote.LineTotal);
    }

    [Fact]
    public void Fixed_discount_clamps_to_remaining_amount()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(10m, quantity: 1,
            discounts: [new Discount
            {
                DiscountId = Guid.NewGuid(), Name = "Fix", Type = DiscountTypes.FixedAmount,
                Value = 500m, Stacking = DiscountStacking.All,
                ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue,
                Status = CommercialStatuses.Active
            }]), Now);
        Assert.Equal(0m, quote.LineTotal);
        Assert.Equal(10m, quote.DiscountTotal);
    }

    [Fact]
    public void Minimum_amount_and_quantity_eligibility()
    {
        var d = PercentDiscount(10m, minAmount: 500m, minQuantity: 3);
        var tooSmall = CommercialPricingEngine.Evaluate(Base(100m, quantity: 2, discounts: [d]), Now);
        Assert.Equal(200m, tooSmall.LineTotal);
        var enough = CommercialPricingEngine.Evaluate(Base(100m, quantity: 5, discounts: [d]), Now);
        Assert.Equal(450m, enough.LineTotal); // 500 − 10%
    }

    [Fact]
    public void All_stacking_applies_every_discount_sequentially()
    {
        var d1 = PercentDiscount(10m, id: Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var d2 = PercentDiscount(10m, id: Guid.Parse("00000000-0000-0000-0000-000000000002"));
        var quote = CommercialPricingEngine.Evaluate(Base(100m, quantity: 1, discounts: [d1, d2]), Now);
        // 100 → 90 (d1) → 81 (d2): sequential, never 100−20=80.
        Assert.Equal(81m, quote.LineTotal);
        Assert.Equal(19m, quote.DiscountTotal);
    }

    [Fact]
    public void None_stacking_applies_only_the_best_single_discount()
    {
        var d1 = PercentDiscount(5m, stacking: DiscountStacking.None,
            id: Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var d2 = PercentDiscount(15m, stacking: DiscountStacking.None,
            id: Guid.Parse("00000000-0000-0000-0000-000000000002"));
        var quote = CommercialPricingEngine.Evaluate(Base(100m, quantity: 1, discounts: [d1, d2]), Now);
        Assert.Equal(85m, quote.LineTotal);
        Assert.Equal(15m, quote.DiscountTotal);
    }

    [Fact]
    public void Restrictive_discount_chooses_the_larger_of_single_best_or_all_stack()
    {
        var none = PercentDiscount(12m, stacking: DiscountStacking.None,
            id: Guid.Parse("00000000-0000-0000-0000-000000000003"));
        var a1 = PercentDiscount(8m, id: Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var a2 = PercentDiscount(8m, id: Guid.Parse("00000000-0000-0000-0000-000000000002"));
        // None is a veto: even though the All-stack (100 → 92 → 84.64) is
        // larger than the single best 12, the eligible None blocks stacking.
        var quote = CommercialPricingEngine.Evaluate(Base(100m, quantity: 1, discounts: [none, a1, a2]), Now);
        Assert.Equal(88m, quote.LineTotal);
    }

    [Fact]
    public void Contract_discount_percent_applies_before_other_discounts()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(100m, quantity: 1,
            contractDiscount: 10m, contractId: "c1", discounts: [PercentDiscount(10m)]), Now);
        // List 100 → contract −10 → 90 → discount −9 → 81.
        Assert.Equal(81m, quote.LineTotal);
    }

    // ── Rounding ───────────────────────────────────────────────────────────

    [Fact]
    public void Rounding_is_four_decimals_away_from_zero()
    {
        Assert.Equal(100.3334m, CommercialPricingEngine.Round4(100.33335m));
        Assert.Equal(100.3333m, CommercialPricingEngine.Round4(100.33334m));
        Assert.Equal(-100.3334m, CommercialPricingEngine.Round4(-100.33335m));
    }

    [Fact]
    public void Line_total_rounds_per_line_after_discounts()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(33.3333m, quantity: 3,
            discounts: [PercentDiscount(7m)]), Now);
        Assert.Equal(99.9999m, quote.ListAmount);          // 33.3333 × 3, exact
        Assert.Equal(92.9999m, quote.LineTotal);           // 99.9999 − round4(6.999993) = 92.9999
    }

    [Fact]
    public void Explanation_contains_source_rule_discount_and_total_steps()
    {
        var quote = CommercialPricingEngine.Evaluate(Base(100m, quantity: 1,
            rules: [PercentRule(1, 10m)], discounts: [PercentDiscount(5m)]), Now);
        var kinds = quote.Breakdown.Select(s => s.Kind).ToList();
        Assert.Contains("base", kinds);
        Assert.Contains("rule", kinds);
        Assert.Contains("discount", kinds);
        Assert.Contains("total", kinds);
        Assert.Equal(104.5m, quote.LineTotal); // 110 − 5.5
    }

    [Fact]
    public void Determinism_same_inputs_same_steps()
    {
        var rules = new List<PriceRule> { PercentRule(1, 10m), PercentRule(2, 5m) };
        var discounts = new List<Discount> { PercentDiscount(10m), PercentDiscount(5m) };
        var a = CommercialPricingEngine.Evaluate(Base(100m, rules: rules, discounts: discounts), Now);
        var b = CommercialPricingEngine.Evaluate(Base(100m, rules: rules, discounts: discounts), Now);
        Assert.Equal(a.LineTotal, b.LineTotal);
        Assert.Equal(
            a.Breakdown.Select(s => $"{s.Kind}|{s.Label}|{s.After}").ToList(),
            b.Breakdown.Select(s => $"{s.Kind}|{s.Label}|{s.After}").ToList());
    }
}

public sealed class CommercialRulesTests
{
    [Fact]
    public void Approval_required_only_above_the_strictest_threshold()
    {
        var policies = new List<ApprovalPolicy>
        {
            new() { Dimension = ApprovalDimensions.PriceChangePercent, Threshold = 10m, Enabled = true },
            new() { Dimension = ApprovalDimensions.PriceChangePercent, Threshold = 25m, Enabled = true },
            new() { Dimension = ApprovalDimensions.DiscountPercent, Threshold = 5m, Enabled = true }
        };
        Assert.True(CommercialRules.RequiresApproval(policies, ApprovalDimensions.PriceChangePercent, 11m));
        Assert.False(CommercialRules.RequiresApproval(policies, ApprovalDimensions.PriceChangePercent, 10m));
        Assert.False(CommercialRules.RequiresApproval(policies, ApprovalDimensions.PriceChangePercent, 9m));
        Assert.True(CommercialRules.RequiresApproval(policies, ApprovalDimensions.DiscountPercent, 6m));
    }

    [Fact]
    public void Disabled_policies_never_require_approval()
    {
        var policies = new List<ApprovalPolicy>
        {
            new() { Dimension = ApprovalDimensions.PriceChangePercent, Threshold = 1m, Enabled = false }
        };
        Assert.False(CommercialRules.RequiresApproval(policies, ApprovalDimensions.PriceChangePercent, 50m));
    }

    [Fact]
    public void Percentage_difference_is_null_on_zero_base()
    {
        Assert.Null(CommercialRules.PercentageDifference(0m, 100m));
        Assert.Equal(25m, CommercialRules.PercentageDifference(80m, 100m));
        Assert.Equal(-50m, CommercialRules.PercentageDifference(200m, 100m));
    }

    [Fact]
    public void Overlap_uses_half_open_intervals()
    {
        var d1 = new DateOnly(2026, 1, 1);
        var d2 = new DateOnly(2026, 1, 31);
        // [Jan 1, Jan 31) touches [Jan 31, ...) → NOT an overlap.
        Assert.False(CommercialRules.Overlaps(d1, d2, d2, null));
        // [Jan 1, Jan 31) vs [Jan 30, ...) → overlap.
        Assert.True(CommercialRules.Overlaps(d1, d2, d2.AddDays(-1), null));
        // Open-ended both → overlap.
        Assert.True(CommercialRules.Overlaps(d1, null, d2, null));
    }

    [Theory]
    [InlineData("Draft", "Active", true)]
    [InlineData("Draft", "Archived", true)]
    [InlineData("Active", "Suspended", true)]
    [InlineData("Active", "Terminated", true)]
    [InlineData("Active", "Expired", true)]
    [InlineData("Suspended", "Active", true)]
    [InlineData("Suspended", "Terminated", true)]
    [InlineData("Terminated", "Archived", true)]
    [InlineData("Expired", "Archived", true)]
    [InlineData("Draft", "Terminated", false)]
    [InlineData("Suspended", "Draft", false)]
    [InlineData("Active", "Draft", false)]
    [InlineData("Archived", "Active", false)]
    [InlineData("Terminated", "Active", false)]
    public void Contract_transition_table(string from, string to, bool expected) =>
        Assert.Equal(expected, CommercialRules.IsValidContractTransition(from, to));
}
