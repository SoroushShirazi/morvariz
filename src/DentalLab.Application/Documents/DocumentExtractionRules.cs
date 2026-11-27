// MP24: deterministic extraction rules. Nothing here is an LLM, OCR engine or
// embedding model. Rules are explicit, bounded and always leave the original
// value intact; uncertain dates stay unnormalized instead of being invented.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DentalLab.Domain.Documents;

namespace DentalLab.Application.Documents;

public sealed record SourceLine(int? PageNumber, int Ordinal, string Text, string? SectionTitle);

public sealed record CandidateDraft(
    string FieldKey, string? OriginalValue, string? NormalizedValue,
    string? SourceText, int? PageNumber, string Method);

public sealed record ClassificationSuggestion(
    DocumentFamily Family, DocumentSubtype Subtype, string Method, string Evidence);

public sealed record ExtractionOutcome(
    ClassificationSuggestion? Classification, IReadOnlyList<CandidateDraft> Candidates);

public static partial class DocumentExtractionRules
{
    public const string RuleVersion = "det-rules-2026.11.1";
    public const int MaxSourceChars = 400_000;
    public const int MaxLinesScanned = 4_000;

    [GeneratedRegex(@"^\s*(?<k>[^:=]{2,60})\s*[:=]\s*(?<v>.{1,300})\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyValue();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F]", RegexOptions.CultureInvariant)]
    private static partial Regex ControlChars();

    private sealed record FieldRule(
        string FieldKey, string[] Labels, Func<string, string?>? Normalize);

    private static readonly FieldRule[] FieldRules =
    [
        new(DocumentMetadataField.Title, ["title", "document title", "عنوان", "عنوان سند"], null),
        new(DocumentMetadataField.DocumentNumber,
            ["document no", "document number", "document id", "doc no", "doc. no", "doc number",
             "شماره سند", "شناسه سند"], CleanIdentifier),
        new(DocumentMetadataField.DeclaredRevision,
            ["revision", "rev", "rev.", "revision no", "revision number", "version", "نسخه سند", "ویرایش"],
            CleanIdentifier),
        new(DocumentMetadataField.PublicationDate,
            ["publication date", "published", "issue date", "issued", "تاریخ انتشار"], NormalizeDate),
        new(DocumentMetadataField.EffectiveDate,
            ["effective date", "valid from", "تاریخ اجرا"], NormalizeDate),
        new(DocumentMetadataField.ExpirationDate,
            ["expiration date", "expiry date", "expires", "valid until", "تاریخ انقضا"], NormalizeDate),
        new(DocumentMetadataField.ManufacturerName,
            ["manufacturer", "manufactured by", "produced by", "سازنده", "تولیدکننده"], CleanText),
        new(DocumentMetadataField.ProductName,
            ["product name", "product", "نام محصول", "محصول"], CleanText),
        new(DocumentMetadataField.ProductCode,
            ["product code", "catalog number", "catalog no", "catalog no.", "catalog #", "ref",
             "reference", "reference no", "کد محصول", "شماره کاتالوگ"], CleanIdentifier),
        new(DocumentMetadataField.Language,
            ["language", "document language", "زبان"], CleanIdentifier),
    ];

    private sealed record ClassificationRule(
        string[] Phrases, DocumentFamily Family, DocumentSubtype Subtype);

    // Strong phrases only: a single generic word never classifies a document.
    private static readonly ClassificationRule[] ClassificationRules =
    [
        new(["instructions for use", "instruction for use", "ifu",
             "دستورالعمل استفاده"], DocumentFamily.ProductDocumentation, DocumentSubtype.InstructionsForUse),
        new(["safety data sheet", "material safety data sheet", "sds",
             "برگه اطلاعات ایمنی"], DocumentFamily.Manufacturer, DocumentSubtype.SafetyDocument),
        new(["technical data sheet", "data sheet", "datasheet", "مشخصات فنی"],
            DocumentFamily.ProductDocumentation, DocumentSubtype.ProductDatasheet),
        new(["technical specification", "specification sheet", "مشخصات فنی"],
            DocumentFamily.Technical, DocumentSubtype.TechnicalSpecification),
        new(["maintenance manual", "service manual", "راهنمای نگهداری"],
            DocumentFamily.Technical, DocumentSubtype.MaintenanceManual),
        new(["calibration certificate", "certificate of calibration", "گواهی کالیبراسیون"],
            DocumentFamily.Technical, DocumentSubtype.CalibrationRecord),
        new(["inspection report", "quality report", "گزارش بازرسی", "گزارش کیفیت"],
            DocumentFamily.Quality, DocumentSubtype.QualityReport),
        new(["work instruction", "standard operating procedure", "دستورالعمل کار"],
            DocumentFamily.Manufacturing, DocumentSubtype.WorkInstruction),
        new(["training material", "training manual", "آموزش"],
            DocumentFamily.Training, DocumentSubtype.TrainingMaterial),
        new(["prescription", "نسخه پزشکی", "نسخه دندانپزشکی"],
            DocumentFamily.Prescription, DocumentSubtype.CaseReference),
        new(["order form", "intake form", "فرم سفارش"],
            DocumentFamily.Administrative, DocumentSubtype.OrderForm),
        new(["case reference", "case number", "شماره پرونده"],
            DocumentFamily.Clinical, DocumentSubtype.CaseReference),
        new(["certificate of conformity", "certificate", "گواهی"],
            DocumentFamily.Governance, DocumentSubtype.Certificate),
    ];

