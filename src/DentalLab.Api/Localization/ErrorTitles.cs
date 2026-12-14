// Localized problem titles per error code (fa/en/ar/de).
// Titles are generic per CATEGORY — no business logic is duplicated to localize them.
// The `detail` payload keeps the authored safe English diagnostic (never secrets/PII);
// user-facing text is resolved from the STABLE `code` on the client, never by
// translating arbitrary English strings after the fact.

namespace DentalLab.Api.Localization;

public static class ErrorTitles
{
    private static readonly Dictionary<string, Dictionary<string, string>> Titles = new()
    {
        ["validation"] = new()
        {
            ["en"] = "Validation failed.",
            ["fa"] = "اعتبارسنجی ناموفق بود.",
            ["ar"] = "فشل التحقق من البيانات.",
            ["de"] = "Überprüfung fehlgeschlagen.",
        },
        ["not-found"] = new()
        {
            ["en"] = "Resource not found.",
            ["fa"] = "منبع یافت نشد.",
            ["ar"] = "المورد غير موجود.",
            ["de"] = "Ressource nicht gefunden.",
        },
        ["conflict"] = new()
        {
            ["en"] = "State conflict.",
            ["fa"] = "تعارض وضعیت.",
            ["ar"] = "تعارض في الحالة.",
            ["de"] = "Statuskonflikt.",
        },
        ["authentication.failed"] = new()
        {
            ["en"] = "Authentication failed.",
            ["fa"] = "احراز هویت ناموفق بود.",
            ["ar"] = "فشلت المصادقة.",
            ["de"] = "Authentifizierung fehlgeschlagen.",
        },
        ["forbidden"] = new()
        {
            ["en"] = "Forbidden.",
            ["fa"] = "دسترسی مجاز نیست.",
            ["ar"] = "ممنوع.",
            ["de"] = "Verboten.",
        },
        ["dependency-unavailable"] = new()
        {
            ["en"] = "A required dependency is unavailable.",
            ["fa"] = "سرویس موردنیاز در دسترس نیست.",
            ["ar"] = "الخدمة المطلوبة غير متاحة حاليًا.",
            ["de"] = "Eine erforderliche Abhängigkeit ist nicht verfügbar.",
        },
        ["rate-limited"] = new()
        {
            ["en"] = "Too many requests.",
            ["fa"] = "درخواست‌ها بیش از حد مجاز است.",
            ["ar"] = "عدد كبير من الطلبات.",
            ["de"] = "Zu viele Anfragen.",
        },
        ["ai-consent-required"] = new()
        {
            ["en"] = "External model consent is required.",
            ["fa"] = "رضایت مدل بیرونی لازم است.",
            ["ar"] = "موافقة النموذج الخارجي مطلوبة.",
            ["de"] = "Zustimmung für das externe Modell erforderlich.",
        },
        ["ai-budget-exceeded"] = new()
        {
            ["en"] = "AI usage budget exceeded.",
            ["fa"] = "سقف مصرف هوش مصنوعی تمام شد.",
            ["ar"] = "تم تجاوز ميزانية استخدام الذكاء الاصطناعي.",
            ["de"] = "KI-Nutzungsbudget überschritten.",
        },
        ["unexpected"] = new()
        {
            ["en"] = "An unexpected error occurred.",
            ["fa"] = "خطای غیرمنتظره‌ای رخ داد.",
            ["ar"] = "حدث خطأ غير متوقع.",
            ["de"] = "Ein unerwarteter Fehler ist aufgetreten.",
        },
    };

    public static string For(string code, string locale)
    {
        if (Titles.TryGetValue(code, out var perLocale) && perLocale.TryGetValue(locale, out var title))
            return title;
        // Unknown codes share the unexpected title in the requested locale (never English leak).
        if (Titles["unexpected"].TryGetValue(locale, out var fallback))
            return fallback;
        return Titles["unexpected"]["en"];
    }
}
