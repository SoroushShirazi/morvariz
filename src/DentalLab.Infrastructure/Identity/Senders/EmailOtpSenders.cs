// M37: email OTP delivery. Three implementations behind one seam:
//
// - SmtpEmailSender: real delivery via System.Net.Mail (no new packages).
//   Bilingual plain-text + responsive HTML (inline styles, no JS, no remote
//   resources), RTL/LTR-safe. Throws a clear operational error when the Smtp
//   section is incomplete — the endpoint turns it into 503, never a fake 200.
// - FileEmailInbox: dev/E2E file outbox mirroring FileSmsInbox (raw codes only
//   ever exist in the local dev loop).
// - DisabledEmailSender: fail-fast default (production without a provider).

using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Identity.Senders;

public sealed class SmtpEmailSender(
    SmtpTransport transport,
    ILogger<SmtpEmailSender> logger) : IEmailOtpSender
{
    public async Task SendOtpAsync(string email, string code, CancellationToken ct = default)
    {
        await transport.SendAsync(email,
            "کد تأیید Morvariz | Morvariz verification code",
            BuildPlainBody(code), BuildHtmlBody(code), ct);
        logger.LogInformation("Email OTP sent to {Email} (delivery=provider).", MaskForLog(email));
    }

    private static string MaskForLog(string email)
    {
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[0]}***@{email[(at + 1)..]}";
    }

    private static string BuildPlainBody(string code) =>
        "Morvariz — کد تأیید ورود / sign-in verification code" + Environment.NewLine + Environment.NewLine +
        "کد شما (5 دقیقه معتبر است): " + code + Environment.NewLine +
        "Your code (valid for 5 minutes): " + code + Environment.NewLine + Environment.NewLine +
        "اگر شما این کد را درخواست نکرده‌اید، این پیام را نادیده بگیرید." + Environment.NewLine +
        "If you did not request this code, ignore this message.";

    private static string BuildHtmlBody(string code) =>
        "<!DOCTYPE html><html lang=\"fa\" dir=\"rtl\"><head><meta charset=\"utf-8\"></head>" +
        "<body style=\"margin:0;padding:0;background-color:#f2f5f9;font-family:Tahoma,Arial,sans-serif;\">" +
        "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background-color:#f2f5f9;padding:24px 12px;\"><tr><td align=\"center\">" +
        "<table role=\"presentation\" width=\"560\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:560px;background-color:#ffffff;border:1px solid #dce3ec;border-radius:12px;padding:32px 28px;\">" +
        "<tr><td style=\"font-size:20px;font-weight:bold;color:#141b18;\">Morvariz</td></tr>" +
        "<tr><td style=\"padding-top:16px;font-size:15px;color:#141b18;\">کد تأیید ورود شما:</td></tr>" +
        "<tr><td style=\"padding:16px 0;text-align:center;\" dir=\"ltr\">" +
        "<span style=\"display:inline-block;font-family:Consolas,monospace;font-size:34px;font-weight:bold;letter-spacing:10px;color:#1d52de;background-color:#e3ecfd;border-radius:8px;padding:12px 12px 12px 22px;\">" + code + "</span></td></tr>" +
        "<tr><td style=\"font-size:13px;color:#5b6b7c;\">این کد تا ۵ دقیقه معتبر است. اگر شما آن را درخواست نکرده‌اید، این پیام را نادیده بگیرید.</td></tr>" +
        "<tr><td style=\"padding-top:16px;border-top:1px solid #dce3ec;font-size:13px;color:#141b18;\">Your sign-in verification code:</td></tr>" +
        "<tr><td style=\"padding:16px 0;text-align:center;\" dir=\"ltr\">" +
        "<span style=\"display:inline-block;font-family:Consolas,monospace;font-size:34px;font-weight:bold;letter-spacing:10px;color:#1d52de;background-color:#e3ecfd;border-radius:8px;padding:12px 12px 12px 22px;\">" + code + "</span></td></tr>" +
        "<tr><td style=\"font-size:13px;color:#5b6b7c;\">This code is valid for 5 minutes. If you did not request it, ignore this message.</td></tr>" +
        "</table></td></tr></table></body></html>";
}

public sealed class FileEmailInbox(ILogger<FileEmailInbox> logger) : IEmailOtpSender
{
    public static string InboxDir => DevInboxPaths.Resolve();

    public Task SendOtpAsync(string email, string code, CancellationToken ct = default)
    {
        var inbox = DevInboxPaths.EnsureCreated();
        var safe = new string(email.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (safe.Length > 80) safe = safe[..80];
        File.WriteAllText(Path.Combine(inbox, $"emailotp-{safe}.txt"),
            $"To: {email}{Environment.NewLine}Code: {code}{Environment.NewLine}Issued: {DateTimeOffset.UtcNow:O}{Environment.NewLine}");
        logger.LogInformation("Dev email inbox: OTP for {Email} written locally (delivery=manual).", MaskForLog(email));
        return Task.CompletedTask;
    }

    private static string MaskForLog(string email)
    {
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[0]}***@{email[(at + 1)..]}";
    }
}

/// <summary>Fail-fast default: no email provider is wired in any environment.
/// Requesting an email OTP without Smtp:Provider=SMTP|File surfaces an explicit
/// operational error instead of pretending an email was delivered.</summary>
public sealed class DisabledEmailSender : IEmailOtpSender
{
    public Task SendOtpAsync(string email, string code, CancellationToken ct = default) =>
        throw new InvalidOperationException("Email provider is not configured (Smtp:Provider). Email OTP cannot be delivered.");
}
