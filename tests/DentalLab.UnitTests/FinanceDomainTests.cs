// Finance/Commercial domain money consistency (property-style, no I/O).
// Pins the rules catalogued in docs/engineering/domain-finance.md:
// decimal-only money, Round4 AwayFromZero with per-line timing, discount
// order of operations, negative/zero rejection, over-payment rejection,
// issue-twice impossibility, single-currency handling, and effective-date
// window semantics.

using DentalLab.Application.Commercial;
using DentalLab.Domain.Commercial;
using DentalLab.Domain.Finance;

namespace DentalLab.UnitTests;

public sealed class FinanceDomainTests
{
    // ── 1. decimal vs float: fail on any floating-point money ─────────────

    [Fact]
    public void No_floating_point_properties_in_finance_or_commercial_domain()
    {
        var domain = typeof(Invoice).Assembly;
        var floatKinds = new HashSet<Type> { typeof(float), typeof(double) };
        var offenders = domain.GetTypes()
            .Where(t => t.IsClass && t.Namespace is not null &&
                (t.Namespace == "DentalLab.Domain.Finance" || t.Namespace == "DentalLab.Domain.Commercial"))
            .SelectMany(t => t.GetProperties().Select(p => new { Type = t, Prop = p }))
            .Where(x => floatKinds.Contains(x.Prop.PropertyType) ||
                (x.Prop.PropertyType.IsGenericType &&
                 x.Prop.PropertyType.GetGenericTypeDefinition() == typeof(Nullable<>) &&
                 floatKinds.Contains(Nullable.GetUnderlyingType(x.Prop.PropertyType)!)))
            .Select(x => $"{x.Type.Name}.{x.Prop.Name}: {x.Prop.PropertyType.Name}")
            .ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void Money_shaped_properties_are_decimal()
    {
        var domain = typeof(Invoice).Assembly;
        string[] moneyNames = ["Price", "Amount", "Total", "Subtotal", "Discount", "Threshold", "Balance", "Value", "MinAmount"];
        var moneyProps = domain.GetTypes()
            .Where(t => t.IsClass && t.Namespace is not null &&
                (t.Namespace == "DentalLab.Domain.Finance" || t.Namespace == "DentalLab.Domain.Commercial"))
            .SelectMany(t => t.GetProperties())
            .Where(p => moneyNames.Any(n =>
                p.Name.EndsWith(n, StringComparison.Ordinal) || p.Name == n))
            .ToList();
        Assert.NotEmpty(moneyProps); // guard: the test is actually scanning something
        foreach (var p in moneyProps)
        {
            var underlying = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            Assert.True(underlying == typeof(decimal),
                $"{p.DeclaringType!.Name}.{p.Name} must be decimal, found {p.PropertyType.Name}");
        }
    }

    // ── 2. Rounding mode + timing ─────────────────────────────────────────

    [Fact]
    public void Round4_is_away_from_zero_at_the_tie()
    {
        Assert.Equal(100.3334m, FinanceMoney.Round4(100.33335m));
        Assert.Equal(100.3333m, FinanceMoney.Round4(100.33334m));
        Assert.Equal(-100.3334m, FinanceMoney.Round4(-100.33335m));
        Assert.Equal(10.0001m, FinanceMoney.Round4(10.00005m));
        Assert.Equal(1.005m, FinanceMoney.Round4(1.005m)); // exact at scale: identity
    }

    [Fact]
    public void Rounding_is_identity_for_stored_scale_values()
    {
        var rng = new Random(42);
        for (var i = 0; i < 200; i++)
        {
            var v = Math.Round((decimal)rng.NextDouble() * 1000m, 4);
            Assert.Equal(v, FinanceMoney.Round4(v));
        }
    }

    [Fact]
    public void Engine_rounds_unit_before_multiplying_by_quantity()
    {
        // Unit with a 5th-decimal tie must round first: per-line timing.
        var ctx = QuoteContext(unitPrice: 10.00005m, quantity: 3);
        var quote = CommercialPricingEngine.Evaluate(ctx, Now);
        Assert.Equal(10.0001m, quote.UnitPrice);
        Assert.Equal(30.0003m, quote.ListAmount); // 10.0001 × 3, not round4(10.00005 × 3)
    }

    // ── 3. total == sum(lines) under odd rates (property) ─────────────────

    public static TheoryData<decimal, int> OddRates() => new()
    {
        { 7.5m, 3 }, { 13m, 2 }, { 7.5m, 7 }, { 13m, 13 }, { 2.375m, 9 }, { 0.5m, 1 },
    };

    [Theory]
    [MemberData(nameof(OddRates))]
    public void Engine_quote_fields_are_internally_consistent(decimal rate, int quantity)
    {
        var ctx = QuoteContext(
            unitPrice: 33.3333m, quantity: quantity,
            rules: [PercentRule(7.5m)],
            discounts: [PercentDiscount(rate)]);
        var q = CommercialPricingEngine.Evaluate(ctx, Now);
        Assert.Equal(CommercialMoney.ListAmount(q.UnitPrice, quantity), q.ListAmount);
        Assert.Equal(CommercialMoney.LineTotal(q.ListAmount, q.DiscountTotal), q.LineTotal);
        Assert.InRange(q.LineTotal, 0m, q.ListAmount);
        Assert.InRange(q.DiscountTotal, 0m, q.ListAmount);
    }

    [Fact]
    public void Invoice_total_always_equals_line_sum_minus_discount_fuzz()
    {
        var rng = new Random(7);
        for (var i = 0; i < 300; i++)
        {
            var lineCount = rng.Next(1, 6);
            var lines = new List<decimal>();
            decimal subtotal = 0m;
            for (var l = 0; l < lineCount; l++)
            {
                var qty = rng.Next(1, 10);
                var unit = Math.Round((decimal)rng.NextDouble() * 500m, 4);
                var line = FinanceMoney.LineTotal(qty, unit);
                Assert.Null(FinanceMoney.CheckLine(qty, unit, "USD"));
                lines.Add(line);
                subtotal += line;
            }
            // Discount: exact-scale fraction of the subtotal (odd rates included).
            var pct = new[] { 0m, 7.5m, 13m, 2.375m, 100m }[rng.Next(5)];
            var discount = FinanceMoney.Round4(subtotal * pct / 100m);
            var total = subtotal - discount;
            Assert.Null(FinanceMoney.CheckDiscount(discount, subtotal));
            Assert.Null(FinanceMoney.CheckInvoiceTotals(subtotal, discount, total, lines));
            Assert.Equal(lines.Sum(), subtotal);
            Assert.Equal(subtotal - discount, total);
        }
    }

    [Fact]
    public void Discount_stacking_matches_engine_for_odd_rates()
    {
        // Cross-check: domain StackedTotal must agree with the engine's
        // DiscountTotal for identical inputs (contract discount excluded).
        var rng = new Random(11);
        for (var i = 0; i < 100; i++)
        {
            var baseAmount = Math.Round((decimal)rng.NextDouble() * 1000m + 1m, 4);
            var count = rng.Next(1, 4);
            var specs = new List<(string Stacking, string Type, decimal Value)>();
            var engineDiscounts = new List<Discount>();
            for (var d = 0; d < count; d++)
            {
                var stacking = new[] { DiscountStacking.All, DiscountStacking.BestOnly, DiscountStacking.None }[rng.Next(3)];
                var type = rng.Next(2) == 0 ? DiscountTypes.Percentage : DiscountTypes.FixedAmount;
                var value = type == DiscountTypes.Percentage
                    ? new[] { 7.5m, 13m, 2.375m, 5m, 50m }[rng.Next(5)]
                    : Math.Round((decimal)rng.NextDouble() * baseAmount, 4);
                var id = Guid.NewGuid();
                specs.Add((stacking, type, value));
                engineDiscounts.Add(new Discount
                {
                    DiscountId = id, Name = $"D{d}", Type = type, Value = value,
                    Stacking = stacking, ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue,
                    Status = CommercialStatuses.Active
                });
            }
            // Engine applies All-stack in DiscountId order: feed the same order.
            var ordered = engineDiscounts.OrderBy(d => d.DiscountId).ToList();
            var orderedSpecs = ordered
                .Select(d => specs[engineDiscounts.IndexOf(d)]).ToList();
            var ctx = QuoteContext(100m, 1, discounts: ordered);
            // Rebuild context with baseAmount as the list amount: unit = baseAmount, qty 1.
            ctx = ctx with { BasePrice = baseAmount };
            var quote = CommercialPricingEngine.Evaluate(ctx, Now);
            var expected = CommercialMoney.StackedTotal(orderedSpecs, quote.ListAmount);
            Assert.Equal(expected, quote.DiscountTotal);
        }
    }

    // ── 4. issue-twice impossible at domain level ─────────────────────────

    [Theory]
    [InlineData(InvoiceStatus.Draft, true)]
    [InlineData(InvoiceStatus.Issued, false)]
    [InlineData(InvoiceStatus.PartiallyPaid, false)]
    [InlineData(InvoiceStatus.Paid, false)]
    [InlineData(InvoiceStatus.Cancelled, false)]
    public void Only_drafts_can_be_issued(InvoiceStatus status, bool expected)
    {
        Assert.Equal(expected, FinanceMoney.CanIssue(status));
        Assert.Equal(expected, FinanceMoney.CheckIssue(status) is null);
    }

    [Fact]
    public void Issue_twice_lifecycle_is_rejected()
    {
        var status = InvoiceStatus.Draft;
        Assert.Null(FinanceMoney.CheckIssue(status)); // first issue: allowed
        status = InvoiceStatus.Issued;
        Assert.NotNull(FinanceMoney.CheckIssue(status)); // second issue: rejected
        Assert.NotNull(FinanceMoney.CheckPaymentTarget(InvoiceStatus.Draft)); // drafts owe nothing
        Assert.Null(FinanceMoney.CheckPaymentTarget(InvoiceStatus.Issued));
        Assert.NotNull(FinanceMoney.CheckPaymentTarget(InvoiceStatus.Paid));
        Assert.NotNull(FinanceMoney.CheckPaymentTarget(InvoiceStatus.Cancelled));
    }

    // ── 5. over-payment rejected ──────────────────────────────────────────

    [Fact]
    public void Payment_above_balance_is_rejected()
    {
        const decimal total = 180.00m;
        const decimal paid = 50.00m;
        var balance = FinanceMoney.Balance(total, paid);
        Assert.Equal(130.00m, balance);
        Assert.NotNull(FinanceMoney.CheckPayment(130.0001m, balance, "USD"));
        Assert.NotNull(FinanceMoney.CheckPayment(1000m, balance, "USD"));
        Assert.Null(FinanceMoney.CheckPayment(130.00m, balance, "USD")); // exact cover: ok
        Assert.Null(FinanceMoney.CheckPayment(0.0001m, balance, "USD")); // smallest tick: ok
    }

    [Fact]
    public void Non_positive_or_overscale_payments_are_rejected()
    {
        Assert.NotNull(FinanceMoney.CheckPayment(0m, 100m, "USD"));
        Assert.NotNull(FinanceMoney.CheckPayment(-5m, 100m, "USD"));
        Assert.NotNull(FinanceMoney.CheckPayment(10.00001m, 100m, "USD"));
    }

    [Fact]
    public void Payment_amounts_must_sit_on_the_minor_unit_grid()
    {
        Assert.Null(FinanceMoney.CheckPaymentAmount(200m, "USD"));
        Assert.Null(FinanceMoney.CheckPaymentAmount(0.01m, "USD"));
        var below = FinanceMoney.CheckPaymentAmount(0.006m, "USD");
        Assert.NotNull(below);
        Assert.Contains("minimum unit", below);
        // 10.005 is above the unit but not representable at two decimals.
        Assert.NotNull(FinanceMoney.CheckPaymentAmount(10.005m, "USD"));
        Assert.Null(FinanceMoney.CheckPaymentAmount(100m, "JPY"));
        Assert.NotNull(FinanceMoney.CheckPaymentAmount(0.5m, "JPY"));
        Assert.Null(FinanceMoney.CheckPaymentAmount(1.234m, "KWD"));
        Assert.NotNull(FinanceMoney.CheckPaymentAmount(1.2345m, "KWD"));
    }

    [Fact]
    public void Money_is_quantized_to_the_currency_minor_unit()
    {
        // A 4-dp total shown as 100.00 must also be settleable as 100.00.
        Assert.Equal(100.00m, FinanceMoney.RoundToMinorUnit(99.996m, "USD"));
        Assert.Equal(2, FinanceMoney.MinorUnit("USD"));
        Assert.Equal(0, FinanceMoney.MinorUnit("jpy"));
        Assert.Equal(3, FinanceMoney.MinorUnit("KWD"));
        Assert.Equal(100m, FinanceMoney.RoundToMinorUnit(99.6m, "JPY"));
        Assert.Equal(1.235m, FinanceMoney.RoundToMinorUnit(1.2345m, "KWD"));

        var total = FinanceMoney.RoundToMinorUnit(99.996m, "USD");
        var balance = FinanceMoney.Balance(total, 0m);
        Assert.Equal(100m, balance);
        Assert.Null(FinanceMoney.CheckPayment(100m, balance, "USD"));
        // The same value a 2-dp UI can enter also settles exactly.
        Assert.Null(FinanceMoney.CheckPayment(99.99m, balance, "USD"));
    }

    [Fact]
    public void Status_after_payment_derives_paid_vs_partial()
    {
        Assert.Equal(InvoiceStatus.Paid,
            FinanceMoney.StatusAfterPayment(InvoiceStatus.Issued, 100m, 60m, 40m));
        Assert.Equal(InvoiceStatus.PartiallyPaid,
            FinanceMoney.StatusAfterPayment(InvoiceStatus.Issued, 100m, 60m, 10m));
        Assert.Equal(InvoiceStatus.PartiallyPaid,
            FinanceMoney.StatusAfterPayment(InvoiceStatus.PartiallyPaid, 100m, 60m, 10m));
    }

    [Fact]
    public void Cancel_guards_terminal_and_paid_states()
    {
        Assert.NotNull(FinanceMoney.CheckCancel(InvoiceStatus.Paid, 100m));
        Assert.NotNull(FinanceMoney.CheckCancel(InvoiceStatus.Cancelled, 0m));
        Assert.NotNull(FinanceMoney.CheckCancel(InvoiceStatus.Issued, 10m)); // paid rows exist
        Assert.Null(FinanceMoney.CheckCancel(InvoiceStatus.Issued, 0m));
        Assert.Null(FinanceMoney.CheckCancel(InvoiceStatus.Draft, 0m));
    }

    // ── 6. zero/negative rejected ─────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Zero_or_negative_quantities_are_rejected(int quantity)
    {
        Assert.NotNull(FinanceMoney.CheckLine(quantity, 10m, "USD"));
    }

    [Fact]
    public void Negative_unit_price_is_rejected_zero_is_allowed()
    {
        Assert.NotNull(FinanceMoney.CheckLine(1, -0.0001m, "USD"));
        Assert.Null(FinanceMoney.CheckLine(1, 0m, "USD")); // free lines exist (negotiated 0)
    }

    [Fact]
    public void Negative_or_excessive_discounts_are_rejected()
    {
        Assert.NotNull(FinanceMoney.CheckDiscount(-1m, 100m));
        Assert.NotNull(FinanceMoney.CheckDiscount(100.0001m, 100m));
        Assert.NotNull(FinanceMoney.CheckDiscount(0.00001m, 100m)); // sub-tick precision
        Assert.Null(FinanceMoney.CheckDiscount(0m, 100m));
        Assert.Null(FinanceMoney.CheckDiscount(100m, 100m)); // full discount: ok
    }

    // ── 7. currency handling ──────────────────────────────────────────────

    [Theory]
    [InlineData("usd", "USD")]
    [InlineData(" USD ", "USD")]
    [InlineData("jpy", "JPY")]
    public void Currency_normalizes_to_upper_invariant(string raw, string expected)
    {
        Assert.Equal(expected, FinanceMoney.NormalizeCurrency(raw));
        Assert.True(FinanceMoney.IsValidCurrencyCode(raw));
    }

    [Theory]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("")]
    [InlineData("US1")]
    [InlineData(null)]
    public void Invalid_currency_codes_are_rejected(string? code)
    {
        Assert.False(FinanceMoney.IsValidCurrencyCode(code));
        Assert.NotNull(FinanceMoney.CheckCurrencyAmount(10m, code));
    }

