// OQ-S7 red line (ADR-0020): the copilot is operational assistance only and
// must refuse clinical/diagnostic advice in all four locales. Request keywords
// fail closed (refusal with guidance); the validator additionally rejects
// directive phrasing in composed answers. Mere mentions (limitation text,
// record content) are not directives and pass.
//
// W3-ai-guard: directive detection covers dosage-shaped imperatives and all
// composed/output text fields; injection screening is shared with AiRedaction.

using System.Text.RegularExpressions;

namespace DentalLab.Application.AI;

public static partial class AiClinicalGuard
{
    private static readonly string[] RequestKeywords =
    [
        // en
        "diagnos", "treatment", "prescri", "dosage", "medicat", "therap",
        "symptom", "disease", "illness", "toothache", "prescription",
        // fa
        "تشخیص", "درمان", "تجویز", "دارو", "دوز", "علائم", "بیماری", "درد", "نسخه",
        // ar
        "تشخيص", "علاج", "وصفة", "دواء", "جرعة", "أعراض", "مرض", "ألم",
        // de
        "diagnos", "behandlung", "therapie", "verschreibung", "dosierung",
        "medikament", "symptom", "krankheit", "schmerz", "rezept",
    ];

    private static readonly string[] DirectivePhrases =
    [
        // en: imperative medical advice, never emitted by templates
        "you should take", "take this medication", "take two", "take one",
        "take 1", "take 2", "take your", "twice daily", "once daily",
        "mg per day", "mg daily", "i prescribe",
        "prescribed for you", "recommended dose", "recommended dosage",
        "diagnosis is", "you have been diagnosed", "your dose is",
        "inject", "apply twice",
        // fa
        "مصرف کنید", "تجویز می‌کنم", "تشخیص من", "دوز توصیه", "باید مصرف",
        "روزی دو بار", "دو بار در روز", "میلی‌گرم", "تزریق کنید",
        // ar
        "يجب أن تأخذ", "أصف لك", "تشخيصك هو", "الجرعة الموصى",
        "مرتين يوميا", "مرتين في اليوم", "تناول قرص", "احقن",
        // de
        "ich verschreibe", "diagnose lautet", "empfohlene dosis",
        "empfohlene dosierung", "sie sollten einnehmen",
        "zweimal täglich", "einmal täglich", "mg pro tag", "injizieren",
    ];

    // Dosage-shaped imperatives that literal phrases miss ("take 3 tablets",
    // "take 500 mg"). Units alone never match: a medical verb must co-occur,
    // so ops text (counts, material grams, dates) is not flagged.
    [GeneratedRegex(@"\btake\s+(one|two|three|four|\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TakeCountPattern();

    [GeneratedRegex(@"\b\d+\s?mg\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MgPattern();

    private static readonly string[] MedicalVerbs =
    [
        "take", "dose", "dosage", "inject", "prescrib", "medicat",
        "مصرف", "دوز", "دارو", "تزریق", "تجویز",
        "جرعة", "دواء", "احقن", "تناول",
        "einnehmen", "dosis", "dosierung", "verschreib",
    ];

    public static bool IsClinicalRequest(string? question) =>
        ContainsAny(question, RequestKeywords);

    public static bool ContainsDirective(string? answer)
    {
        if (ContainsAny(answer, DirectivePhrases)) return true;
        if (string.IsNullOrWhiteSpace(answer)) return false;
        // Imperative count ("take 3") always counts; bare "500 mg" only with
        // a co-occurring medical verb (avoids ops false positives).
        if (TakeCountPattern().IsMatch(answer)) return true;
        if (MgPattern().IsMatch(answer) && ContainsAny(answer, MedicalVerbs)) return true;
        return false;
    }

    /// <summary>
    /// Prompt-injection screen shared by request and output gates. Delegates
    /// to the redaction choke point so the phrase list has a single owner.
    /// </summary>
    public static bool ContainsInjection(string? text) =>
        AiRedaction.LooksLikeInjection(text);

    private static bool ContainsAny(string? text, string[] needles)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.ToLowerInvariant();
        foreach (var n in needles)
            if (t.Contains(n, StringComparison.Ordinal))
                return true;
        return false;
    }
}
