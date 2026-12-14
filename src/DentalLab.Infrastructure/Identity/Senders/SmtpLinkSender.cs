// SMTP transport + template senders. The transport owns System.Net.Mail
// lifetime/cancellation; template senders own bilingual bodies. Production
// link delivery (invite/reset/confirm) finally has a real sender instead of
// LoggingSender — still fail-closed: missing Host/From throws, the broker
// retries, then dead-letters; the request itself already 503s at the gate.

using System.Net;
using System.Net.Mail;
using System.Text;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.Identity.Senders;

public sealed class SmtpTransport(IOptions<SmtpOptions> options, ILogger<SmtpTransport> logger)
{
    public async Task SendAsync(string to, string subject, string plainBody, string htmlBody, CancellationToken ct = default)
    {
        var opt = options.Value;
        if (string.IsNullOrWhiteSpace(opt.Host) || string.IsNullOrWhiteSpace(opt.From))
            throw new InvalidOperationException("Email provider is not configured (Smtp:Host/Smtp:From).");
        using var message = new MailMessage
        {
            From = new MailAddress(opt.From, string.IsNullOrWhiteSpace(opt.DisplayName) ? null : opt.DisplayName),
            Subject = subject,
            BodyEncoding = Encoding.UTF8,
            SubjectEncoding = Encoding.UTF8,
        };
        message.To.Add(to);
        message.Body = plainBody;
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(plainBody, Encoding.UTF8, "text/plain"));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, "text/html"));
        using var client = new SmtpClient(opt.Host, opt.Port > 0 ? opt.Port : 587)
        {
            EnableSsl = opt.EnableSsl,
            Timeout = opt.TimeoutMilliseconds > 0 ? opt.TimeoutMilliseconds : 15_000,
        };
        if (!string.IsNullOrWhiteSpace(opt.User))
            client.Credentials = new NetworkCredential(opt.User, opt.Password);
        using var registration = ct.Register(() => { try { client.SendAsyncCancel(); } catch { /* already gone */ } });
        await client.SendMailAsync(message, ct);
        logger.LogInformation("SMTP delivered template mail to {To} via {Host}.", MaskForLog(to), opt.Host);
    }

    private static string MaskForLog(string email)
    {
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[0]}***@{email[(at + 1)..]}";
    }
}

/// <summary>Production link sender (invite/reset/confirm) over SMTP. Bodies
/// stay minimal bilingual text+HTML with the raw link; the frontend turns the
/// token into the real URL, so no host is baked in here.</summary>
public sealed class SmtpLinkSender(SmtpTransport transport) : IUserTokenSender
{
    public Task SendInviteAsync(string email, string orgName, Guid invitationId, string acceptToken, CancellationToken ct = default) =>
        transport.SendAsync(email,
            $"دعوت به {orgName} | Invitation to {orgName}",
            $"شما به «{orgName}» دعوت شده‌اید.{Environment.NewLine}توکن پذیرش: {acceptToken}{Environment.NewLine}شناسه دعوت: {invitationId:N}{Environment.NewLine}{Environment.NewLine}You are invited to \"{orgName}\".{Environment.NewLine}Accept token: {acceptToken}{Environment.NewLine}Invitation id: {invitationId:N}",
            LinkHtml("دعوت به لابراتوار", $"شما به «{System.Net.WebUtility.HtmlEncode(orgName)}» دعوت شده‌اید.",
                "Accept token", acceptToken, "Invitation id", invitationId.ToString("N"),
                "You are invited to", System.Net.WebUtility.HtmlEncode(orgName)), ct);

    public Task SendResetAsync(string email, Guid userId, string resetToken, CancellationToken ct = default) =>
        transport.SendAsync(email,
            "بازنشانی گذرواژه Morvariz | Morvariz password reset",
            $"بازنشانی گذرواژه درخواست شد.{Environment.NewLine}توکن: {resetToken}{Environment.NewLine}اگر شما نبودید، نادیده بگیرید.{Environment.NewLine}{Environment.NewLine}A password reset was requested.{Environment.NewLine}Token: {resetToken}{Environment.NewLine}If this was not you, ignore this message.",
            LinkHtml("بازنشانی گذرواژه", "بازنشانی گذرواژه درخواست شد.",
                "Token", resetToken, string.Empty, string.Empty,
                "A password reset was requested. If this was not you, ignore this message.", string.Empty), ct);

    public Task SendEmailConfirmAsync(string email, Guid userId, string confirmToken, CancellationToken ct = default) =>
        transport.SendAsync(email,
            "تأیید ایمیل Morvariz | Morvariz email confirmation",
            $"ایمیل خود را تأیید کنید.{Environment.NewLine}توکن: {confirmToken}{Environment.NewLine}شناسه کاربر: {userId:N}{Environment.NewLine}{Environment.NewLine}Please confirm your email.{Environment.NewLine}Token: {confirmToken}{Environment.NewLine}User id: {userId:N}",
            LinkHtml("تأیید ایمیل", "لطفاً ایمیل خود را تأیید کنید.",
                "Token", confirmToken, "User id", userId.ToString("N"),
                "Please confirm your email.", string.Empty), ct);

    private static string LinkHtml(string faTitle, string faBody, string tokenLabel, string token,
        string extraLabel, string extra, string enBody, string enExtra)
    {
        Func<string?, string?> enc = System.Net.WebUtility.HtmlEncode;
        var extraRow = string.IsNullOrEmpty(extraLabel)
            ? string.Empty
            : $"<tr><td style=\"padding-top:8px;font-size:13px;color:#5b6b7c;\" dir=\"ltr\">{enc(extraLabel)}: <span style=\"font-family:Consolas,monospace;\">{enc(extra)}</span></td></tr>";
        var enExtraRow = string.IsNullOrEmpty(enExtra)
            ? string.Empty
            : $"<tr><td style=\"font-size:13px;color:#5b6b7c;\">{enc(enExtra)}</td></tr>";
        return "<!DOCTYPE html><html lang=\"fa\" dir=\"rtl\"><head><meta charset=\"utf-8\"></head>"
            + "<body style=\"margin:0;padding:0;background-color:#f2f5f9;font-family:Tahoma,Arial,sans-serif;\">"
            + "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background-color:#f2f5f9;padding:24px 12px;\"><tr><td align=\"center\">"
            + "<table role=\"presentation\" width=\"560\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:560px;background-color:#ffffff;border:1px solid #dce3ec;border-radius:12px;padding:32px 28px;\">"
            + $"<tr><td style=\"font-size:20px;font-weight:bold;color:#141b18;\">Morvariz · {enc(faTitle)}</td></tr>"
            + $"<tr><td style=\"padding-top:16px;font-size:15px;color:#141b18;\">{enc(faBody)}</td></tr>"
            + $"<tr><td style=\"padding:16px 0;text-align:center;\" dir=\"ltr\"><span style=\"display:inline-block;font-family:Consolas,monospace;font-size:15px;font-weight:bold;color:#1d52de;background-color:#e3ecfd;border-radius:8px;padding:12px 16px;word-break:break-all;\">{enc(token)}</span></td></tr>"
            + extraRow
            + $"<tr><td style=\"padding-top:16px;border-top:1px solid #dce3ec;font-size:13px;color:#141b18;\" dir=\"ltr\">{enc(enBody)}</td></tr>"
            + enExtraRow
            + "</table></td></tr></table></body></html>";
    }
}