    public static ExtractionOutcome Extract(IReadOnlyList<SourceLine> lines, string fileName)
    {
        var candidates = new List<CandidateDraft>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var total = 0;
        var scanned = 0;

        foreach (var line in lines)
        {
            if (scanned >= MaxLinesScanned || total >= MaxSourceChars) break;
            scanned++;
            var text = CleanLine(line.Text);
            if (text.Length == 0) continue;
            total += text.Length;
            var m = KeyValue().Match(text);
            if (!m.Success) continue;
            var label = NormalizeLabel(m.Groups["k"].Value);
            if (label.Length is < 2 or > 60) continue;
            var value = CleanLine(m.Groups["v"].Value);
            if (value.Length is < 1 or > 300) continue;

            var rule = FieldRules.FirstOrDefault(r => r.Labels.Any(l =>
                string.Equals(label, l, StringComparison.OrdinalIgnoreCase)));
            if (rule is null) continue;
            if (!FitsField(rule.FieldKey, value)) continue;
            var normalized = rule.Normalize?.Invoke(value);
            var dedupe = $"{rule.FieldKey}\u001f{value}";
            if (!seen.Add(dedupe)) continue;
            candidates.Add(new CandidateDraft(
                rule.FieldKey, value, normalized, text, line.PageNumber, "regex-line-v1"));
        }

        var classification = Classify(lines, fileName);
        if (classification is not null)
        {
            candidates.Add(new CandidateDraft(
                DocumentMetadataField.Family, classification.Family.ToString(),
                classification.Family.ToString(), classification.Evidence, null, classification.Method));
            candidates.Add(new CandidateDraft(
                DocumentMetadataField.Subtype, classification.Subtype.ToString(),
                classification.Subtype.ToString(), classification.Evidence, null, classification.Method));
        }
        return new ExtractionOutcome(classification, candidates);
    }

    public static ClassificationSuggestion? Classify(IReadOnlyList<SourceLine> lines, string fileName)
    {
        var head = new StringBuilder();
        foreach (var line in lines.Take(80))
        {
            head.Append(' ').Append(CleanLine(line.Text));
            if (head.Length > 20_000) break;
        }
        var haystack = $" {Norm(head.ToString())} ";
        var fileHaystack = $" {Norm(fileName)} ";

        foreach (var rule in ClassificationRules)
        {
            foreach (var phrase in rule.Phrases)
            {
                var needle = $" {Norm(phrase)} ";
                if (haystack.Contains(needle, StringComparison.Ordinal) ||
                    fileHaystack.Contains(needle, StringComparison.Ordinal))
                {
                    return new ClassificationSuggestion(
                        rule.Family, rule.Subtype, "strong-phrase-rule-v1", phrase);
                }
            }
        }
        return null;
    }

    /// <summary>Deterministic extractive summary: first heading + first short
    /// paragraphs. Labeled as extractive, never as an AI interpretation.</summary>
    public static string? ExtractiveSummary(IReadOnlyList<SourceLine> lines)
    {
        var picked = new List<string>();
        foreach (var line in lines)
        {
            var text = CleanLine(line.Text);
            if (text.Length is < 20 or > 600) continue;
            if (picked.Any(p => string.Equals(p, text, StringComparison.Ordinal))) continue;
            picked.Add(text);
            if (picked.Count >= 6) break;
        }
        if (picked.Count == 0) return null;
        var joined = string.Join("\n", picked);
        return joined.Length <= 1400 ? joined : joined[..1400];
    }

    public static string ScriptHint(string text)
    {
        var persian = 0;
        var arabic = 0;
        var latin = 0;
        foreach (var ch in text)
        {
            if (ch is >= '\u0600' and <= '\u06FF') persian++;
            else if (ch is >= '\u0750' and <= '\u077F') arabic++;
            else if (char.IsLetter(ch) && ch <= '\u024F') latin++;
        }
        var total = persian + arabic + latin;
        if (total == 0) return "unknown";
        if (persian > 0 && latin > 0 && Math.Min(persian, latin) * 100 / total >= 15) return "mixed-persian-latin";
        if (persian > 0) return "persian-script";
        if (arabic > 0) return "arabic-script";
        return "latin-script";
    }

    public static string? CleanText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var cleaned = Whitespace().Replace(ControlChars().Replace(value, " "), " ").Trim();
        return cleaned.Length is < 1 or > 300 ? null : cleaned;
    }

    public static string? CleanIdentifier(string? value)
    {
        var cleaned = CleanText(value);
        if (cleaned is null) return null;
        // Preserve meaningful symbols and leading zeros; never numeric-parse an identifier.
        return cleaned.Trim(' ', '-', ':', ';', ',', '.');
    }

    public static string? NormalizeDate(string value)
    {
        var text = value.Trim();
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date))
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (DateOnly.TryParseExact(text, "yyyy/MM/dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out date))
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        // Ambiguous formats stay original-only: normalized null is the honest answer.
        return null;
    }

    public static string CleanLine(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var cleaned = ControlChars().Replace(value, " ").Replace('\t', ' ').Trim();
        cleaned = Whitespace().Replace(cleaned, " ");
        return cleaned.Length > 1000 ? cleaned[..1000] : cleaned;
    }

    private static string NormalizeLabel(string raw) =>
        Norm(raw).Trim(' ', ':', '-', '.');

    private static bool FitsField(string fieldKey, string value) => fieldKey switch
    {
        DocumentMetadataField.DocumentNumber => value.Length <= 100,
        DocumentMetadataField.DeclaredRevision => value.Length <= 80,
        DocumentMetadataField.ProductCode => value.Length <= 100,
        DocumentMetadataField.Language => value.Length <= 16,
        DocumentMetadataField.ManufacturerName => value.Length <= 200,
        DocumentMetadataField.ProductName => value.Length <= 200,
        _ => value.Length <= 300
    };

    private static string Norm(string raw) =>
        Whitespace().Replace((raw ?? string.Empty).ToLowerInvariant(), " ").Trim();
}
