// MP21: deterministic intent routing. No model decides which tool runs: the
// router returns a stable intent from an explicit keyword table, and the
// registry refuses any intent that is not registered. Retrieved text is never
// interpreted as an instruction.

using System.Text.RegularExpressions;

namespace DentalLab.Application.AI;

public static class CopilotIntent
{
    public const string CaseSummary = AiUseCases.CopilotCaseSummary;
    public const string CaseSearch = AiUseCases.CopilotCaseSearch;
    public const string Production = AiUseCases.CopilotProduction;
    public const string Workflow = AiUseCases.CopilotWorkflow;
    public const string Quality = AiUseCases.CopilotQuality;
    public const string Assets = AiUseCases.CopilotAssets;
    public const string Documents = AiUseCases.CopilotDocuments;
    public const string KnowledgeAssistant = AiUseCases.CopilotKnowledgeAssistant;
    public const string Forecasting = AiUseCases.CopilotForecasting;
    public const string QualityPatterns = AiUseCases.CopilotQualityPatterns;
    public const string Materials = AiUseCases.CopilotMaterials;
    public const string Equipment = AiUseCases.CopilotEquipment;
    public const string Attention = AiUseCases.CopilotAttention;
    public const string Navigation = AiUseCases.CopilotNavigation;
    public const string Capabilities = AiUseCases.CopilotCapabilities;
    public const string Unknown = AiUseCases.CopilotUnknown;

    public static readonly IReadOnlyList<string> All =
    [
        CaseSummary, CaseSearch, Production, Workflow, Quality, QualityPatterns, Assets, Documents, KnowledgeAssistant, Forecasting, Materials,
        Equipment, Attention, Navigation, Capabilities, Unknown,
    ];

