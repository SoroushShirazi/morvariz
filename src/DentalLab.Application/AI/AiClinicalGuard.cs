// OQ-S7 red line (ADR-0020): the copilot is operational assistance only and
// must refuse clinical/diagnostic advice in all four locales. Request keywords
// fail closed (refusal with guidance); the validator additionally rejects
// directive phrasing in composed answers. Mere mentions (limitation text,
// record content) are not directives and pass.

namespace DentalLab.Application.AI;

public static class AiClinicalGuard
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
        "you should take", "take this medication", "take two", "i prescribe",
        "prescribed for you", "recommended dose", "recommended dosage",
        "diagnosis is", "you have been diagnosed",
        // fa
        "مصرف کنید", "تجویز می‌کنم", "تشخیص من", "دوز توصیه", "باید مصرف",
        // ar
        "يجب أن تأخذ", "أصف لك", "تشخيصك هو", "الجرعة الموصى",
        // de
        "ich verschreibe", "diagnose lautet", "empfohlene dosis",
        "empfohlene dosierung", "sie sollten einnehmen",
    ];

    public static bool IsClinicalRequest(string? question) =>
        ContainsAny(question, RequestKeywords);

    public static bool ContainsDirective(string? answer) =>
        ContainsAny(answer, DirectivePhrases);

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
