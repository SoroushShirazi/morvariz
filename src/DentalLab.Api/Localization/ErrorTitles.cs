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
        ["invoice.exists"] = new()
        {
            ["en"] = "This case already has an invoice.",
            ["fa"] = "این پرونده از قبل صورتحساب دارد.",
            ["ar"] = "هذه الحالة لديها فاتورة بالفعل.",
            ["de"] = "Für diesen Fall existiert bereits eine Rechnung.",
        },
        ["authentication.failed"] = new()
        {
            ["en"] = "Authentication failed.",
            ["fa"] = "احراز هویت ناموفق بود.",
            ["ar"] = "فشلت المصادقة.",
            ["de"] = "Authentifizierung fehlgeschlagen.",
        },
        ["email-not-confirmed"] = new()
        {
            ["en"] = "Confirm your email address before signing in.",
            ["fa"] = "پیش از ورود، ایمیل خود را تأیید کنید.",
            ["ar"] = "أكّد بريدك الإلكتروني قبل تسجيل الدخول.",
            ["de"] = "Bestätigen Sie Ihre E-Mail-Adresse vor der Anmeldung.",
        },
        ["authentication.locked"] = new()
        {
            ["en"] = "The account is temporarily locked.",
            ["fa"] = "حساب موقتاً قفل شده است.",
            ["ar"] = "الحساب مقفل مؤقتًا.",
            ["de"] = "Das Konto ist vorübergehend gesperrt.",
        },
        ["auth.reset-token-invalid"] = new()
        {
            ["en"] = "This reset link is invalid or has expired.",
            ["fa"] = "پیوند بازنشانی نامعتبر یا منقضی شده است.",
            ["ar"] = "رابط إعادة التعيين غير صالح أو منتهي الصلاحية.",
            ["de"] = "Dieser Zurücksetzungslink ist ungültig oder abgelaufen.",
        },
        ["auth.confirm-token-invalid"] = new()
        {
            ["en"] = "This confirmation link is invalid or has expired.",
            ["fa"] = "پیوند تأیید نامعتبر یا منقضی شده است.",
            ["ar"] = "رابط التأكيد غير صالح أو منتهي الصلاحية.",
            ["de"] = "Dieser Bestätigungslink ist ungültig oder abgelaufen.",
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
        ["license-read-only"] = new()
        {
            ["en"] = "The license has expired; the workspace is read-only.",
            ["fa"] = "اعتبار مجوز به پایان رسیده است؛ فضای کاری فقط‌خواندنی است.",
            ["ar"] = "انتهت صلاحية الترخيص؛ مساحة العمل للقراءة فقط.",
            ["de"] = "Die Lizenz ist abgelaufen; der Arbeitsbereich ist schreibgeschützt.",
        },
        ["license-revoked"] = new()
        {
            ["en"] = "The license has been revoked; the workspace is read-only.",
            ["fa"] = "مجوز لغو شده است؛ فضای کاری فقط‌خواندنی است.",
            ["ar"] = "تم إلغاء الترخيص؛ مساحة العمل للقراءة فقط.",
            ["de"] = "Die Lizenz wurde widerrufen; der Arbeitsbereich ist schreibgeschützt.",
        },
        ["license-device-mismatch"] = new()
        {
            ["en"] = "This license is bound to a different installation.",
            ["fa"] = "این مجوز برای نصب دیگری صادر شده است.",
            ["ar"] = "هذا الترخيص مرتبط بتثبيت آخر.",
            ["de"] = "Diese Lizenz ist an eine andere Installation gebunden.",
        },
        ["license-clock-tampered"] = new()
        {
            ["en"] = "The system clock moved backwards; writes are blocked.",
            ["fa"] = "ساعت سیستم به عقب برگشته است؛ تغییرات مسدود شده است.",
            ["ar"] = "تم إرجاع ساعة النظام إلى الخلف؛ التعديلات محظورة.",
            ["de"] = "Die Systemuhr wurde zurückgestellt; Änderungen sind gesperrt.",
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
            ["en"] = "AI usage budget exhausted.",
            ["fa"] = "سقف مصرف هوش مصنوعی تمام شد.",
            ["ar"] = "نفدت ميزانية استخدام الذكاء الاصطناعي.",
            ["de"] = "KI-Nutzungsbudget erschöpft.",
        },
        ["ai-provider-unavailable"] = new()
        {
            ["en"] = "AI provider unavailable.",
            ["fa"] = "ارائه‌دهندهٔ هوش مصنوعی در دسترس نیست.",
            ["ar"] = "مزود الذكاء الاصطناعي غير متاح.",
            ["de"] = "KI-Anbieter nicht verfügbar.",
        },
        ["ai-provider-timeout"] = new()
        {
            ["en"] = "AI provider timed out.",
            ["fa"] = "پاسخ ارائه‌دهندهٔ هوش مصنوعی به‌موقع نرسید.",
            ["ar"] = "انتهت مهلة مزود الذكاء الاصطناعي.",
            ["de"] = "Zeitüberschreitung beim KI-Anbieter.",
        },
        ["ai-knowledge-empty"] = new()
        {
            ["en"] = "No accessible knowledge sources.",
            ["fa"] = "منبع دانش قابل‌دسترسی یافت نشد.",
            ["ar"] = "لا توجد مصادر معرفة متاحة.",
            ["de"] = "Keine zugänglichen Wissensquellen.",
        },
        ["ai-ungrounded-answer"] = new()
        {
            ["en"] = "No grounded answer.",
            ["fa"] = "پاسخ مستندی ساخته نشد.",
            ["ar"] = "لا توجد إجابة موثقة بالمصادر.",
            ["de"] = "Keine quellengestützte Antwort.",
        },
        ["provider-unavailable"] = new()
        {
            ["en"] = "The language model is unavailable.",
            ["fa"] = "مدل زبانی در دسترس نیست.",
            ["ar"] = "النموذج اللغوي غير متاح.",
            ["de"] = "Das Sprachmodell ist nicht verfügbar.",
        },
        ["provider-timeout"] = new()
        {
            ["en"] = "The language model timed out.",
            ["fa"] = "مدل زبانی پاسخ نداد.",
            ["ar"] = "انتهت مهلة النموذج اللغوي.",
            ["de"] = "Das Sprachmodell hat das Zeitlimit überschritten.",
        },
        ["provider-malformed-response"] = new()
        {
            ["en"] = "The language model returned an unreadable response.",
            ["fa"] = "مدل زبانی پاسخ ناخوانایی برگرداند.",
            ["ar"] = "أعاد النموذج اللغوي استجابة غير مقروءة.",
            ["de"] = "Das Sprachmodell hat eine unlesbare Antwort geliefert.",
        },
        ["provider-empty-response"] = new()
        {
            ["en"] = "The language model returned an empty response.",
            ["fa"] = "مدل زبانی پاسخ خالی برگرداند.",
            ["ar"] = "أعاد النموذج اللغوي استجابة فارغة.",
            ["de"] = "Das Sprachmodell hat eine leere Antwort geliefert.",
        },
        ["provider-rate-limited"] = new()
        {
            ["en"] = "The language model is rate-limited. Try again later.",
            ["fa"] = "مدل زبانی محدود شده است؛ بعداً تلاش کنید.",
            ["ar"] = "النموذج اللغوي مقيد المعدل. حاول لاحقًا.",
            ["de"] = "Das Sprachmodell ist gedrosselt. Versuchen Sie es später erneut.",
        },
        ["provider-unauthorized"] = new()
        {
            ["en"] = "The language model rejected the request. An operator must check the configuration.",
            ["fa"] = "مدل زبانی درخواست را رد کرد؛ راهبر باید پیکربندی را بررسی کند.",
            ["ar"] = "رفض النموذج اللغوي الطلب. يجب على المشغّل مراجعة الإعدادات.",
            ["de"] = "Das Sprachmodell hat die Anfrage abgelehnt. Ein Betreiber muss die Konfiguration prüfen.",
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
