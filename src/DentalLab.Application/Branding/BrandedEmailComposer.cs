// Feature 40: shared branded email renderer. The deployment has no email
// provider and no HTML templates (plain-text file outbox in dev, logging
// sender in prod), so branding is organization display identity + footer +
// portal reference composed into the existing token messages, plus a preview
// path. No sender-domain behavior is implied or configured here.

namespace DentalLab.Application.Branding;

public sealed record BrandedEmailContent(string Subject, string Body);

public static class BrandedEmailComposer
{
    private static string Normalize(string? lang) =>
        lang is "fa" or "ar" or "de" or "ru" ? lang : "en";

    public static BrandedEmailContent Invite(
        string displayName, string? footerText, string? portalUrl, string lang,
        string maskedTokenHint = "••••••")
    {
        var l = Normalize(lang);
        var subject = l switch
        {
            "fa" => $"دعوت به {displayName}",
            "ar" => $"دعوة إلى {displayName}",
            "de" => $"Einladung zu {displayName}",
            "ru" => $"Приглашение в {displayName}",
            _ => $"Invitation to {displayName}",
        };
        var lines = new List<string>
        {
            displayName,
            l switch
            {
                "fa" => "شما به سازمان دعوت شده‌اید. برای پذیرش، از پیوند ارسال‌شده استفاده کنید.",
                "ar" => "تمت دعوتك للانضمام. استخدم رابط الدعوة المرسل إليك.",
                "de" => "Sie wurden eingeladen beizutreten. Verwenden Sie den zugesandten Einladungslink.",
                "ru" => "Вы приглашены присоединиться. Используйте отправленную вам ссылку-приглашение.",
                _ => "You are invited to join. Use the invitation link that was sent to you.",
            },
            (l switch
            {
                "fa" => "کد پذیرش: ",
                "ar" => "رمز القبول: ",
                "de" => "Annahme-Token: ",
                "ru" => "Токен принятия: ",
                _ => "Accept token: ",
            }) + maskedTokenHint,
        };
        AppendFooter(lines, footerText, portalUrl, l);
        return new BrandedEmailContent(subject, string.Join(Environment.NewLine, lines));
    }

    public static BrandedEmailContent Reset(
        string displayName, string? footerText, string? portalUrl, string lang,
        string maskedTokenHint = "••••••")
    {
        var l = Normalize(lang);
        var subject = l switch
        {
            "fa" => $"بازنشانی گذرواژه — {displayName}",
            "ar" => $"إعادة تعيين كلمة المرور — {displayName}",
            "de" => $"Passwort zurücksetzen — {displayName}",
            "ru" => $"Сброс пароля — {displayName}",
            _ => $"Password reset — {displayName}",
        };
        var lines = new List<string>
        {
            displayName,
            l switch
            {
                "fa" => "درخواست بازنشانی گذرواژه ثبت شد. اگر شما نبودید، این پیام را نادیده بگیرید.",
                "ar" => "تم طلب إعادة تعيين كلمة المرور. إذا لم تكن أنت، تجاهل هذه الرسالة.",
                "de" => "Eine Zurücksetzung des Passworts wurde angefordert. Falls Sie dies nicht waren, ignorieren Sie diese Nachricht.",
                "ru" => "Запрошен сброс пароля. Если это были не вы, проигнорируйте это сообщение.",
                _ => "A password reset was requested. If that was not you, ignore this message.",
            },
            (l switch
            {
                "fa" => "کد بازنشانی: ",
                "ar" => "رمز إعادة التعيين: ",
                "de" => "Zurücksetzungs-Token: ",
                "ru" => "Токен сброса: ",
                _ => "Reset token: ",
            }) + maskedTokenHint,
        };
        AppendFooter(lines, footerText, portalUrl, l);
        return new BrandedEmailContent(subject, string.Join(Environment.NewLine, lines));
    }

    public static BrandedEmailContent Confirm(
        string displayName, string? footerText, string? portalUrl, string lang,
        string maskedTokenHint = "••••••")
    {
        var l = Normalize(lang);
        var subject = l switch
        {
            "fa" => $"تأیید ایمیل — {displayName}",
            "ar" => $"تأكيد البريد الإلكتروني — {displayName}",
            "de" => $"E-Mail bestätigen — {displayName}",
            "ru" => $"Подтверждение эл. почты — {displayName}",
            _ => $"Confirm your email — {displayName}",
        };
        var lines = new List<string>
        {
            displayName,
            l switch
            {
                "fa" => "برای تأیید نشانی ایمیل، از پیوند ارسال‌شده استفاده کنید.",
                "ar" => "استخدم الرابط المرسل إليك لتأكيد عنوان بريدك الإلكتروني.",
                "de" => "Verwenden Sie den zugesandten Link, um Ihre E-Mail-Adresse zu bestätigen.",
                "ru" => "Используйте отправленную вам ссылку, чтобы подтвердить адрес эл. почты.",
                _ => "Use the link that was sent to you to confirm your email address.",
            },
            (l switch
            {
                "fa" => "کد تأیید: ",
                "ar" => "رمز التأكيد: ",
                "de" => "Bestätigungs-Token: ",
                "ru" => "Токен подтверждения: ",
                _ => "Confirmation token: ",
            }) + maskedTokenHint,
        };
        AppendFooter(lines, footerText, portalUrl, l);
        return new BrandedEmailContent(subject, string.Join(Environment.NewLine, lines));
    }

    private static void AppendFooter(
        List<string> lines, string? footerText, string? portalUrl, string lang)
    {
        lines.Add("—");
        lines.Add(string.IsNullOrWhiteSpace(footerText)
            ? (lang switch
            {
                "fa" => "این پیام به‌صورت خودکار ارسال شده است.",
                "ar" => "هذه رسالة آلية.",
                "de" => "Dies ist eine automatische Nachricht.",
                "ru" => "Это автоматическое сообщение.",
                _ => "This is an automated message.",
            })
            : footerText.Trim());
        if (!string.IsNullOrWhiteSpace(portalUrl))
        {
            lines.Add((lang switch
            {
                "fa" => "پورتال: ",
                "ar" => "البوابة: ",
                "de" => "Portal: ",
                "ru" => "Портал: ",
                _ => "Portal: ",
            }) + portalUrl.Trim());
        }
    }
}
