// Feature 40: shared branded email renderer. The deployment has no email
// provider and no HTML templates (plain-text file outbox in dev, logging
// sender in prod), so branding is organization display identity + footer +
// portal reference composed into the existing token messages, plus a preview
// path. No sender-domain behavior is implied or configured here.

namespace DentalLab.Application.Branding;

public sealed record BrandedEmailContent(string Subject, string Body);

public static class BrandedEmailComposer
{
    public static BrandedEmailContent Invite(
        string displayName, string? footerText, string? portalUrl, string lang,
        string maskedTokenHint = "••••••")
    {
        var fa = lang == "fa";
        var subject = fa ? $"دعوت به {displayName}" : $"Invitation to {displayName}";
        var lines = new List<string>
        {
            fa ? displayName : displayName,
            fa ? "شما به سازمان دعوت شده‌اید. برای پذیرش، از پیوند ارسال‌شده استفاده کنید."
               : "You are invited to join. Use the invitation link that was sent to you.",
            (fa ? "کد پذیرش: " : "Accept token: ") + maskedTokenHint,
        };
        AppendFooter(lines, footerText, portalUrl, fa);
        return new BrandedEmailContent(subject, string.Join(Environment.NewLine, lines));
    }

    public static BrandedEmailContent Reset(
        string displayName, string? footerText, string? portalUrl, string lang,
        string maskedTokenHint = "••••••")
    {
        var fa = lang == "fa";
        var subject = fa ? $"بازنشانی گذرواژه — {displayName}" : $"Password reset — {displayName}";
        var lines = new List<string>
        {
            displayName,
            fa ? "درخواست بازنشانی گذرواژه ثبت شد. اگر شما نبودید، این پیام را نادیده بگیرید."
               : "A password reset was requested. If that was not you, ignore this message.",
            (fa ? "کد بازنشانی: " : "Reset token: ") + maskedTokenHint,
        };
        AppendFooter(lines, footerText, portalUrl, fa);
        return new BrandedEmailContent(subject, string.Join(Environment.NewLine, lines));
    }

    public static BrandedEmailContent Confirm(
        string displayName, string? footerText, string? portalUrl, string lang,
        string maskedTokenHint = "••••••")
    {
        var fa = lang == "fa";
        var subject = fa ? $"تأیید ایمیل — {displayName}" : $"Confirm your email — {displayName}";
        var lines = new List<string>
        {
            displayName,
            fa ? "برای تأیید نشانی ایمیل، از پیوند ارسال‌شده استفاده کنید."
               : "Use the link that was sent to you to confirm your email address.",
            (fa ? "کد تأیید: " : "Confirmation token: ") + maskedTokenHint,
        };
        AppendFooter(lines, footerText, portalUrl, fa);
        return new BrandedEmailContent(subject, string.Join(Environment.NewLine, lines));
    }

    private static void AppendFooter(
        List<string> lines, string? footerText, string? portalUrl, bool fa)
    {
        lines.Add("—");
        lines.Add(string.IsNullOrWhiteSpace(footerText)
            ? (fa ? "این پیام به‌صورت خودکار ارسال شده است." : "This is an automated message.")
            : footerText.Trim());
        if (!string.IsNullOrWhiteSpace(portalUrl))
            lines.Add((fa ? "پورتال: " : "Portal: ") + portalUrl.Trim());
    }
}