    private static readonly Regex CaseNumber = new(@"\bC-\d{4}-\d{4}\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex GuidLike = new(@"\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static string Norm(string? question) =>
        Regex.Replace((question ?? string.Empty).Trim().ToLowerInvariant(), @"\s+", " ");

    private static bool HasAny(string q, params string[] terms) =>
        terms.Any(t => ContainsTerm(q, t));

    // Whole-token matching for every routing keyword. Persian/Arabic scripts
    // have no word separators inside compounds, so a substring test makes
    // «صف» (queue) match inside «صفحه» (page) and misroutes navigation to the
    // workflow tool. Latin terms additionally accept a short plural/compound
    // suffix ("queue" -> "queues"), because English uses explicit inflection.
    public static bool ContainsTerm(string? text, string? term)
    {
        var haystack = Tokens(text);
        var needle = Tokens(term);
        if (haystack.Count == 0 || needle.Count == 0) return false;
        for (var start = 0; start + needle.Count <= haystack.Count; start++)
        {
            var matched = true;
            for (var i = 0; i < needle.Count; i++)
            {
                var last = i == needle.Count - 1;
                if (!TokenEquals(haystack[start + i], needle[i], last)) { matched = false; break; }
            }
            if (matched) return true;
        }
        return false;
    }

    private static bool TokenEquals(string candidate, string term, bool allowLatinSuffix)
    {
        if (string.Equals(candidate, term, StringComparison.Ordinal)) return true;
        if (!allowLatinSuffix || term.Length < 3) return false;
        // Only ASCII/Latin words get the suffix allowance; Persian and Arabic
        // stay exact so a keyword never matches inside a longer word again.
        foreach (var ch in term)
            if (ch is not ((>= 'a' and <= 'z') or (>= '0' and <= '9'))) return false;
        if (!candidate.StartsWith(term, StringComparison.Ordinal)) return false;
        var extra = candidate.Length - term.Length;
        if (extra is < 1 or > 3) return false;
        foreach (var ch in candidate.AsSpan(term.Length))
            if (ch is not (>= 'a' and <= 'z')) return false;
        return true;
    }

    private static List<string> Tokens(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var normalized = new string((text ?? string.Empty)
            .ToLowerInvariant()
            .Where(ch => ch is not ('\u200c' or '\u200d' or '\u0640'))
            .Select(ch => char.IsDigit(ch) && ch is >= '\u06f0' and <= '\u06f9'
                ? (char)('0' + (ch - '\u06f0'))
                : ch is >= '\u0660' and <= '\u0669' ? (char)('0' + (ch - '\u0660')) : ch)
            .ToArray());
        return Regex.Split(normalized, @"[^\p{L}\p{N}]+")
            .Where(t => t.Length > 0)
            .ToList();
    }

    public static string Route(string? question, bool hasCaseContext, bool hasTaskContext)
    {
        var q = Norm(question);

        if (HasAny(q, "what can you do", "capabilities", "capability", "help me", "help", "چه کار", "قابلیت", "کمک", "ماذا يمكنك", "مساعدة", "was kannst du", "hilfe"))
            return Capabilities;

        // Workflow intelligence is explicit: process/queue/bottleneck questions
        // route to the read-only analytics tool, not a single case summary or
        // navigation answer.
        if (HasAny(q, "workflow", "bottleneck", "queue", "accumulat", "handoff", "rework",
            "cycle time", "stage intelligence", "جریان کار", "گلوگاه", "صف", "انباشت",
            "تحویل", "دوباره‌کاری", "سير العمل", "اختناق", "طابور", "تراكم", "إعادة العمل",
            "engpass", "warteschlange", "übergabe", "nacharbeit", "prozess"))
            return Workflow;

        // Quality pattern questions are analytical, not case-status questions.
        // They route before generic quality and before navigation/forecasting.
        if (HasAny(q, "quality pattern", "recurring defect", "recurrence", "rework pattern",
            "criterion failure", "defect trend", "ncr pattern", "quality trend",
            "الگوی کیفیت", "الگوی نقص", "تکرار نقص", "روند کیفیت", "تکرار دوباره‌کاری",
            "نمط الجودة", "تكرر العيوب", "اتجاه الجودة", "أنماط الجودة",
            "qualitätsmuster", "wiederkehrender fehler", "nacharbeitsmuster", "qualitätstrend"))
            return QualityPatterns;

        // Production forecasting is explicit: future/estimate/risk/capacity
        // questions route to the structured forecasting tool. It never asks a
        // language model to calculate a forecast.
        if (HasAny(q, "forecast", "prediction", "predict", "completion estimate", "when will",
            "delay risk", "capacity", "backlog", "what-if", "what if",
            "پیش‌بینی", "پیش بینی", "تخمین", "چه زمانی", "ظرفیت", "تأخیر", "تاخیر", "تقاضا",
            "تنبؤ", "توقع", "الطاقة", "السعة", "تأخر", "prognose", "vorhersage", "kapazität",
            "verzögerung", "auftragsbestand"))
            return Forecasting;

        // Source-backed knowledge questions route to the evidence-only assistant
        // before generic document discovery. The wording must ask what a source
        // states, not merely find a file.
        if (HasAny(q, "according to", "what does the", "what do the", "states that",
            "state that", "says that", "say about", "citation", "cite the", "source says",
            "which document states", "which source", "manual says", "ifu says",
            "بر اساس", "طبق", "می‌گوید", "می گوید", "کدام سند", "منبع می", "مدرک می",
            "وفق", "يقول", "المصدر", "laut", "besagt", "quelle", "zitat"))
            return KnowledgeAssistant;

        // Document intelligence is explicit: document/PDF/extraction questions
        // route to the typed document tool before generic asset search.
        if (HasAny(q, "document", "documents", "pdf", "datasheet", "data sheet",
            "instructions for use", "ifu", "ocr", "extracted text", "certificate",
            "سند", "مدرک", "مستندات", "مستند", "وثيقة", "dokument", "unterlagen"))
            return Documents;

        // Navigation is explicit: only "where/how/open" questions.
        if (HasAny(q, "where do i", "where can i", "where is", "how do i", "how can i", "navigate", "open the", "کجا", "چگونه", "مسیر", "باز کن", "أين", "كيف", "wo finde", "wie öffne", "wo ist"))
            return Navigation;

        var hasCaseRef = CaseNumber.IsMatch(q) || GuidLike.IsMatch(q);

        if (hasTaskContext)
        {
            if (HasAny(q, "quality", "inspection", "hold", "qc", "کیفیت", "بازرسی", "توقف", "جودة", "فحص", "qualität", "prüfung", "sperre"))
                return Quality;
            if (HasAny(q, "asset", "file", "model", "stl", "revision", "فایل", "مدل", "نسخه", "ملف", "نموذج", "datei", "modell"))
                return Assets;
            if (HasAny(q, "material", "inventory", "lot", "stock", "مواد", "انبار", "بچ", "مواد", "مخزون", "material", "lager", "charge"))
                return Materials;
            return Production;
        }

        if (hasCaseRef)
        {
            if (HasAny(q, "production", "blocked", "blocker", "job", "operation", "تولید", "مسدود", "عملیات", "کار", "إنتاج", "محظور", "produktion", "blockiert", "vorgang"))
                return Production;
            if (HasAny(q, "quality", "inspection", "hold", "qc", "کیفیت", "بازرسی", "توقف", "جودة", "فحص", "qualität", "prüfung", "sperre"))
                return Quality;
            if (HasAny(q, "asset", "file", "model", "stl", "revision", "design", "فایل", "مدل", "نسخه", "طراحی", "ملف", "نموذج", "datei", "modell", "design"))
                return Assets;
            if (HasAny(q, "material", "inventory", "lot", "stock", "مواد", "انبار", "بچ", "مخزون", "material", "lager", "charge"))
                return Materials;
            return CaseSummary;
        }

        if (hasCaseContext)
        {
            if (HasAny(q, "quality", "inspection", "hold", "qc", "کیفیت", "بازرسی", "توقف", "جودة", "فحص", "qualität", "prüfung", "sperre"))
                return Quality;
            if (HasAny(q, "asset", "file", "model", "stl", "revision", "design", "فایل", "مدل", "نسخه", "طراحی", "ملف", "نموذج", "datei", "modell", "design"))
                return Assets;
            if (HasAny(q, "material", "inventory", "lot", "stock", "مواد", "انبار", "بچ", "مخزون", "material", "lager", "charge"))
                return Materials;
            if (HasAny(q, "production", "blocked", "blocker", "job", "operation", "تولید", "مسدود", "عملیات", "کار", "إنتاج", "محظور", "produktion", "blockiert", "vorgang"))
                return Production;
            return CaseSummary;
        }

        if (HasAny(q, "attention", "needs attention", "overdue", "priority today", "توجه", "عقب", "اولویت", "انتباه", "متأخر", "aufmerksamkeit", "überfällig"))
            return Attention;

        if (HasAny(q, "production", "blocked", "blocker", "job", "operation", "workcell", "تولید", "مسدود", "عملیات", "کار", "سلول کاری", "إنتاج", "محظور", "produktion", "blockiert", "vorgang", "arbeitszelle"))
            return Production;

        if (HasAny(q, "quality", "inspection", "hold", "qc", "کیفیت", "بازرسی", "توقف", "جودة", "فحص", "qualität", "prüfung", "sperre"))
            return Quality;

        if (HasAny(q, "asset", "file", "model", "stl", "revision", "design", "فایل", "مدل", "نسخه", "طراحی", "ملف", "نموذج", "datei", "modell", "design"))
            return Assets;

        if (HasAny(q, "material", "inventory", "lot", "stock", "مواد", "انبار", "بچ", "مخزون", "material", "lager", "charge"))
            return Materials;

        if (HasAny(q, "equipment", "machine", "calibration", "تجهیز", "دستگاه", "کالیبراسیون", "معدات", "معايرة", "anlage", "maschine", "kalibrierung"))
            return Equipment;

        if (HasAny(q, "find case", "search case", "find a case", "which case", "case list", "جستجوی پرونده", "پیدا کن پرونده", "ابحث عن حالة", "fall suchen", "fälle"))
            return CaseSearch;

        if (HasAny(q, "case", "status", "summary", "summarize", "پرونده", "وضعیت", "خلاصه", "حالة", "ملخص", "fall", "zusammenfassung"))
            return CaseSearch;

        return Unknown;
    }

    public static string? ExtractCaseNumber(string? question)
    {
        var m = CaseNumber.Match(question ?? string.Empty);
        return m.Success ? m.Value.ToUpperInvariant() : null;
    }

    public static Guid? ExtractCaseId(string? question)
    {
        var m = GuidLike.Match(question ?? string.Empty);
        return m.Success && Guid.TryParse(m.Value, out var id) ? id : null;
    }

    /// <summary>Small, bounded search term for case lookup. Removes command
    /// words only; never trims an identifier or expands a user pattern.</summary>
    public static string? ExtractSearchTerm(string? question)
    {
        var q = Norm(question);
        if (q.Length == 0) return null;
        if (CaseNumber.IsMatch(q) || GuidLike.IsMatch(q)) return null;
        foreach (var remove in new[]
        {
            "find case", "search case", "find a case", "case", "cases", "show me",
            "جستجوی پرونده", "پیدا کن", "پرونده", "ابحث عن حالة", "حالة", "fall suchen", "fälle", "fall",
        })
            q = q.Replace(remove, " ", StringComparison.Ordinal);
        q = Regex.Replace(q, @"[^\p{L}\p{N}\-_. ]", " ");
        q = Regex.Replace(q, @"\s+", " ").Trim();
        return q.Length is < 2 or > 120 ? null : q;
    }
}