    [Fact]
    public void Zero_decimal_currencies_take_whole_units_only()
    {
        Assert.NotNull(FinanceMoney.CheckCurrencyAmount(100.5m, "JPY"));
        Assert.Null(FinanceMoney.CheckCurrencyAmount(100m, "JPY"));
        Assert.Null(FinanceMoney.CheckCurrencyAmount(100.5m, "USD"));
        Assert.Null(FinanceMoney.CheckCurrencyAmount(100.0001m, "USD"));
        Assert.NotNull(FinanceMoney.CheckCurrencyAmount(100.00001m, "USD"));
    }

    // ── 8. effective-date windows ─────────────────────────────────────────

    [Fact]
    public void Inclusive_windows_cover_both_endpoints()
    {
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 1, 31);
        Assert.True(CommercialMoney.CoversInclusive(from, to, from));
        Assert.True(CommercialMoney.CoversInclusive(from, to, to));
        Assert.False(CommercialMoney.CoversInclusive(from, to, to.AddDays(1)));
        Assert.False(CommercialMoney.CoversInclusive(from, to, from.AddDays(-1)));
    }

    [Fact]
    public void Touching_windows_overlap_inclusively_half_open_says_otherwise()
    {
        // Hole documented: resolution matches windows inclusively
        // (ValidFrom <= date <= ValidTo), so [Jan 1, Jan 31] and
        // [Jan 31, Feb 28] BOTH claim Jan 31 — yet CommercialRules.Overlaps
        // (half-open, ValidTo exclusive) reports no overlap, so the
        // supersede/activation overlap check does not fire for this pair.
        var aFrom = new DateOnly(2026, 1, 1);
        var aTo = new DateOnly(2026, 1, 31);
        var bFrom = new DateOnly(2026, 1, 31);
        var bTo = new DateOnly(2026, 2, 28);
        Assert.True(CommercialMoney.OverlapsInclusive(aFrom, aTo, bFrom, bTo));
        Assert.False(CommercialRules.Overlaps(aFrom, aTo, bFrom, bTo));
        // Genuinely disjoint windows agree in both systems.
        Assert.False(CommercialMoney.OverlapsInclusive(aFrom, aTo, bTo.AddDays(1), null));
        Assert.False(CommercialRules.Overlaps(aFrom, aTo, bTo.AddDays(1), null));
        Assert.True(CommercialMoney.OverlapsInclusive(aFrom, null, bFrom, null));
    }

    [Fact]
    public void Stacking_policy_prefers_best_single_on_ties()
    {
        // 12% single vs 8%+8% sequential (15.36% combined): stack wins.
        var specs = new List<(string, string, decimal)>
        {
            (DiscountStacking.BestOnly, DiscountTypes.Percentage, 12m),
            (DiscountStacking.All, DiscountTypes.Percentage, 8m),
            (DiscountStacking.All, DiscountTypes.Percentage, 8m),
        };
        Assert.Equal(15.36m, CommercialMoney.StackedTotal(specs, 100m));
        // None stacking vetoes: largest single reduction applies.
        var veto = new List<(string, string, decimal)>
        {
            (DiscountStacking.None, DiscountTypes.Percentage, 12m),
            (DiscountStacking.All, DiscountTypes.Percentage, 8m),
            (DiscountStacking.All, DiscountTypes.Percentage, 8m),
        };
        Assert.Equal(12m, CommercialMoney.StackedTotal(veto, 100m));
    }

    // ── helpers ───────────────────────────────────────────────────────────

    private static readonly DateTimeOffset Now = new(2026, 11, 10, 10, 0, 0, TimeSpan.Zero);

    private static CommercialContext QuoteContext(
        decimal unitPrice, int quantity,
        IReadOnlyList<PriceRule>? rules = null,
        IReadOnlyList<Discount>? discounts = null) => new(
            Guid.NewGuid(), "ZIR-CRWN", "Crown", unitPrice, "USD",
            new DateOnly(2026, 11, 10), null, quantity,
            null, null, null, null, null, null, null, null, null, null,
            rules ?? [], discounts ?? []);

    private static PriceRule PercentRule(decimal value) => new()
    {
        RuleId = Guid.NewGuid(), Name = "R", Type = PriceRuleTypes.Percentage,
        Value = value, Scope = PriceRuleScopes.All, Priority = 1,
        ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue,
        Status = CommercialStatuses.Active
    };

    private static Discount PercentDiscount(decimal value) => new()
    {
        DiscountId = Guid.NewGuid(), Name = "D", Type = DiscountTypes.Percentage,
        Value = value, Stacking = DiscountStacking.All,
        ValidFrom = DateOnly.MinValue, ValidTo = DateOnly.MaxValue,
        Status = CommercialStatuses.Active
    };
}
