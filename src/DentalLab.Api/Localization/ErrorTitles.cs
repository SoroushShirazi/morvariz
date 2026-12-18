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
            ["ru"] = "Проверка не удалась.",
        },
        ["not-found"] = new()
        {
            ["en"] = "Resource not found.",
            ["fa"] = "منبع یافت نشد.",
            ["ar"] = "المورد غير موجود.",
            ["de"] = "Ressource nicht gefunden.",
            ["ru"] = "Ресурс не найден.",
        },
        ["conflict"] = new()
        {
            ["en"] = "State conflict.",
            ["fa"] = "تعارض وضعیت.",
            ["ar"] = "تعارض في الحالة.",
            ["de"] = "Statuskonflikt.",
            ["ru"] = "Государственный конфликт.",
        },
        ["invoice.exists"] = new()
        {
            ["en"] = "This case already has an invoice.",
            ["fa"] = "این پرونده از قبل صورتحساب دارد.",
            ["ar"] = "هذه الحالة لديها فاتورة بالفعل.",
            ["de"] = "Für diesen Fall existiert bereits eine Rechnung.",
            ["ru"] = "По данному делу уже имеется счет-фактура.",
        },
        ["authentication.failed"] = new()
        {
            ["en"] = "Authentication failed.",
            ["fa"] = "احراز هویت ناموفق بود.",
            ["ar"] = "فشلت المصادقة.",
            ["de"] = "Authentifizierung fehlgeschlagen.",
            ["ru"] = "Аутентификация не удалась.",
        },
        ["email-not-confirmed"] = new()
        {
            ["en"] = "Confirm your email address before signing in.",
            ["fa"] = "پیش از ورود، ایمیل خود را تأیید کنید.",
            ["ar"] = "أكّد بريدك الإلكتروني قبل تسجيل الدخول.",
            ["de"] = "Bestätigen Sie Ihre E-Mail-Adresse vor der Anmeldung.",
            ["ru"] = "Прежде чем войти в систему, подтвердите свой адрес электронной почты.",
        },
        ["authentication.locked"] = new()
        {
            ["en"] = "The account is temporarily locked.",
            ["fa"] = "حساب موقتاً قفل شده است.",
            ["ar"] = "الحساب مقفل مؤقتًا.",
            ["de"] = "Das Konto ist vorübergehend gesperrt.",
            ["ru"] = "Аккаунт временно заблокирован.",
        },
        ["auth.reset-token-invalid"] = new()
        {
            ["en"] = "This reset link is invalid or has expired.",
            ["fa"] = "پیوند بازنشانی نامعتبر یا منقضی شده است.",
            ["ar"] = "رابط إعادة التعيين غير صالح أو منتهي الصلاحية.",
            ["de"] = "Dieser Zurücksetzungslink ist ungültig oder abgelaufen.",
            ["ru"] = "Эта ссылка для сброса недействительна или срок ее действия истек.",
        },
        ["auth.confirm-token-invalid"] = new()
        {
            ["en"] = "This confirmation link is invalid or has expired.",
            ["fa"] = "پیوند تأیید نامعتبر یا منقضی شده است.",
            ["ar"] = "رابط التأكيد غير صالح أو منتهي الصلاحية.",
            ["de"] = "Dieser Bestätigungslink ist ungültig oder abgelaufen.",
            ["ru"] = "Эта ссылка для подтверждения недействительна или срок ее действия истек.",
        },
        ["forbidden"] = new()
        {
            ["en"] = "Forbidden.",
            ["fa"] = "دسترسی مجاز نیست.",
            ["ar"] = "ممنوع.",
            ["de"] = "Verboten.",
            ["ru"] = "Запрещенный.",
        },
        ["dependency-unavailable"] = new()
        {
            ["en"] = "A required dependency is unavailable.",
            ["fa"] = "سرویس موردنیاز در دسترس نیست.",
            ["ar"] = "الخدمة المطلوبة غير متاحة حاليًا.",
            ["de"] = "Eine erforderliche Abhängigkeit ist nicht verfügbar.",
            ["ru"] = "Требуемая зависимость недоступна.",
        },
        ["license-read-only"] = new()
        {
            ["en"] = "The license has expired; the workspace is read-only.",
            ["fa"] = "اعتبار مجوز به پایان رسیده است؛ فضای کاری فقط‌خواندنی است.",
            ["ar"] = "انتهت صلاحية الترخيص؛ مساحة العمل للقراءة فقط.",
            ["de"] = "Die Lizenz ist abgelaufen; der Arbeitsbereich ist schreibgeschützt.",
            ["ru"] = "Срок действия лицензии истек; рабочая область доступна только для чтения.",
        },
        ["license-revoked"] = new()
        {
            ["en"] = "The license has been revoked; the workspace is read-only.",
            ["fa"] = "مجوز لغو شده است؛ فضای کاری فقط‌خواندنی است.",
            ["ar"] = "تم إلغاء الترخيص؛ مساحة العمل للقراءة فقط.",
            ["de"] = "Die Lizenz wurde widerrufen; der Arbeitsbereich ist schreibgeschützt.",
            ["ru"] = "Лицензия была отозвана; рабочая область доступна только для чтения.",
        },
        ["license-device-mismatch"] = new()
        {
            ["en"] = "This license is bound to a different installation.",
            ["fa"] = "این مجوز برای نصب دیگری صادر شده است.",
            ["ar"] = "هذا الترخيص مرتبط بتثبيت آخر.",
            ["de"] = "Diese Lizenz ist an eine andere Installation gebunden.",
            ["ru"] = "Эта лицензия привязана к другой установке.",
        },
        ["license-clock-tampered"] = new()
        {
            ["en"] = "The system clock moved backwards; writes are blocked.",
            ["fa"] = "ساعت سیستم به عقب برگشته است؛ تغییرات مسدود شده است.",
            ["ar"] = "تم إرجاع ساعة النظام إلى الخلف؛ التعديلات محظورة.",
            ["de"] = "Die Systemuhr wurde zurückgestellt; Änderungen sind gesperrt.",
            ["ru"] = "Системные часы пошли назад; запись заблокирована.",
        },
        ["rate-limited"] = new()
        {
            ["en"] = "Too many requests.",
            ["fa"] = "درخواست‌ها بیش از حد مجاز است.",
            ["ar"] = "عدد كبير من الطلبات.",
            ["de"] = "Zu viele Anfragen.",
            ["ru"] = "Слишком много запросов.",
        },
        ["ai-consent-required"] = new()
        {
            ["en"] = "External model consent is required.",
            ["fa"] = "رضایت مدل بیرونی لازم است.",
            ["ar"] = "موافقة النموذج الخارجي مطلوبة.",
            ["de"] = "Zustimmung für das externe Modell erforderlich.",
            ["ru"] = "Требуется согласие внешней модели.",
        },
        ["ai-budget-exceeded"] = new()
        {
            ["en"] = "AI usage budget exhausted.",
            ["fa"] = "سقف مصرف هوش مصنوعی تمام شد.",
            ["ar"] = "نفدت ميزانية استخدام الذكاء الاصطناعي.",
            ["de"] = "KI-Nutzungsbudget erschöpft.",
            ["ru"] = "Бюджет использования ИИ исчерпан.",
        },
        ["ai-provider-unavailable"] = new()
        {
            ["en"] = "AI provider unavailable.",
            ["fa"] = "ارائه‌دهندهٔ هوش مصنوعی در دسترس نیست.",
            ["ar"] = "مزود الذكاء الاصطناعي غير متاح.",
            ["de"] = "KI-Anbieter nicht verfügbar.",
            ["ru"] = "Поставщик ИИ недоступен.",
        },
        ["ai-provider-timeout"] = new()
        {
            ["en"] = "AI provider timed out.",
            ["fa"] = "پاسخ ارائه‌دهندهٔ هوش مصنوعی به‌موقع نرسید.",
            ["ar"] = "انتهت مهلة مزود الذكاء الاصطناعي.",
            ["de"] = "Zeitüberschreitung beim KI-Anbieter.",
            ["ru"] = "Тайм-аут поставщика ИИ истек.",
        },
        ["ai-knowledge-empty"] = new()
        {
            ["en"] = "No accessible knowledge sources.",
            ["fa"] = "منبع دانش قابل‌دسترسی یافت نشد.",
            ["ar"] = "لا توجد مصادر معرفة متاحة.",
            ["de"] = "Keine zugänglichen Wissensquellen.",
            ["ru"] = "Нет доступных источников знаний.",
        },
        ["ai-ungrounded-answer"] = new()
        {
            ["en"] = "No grounded answer.",
            ["fa"] = "پاسخ مستندی ساخته نشد.",
            ["ar"] = "لا توجد إجابة موثقة بالمصادر.",
            ["de"] = "Keine quellengestützte Antwort.",
            ["ru"] = "Никакого обоснованного ответа.",
        },
        ["provider-unavailable"] = new()
        {
            ["en"] = "The language model is unavailable.",
            ["fa"] = "مدل زبانی در دسترس نیست.",
            ["ar"] = "النموذج اللغوي غير متاح.",
            ["de"] = "Das Sprachmodell ist nicht verfügbar.",
            ["ru"] = "Языковая модель недоступна.",
        },
        ["provider-timeout"] = new()
        {
            ["en"] = "The language model timed out.",
            ["fa"] = "مدل زبانی پاسخ نداد.",
            ["ar"] = "انتهت مهلة النموذج اللغوي.",
            ["de"] = "Das Sprachmodell hat das Zeitlimit überschritten.",
            ["ru"] = "Время ожидания языковой модели истекло.",
        },
        ["provider-malformed-response"] = new()
        {
            ["en"] = "The language model returned an unreadable response.",
            ["fa"] = "مدل زبانی پاسخ ناخوانایی برگرداند.",
            ["ar"] = "أعاد النموذج اللغوي استجابة غير مقروءة.",
            ["de"] = "Das Sprachmodell hat eine unlesbare Antwort geliefert.",
            ["ru"] = "Языковая модель вернула нечитаемый ответ.",
        },
        ["provider-empty-response"] = new()
        {
            ["en"] = "The language model returned an empty response.",
            ["fa"] = "مدل زبانی پاسخ خالی برگرداند.",
            ["ar"] = "أعاد النموذج اللغوي استجابة فارغة.",
            ["de"] = "Das Sprachmodell hat eine leere Antwort geliefert.",
            ["ru"] = "Языковая модель вернула пустой ответ.",
        },
        ["provider-rate-limited"] = new()
        {
            ["en"] = "The language model is rate-limited. Try again later.",
            ["fa"] = "مدل زبانی محدود شده است؛ بعداً تلاش کنید.",
            ["ar"] = "النموذج اللغوي مقيد المعدل. حاول لاحقًا.",
            ["de"] = "Das Sprachmodell ist gedrosselt. Versuchen Sie es später erneut.",
            ["ru"] = "Языковая модель ограничена по скорости. Повторите попытку позже.",
        },
        ["provider-unauthorized"] = new()
        {
            ["en"] = "The language model rejected the request. An operator must check the configuration.",
            ["fa"] = "مدل زبانی درخواست را رد کرد؛ راهبر باید پیکربندی را بررسی کند.",
            ["ar"] = "رفض النموذج اللغوي الطلب. يجب على المشغّل مراجعة الإعدادات.",
            ["de"] = "Das Sprachmodell hat die Anfrage abgelehnt. Ein Betreiber muss die Konfiguration prüfen.",
            ["ru"] = "Языковая модель отклонила запрос. Оператор должен проверить конфигурацию.",
        },
        ["unexpected"] = new()
        {
            ["en"] = "An unexpected error occurred.",
            ["fa"] = "خطای غیرمنتظره‌ای رخ داد.",
            ["ar"] = "حدث خطأ غير متوقع.",
            ["de"] = "Ein unerwarteter Fehler ist aufgetreten.",
            ["ru"] = "Произошла непредвиденная ошибка.",
        },
    };

    public static string For(string code, string locale)
    {
        if (code is "proposal.stale" or "proposal.invalid" or "proposal.manual-conflict"
            or "production.publish-conflict" or "routing.confirm-required")
        {
            return Titles["conflict"].TryGetValue(locale, out var conflictTitle)
                ? conflictTitle : Titles["conflict"]["en"];
        }
        if (Titles.TryGetValue(code, out var perLocale) && perLocale.TryGetValue(locale, out var title))
            return title;
        // Unknown codes share the unexpected title in the requested locale (never English leak).
        if (Titles["unexpected"].TryGetValue(locale, out var fallback))
            return fallback;
        return Titles["unexpected"]["en"];
    }
}
