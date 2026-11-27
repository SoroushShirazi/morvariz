// FIN-1 domain money discipline (REQ-FIN-01..04).
// Pure, dependency-free invoice/payment invariants. Additive by design: the
// service layer (FinanceService) is the current enforcer; these helpers give
// the domain its own executable statement of the same rules so unit tests can
// pin them without I/O and future refactors cannot silently drift.
// All money is decimal(19,4); rounding is Round4 = AwayFromZero. There is no
// float/double anywhere in the money path by convention — see the audit in
// docs/engineering/domain-finance.md and the reflection test in
// FinanceDomainTests.cs that fails the build if a floating-point money
// property is ever introduced.

using System.Text.RegularExpressions;

namespace DentalLab.Domain.Finance;

public static partial class FinanceMoney
{
    public const int Scale = 4;
    public const decimal MaxMoney = 999_999_999m;

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CurrencyCodeRegex();

    // ISO-4217 zero-decimal codes (no minor unit): amounts must be whole units.
    // Mirrors FinanceService.ZeroDecimalCurrencies; duplicated (not shared) so
    // the domain stays dependency-free.
    private static readonly HashSet<string> ZeroDecimalCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "BIF", "CLP", "DJF", "GNF", "ISK", "JPY", "KMF", "KRW",
        "PYG", "RWF", "UGX", "UYI", "VND", "VUV", "XAF", "XOF", "XPF"
    };

    /// <summary>Canonical money rounding: 4 decimals, AwayFromZero. Identity for
    /// any value already at scale ≤ 4, so applying it to stored values never changes them.</summary>
    public static decimal Round4(decimal value) =>
        decimal.Round(value, Scale, MidpointRounding.AwayFromZero);

    /// <summary>True when the value carries more precision than decimal(19,4) storage.</summary>
    public static bool HasExcessScale(decimal value) =>
        ((decimal.GetBits(value)[3] >> 16) & 0xFF) > Scale;

    public static string NormalizeCurrency(string? value) =>
        (value ?? string.Empty).Trim().ToUpperInvariant();

    public static bool IsValidCurrencyCode(string? currency) =>
        CurrencyCodeRegex().IsMatch(NormalizeCurrency(currency));

    /// <summary>Zero-decimal currencies (JPY, KRW, …) take whole units only.</summary>
    public static bool RespectsMinorUnits(decimal amount, string? currency) =>
        !ZeroDecimalCurrencies.Contains(NormalizeCurrency(currency))
        || decimal.Truncate(amount) == amount;

    /// <summary>ISO-4217 currencies whose minor unit is 1/1000 (three decimals).
    /// All others default to two decimals, matching how money is presented.</summary>
    private static readonly HashSet<string> ThreeDecimalCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "BHD", "IQD", "JOD", "KWD", "LYD", "OMR", "TND"
    };

    /// <summary>Decimal places a currency's minor unit carries (0, 2 or 3).</summary>
    public static int MinorUnit(string? currency)
    {
        var normalized = NormalizeCurrency(currency);
        if (ZeroDecimalCurrencies.Contains(normalized)) return 0;
        return ThreeDecimalCurrencies.Contains(normalized) ? 3 : 2;
    }

    /// <summary>Quantizes money to the currency's minor unit (AwayFromZero at the tie).
    /// Stored values may be decimal(19,4); every figure a person sees or pays must agree
    /// with this projection so a displayed total can always be settled exactly.</summary>
    public static decimal RoundToMinorUnit(decimal value, string? currency) =>
        decimal.Round(value, MinorUnit(currency), MidpointRounding.AwayFromZero);

    /// <summary>Smallest payable unit for the currency: 1 (zero-decimal), 0.001 or 0.01.</summary>
    public static decimal MinimumUnit(string? currency) => MinorUnit(currency) switch
    {
        0 => 1m,
        3 => 0.001m,
        _ => 0.01m
    };

    /// <summary>Payment-amount guard at the currency boundary: the amount must be a whole
    /// multiple of the minor unit, so stored payments, displayed totals and settling
    /// amounts all live on the same grid. Sub-unit amounts are named as such.</summary>
    public static string? CheckPaymentAmount(decimal amount, string? currency)
    {
        if (!IsValidCurrencyCode(currency)) return "Currency must be a 3-letter ISO code.";
        if (HasExcessScale(amount)) return "Amount supports at most 4 decimal places.";
        var normalized = NormalizeCurrency(currency);
        var unit = MinimumUnit(currency);
        if (amount < unit)
            return $"Payment of {amount:0.####} {normalized} is below the minimum unit {unit:0.###} {normalized}.";
        if (RoundToMinorUnit(amount, currency) != amount)
            return $"Payment amount must be a whole multiple of {unit:0.###} {normalized}.";
        return null;
    }

    /// <summary>Returns null when the currency+amount pair is storable, else the reason.</summary>
    public static string? CheckCurrencyAmount(decimal amount, string? currency)
    {
        if (!IsValidCurrencyCode(currency))
            return "Currency must be a 3-letter ISO code.";
        if (HasExcessScale(amount))
            return "Amount supports at most 4 decimal places.";
        if (!RespectsMinorUnits(amount, currency))
            return $"Amount has more precision than {NormalizeCurrency(currency)} allows.";
        return null;
    }

    /// <summary>Per-line charge. Guards close the holes a raw snapshot*qty
    /// computation leaves open (negative/zero quantities, negative prices).</summary>
    public static string? CheckLine(int quantity, decimal unitPrice, string? currency)
    {
        if (quantity < 1)
            return "Line quantity must be at least 1.";
        if (unitPrice < 0 || unitPrice > MaxMoney)
            return "Line unit price must be between 0 and 999,999,999.";
        return CheckCurrencyAmount(unitPrice, currency);
    }

    public static decimal LineTotal(int quantity, decimal unitPrice) =>
        Round4(unitPrice * quantity);

    /// <summary>Header discount guards: never negative, never above the subtotal.</summary>
    public static string? CheckDiscount(decimal discountAmount, decimal subtotal)
    {
        if (discountAmount < 0)
            return "Discount cannot be negative.";
        if (HasExcessScale(discountAmount))
            return "Discount supports at most 4 decimal places.";
        if (discountAmount > subtotal)
            return "Discount cannot exceed the subtotal.";
        return null;
    }

    /// <summary>Invoice consistency: subtotal is the exact line sum and
    /// total is subtotal minus discount. No tax step exists (A-tax: the
    /// product prices tax-inclusively; see docs/engineering/domain-finance.md).</summary>
    public static string? CheckInvoiceTotals(
        decimal subtotal, decimal discountAmount, decimal total,
        IEnumerable<decimal>? lineTotals = null)
    {
        if (HasExcessScale(subtotal) || HasExcessScale(total))
            return "Invoice totals support at most 4 decimal places.";
        if (lineTotals is not null)
        {
            decimal sum = 0m;
            foreach (var line in lineTotals) sum += line;
            if (sum != subtotal)
                return $"Subtotal {subtotal:0.####} does not equal the sum of lines {sum:0.####}.";
        }
        if (subtotal - discountAmount != total)
            return $"Total {total:0.####} does not equal subtotal minus discount ({subtotal:0.####} - {discountAmount:0.####}).";
        if (total < 0)
            return "Invoice total cannot be negative.";
        return null;
    }

    public static decimal Balance(decimal total, decimal paid) => total - paid;

    /// <summary>Payment guards: positive, on-scale, and never above the
    /// outstanding balance (overpayment is rejected outright, never credited).</summary>
    public static string? CheckPayment(decimal amount, decimal balance, string? currency)
    {
        if (amount <= 0)
            return "Payment amount must be positive.";
        var currencyError = CheckCurrencyAmount(amount, currency);
        if (currencyError is not null) return currencyError;
        if (amount > balance)
            return $"Payment of {amount:0.00} exceeds the outstanding balance of {balance:0.00}.";
        return null;
    }

    // ── Lifecycle guards (issue-twice impossible, terminal states terminal) ──

    /// <summary>Only draft invoices can be issued. Any second issue attempt —
    /// same or concurrent caller — fails this check at the domain level.</summary>
    public static bool CanIssue(InvoiceStatus status) => status == InvoiceStatus.Draft;

    public static string? CheckIssue(InvoiceStatus status) => status switch
    {
        InvoiceStatus.Draft => null,
        _ => $"Only draft invoices can be issued (current: {status})."
    };

    /// <summary>Paid invoices are terminal; invoices with recorded payments
    /// cannot be cancelled (credit/refund instead); drafts/issued/partially-paid
    /// with zero paid cancel with a reason.</summary>
    public static string? CheckCancel(InvoiceStatus status, decimal paidTotal) => status switch
    {
        InvoiceStatus.Paid => "Paid invoices cannot be cancelled.",
        InvoiceStatus.Cancelled => "Invoice is already cancelled.",
        _ when paidTotal > 0 => "Invoices with recorded payments cannot be cancelled; issue a credit/refund instead.",
        _ => null
    };

    /// <summary>Payments land only on live receivables: drafts owe nothing yet,
    /// paid/cancelled rows are settled or void.</summary>
    public static string? CheckPaymentTarget(InvoiceStatus status) =>
        status is InvoiceStatus.Issued or InvoiceStatus.PartiallyPaid
            ? null
            : $"Payments require an issued invoice (current: {status}).";

    /// <summary>Status after applying a payment that already passed
    /// CheckPayment: exact cover (or rounding-exact cover) → Paid, otherwise
    /// the invoice becomes/stays PartiallyPaid.</summary>
    public static InvoiceStatus StatusAfterPayment(
        InvoiceStatus current, decimal total, decimal paidBefore, decimal amount)
    {
        var paid = paidBefore + amount;
        if (paid >= total) return InvoiceStatus.Paid;
        return current == InvoiceStatus.Issued ? InvoiceStatus.PartiallyPaid : current;
    }
}
