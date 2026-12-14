// M04: invitation/reset delivery seams. NO raw tokens in logs, ever.
// - Development: FileDevInbox writes the full link to a GITIGNORED local dir (operator copies it).
// - Production: LoggingSender records metadata only and reports delivery=manual (never claims sent).
// - Tests: TestMailBox (in-memory, registered by the test harness only — not by Api).

using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Identity.Senders;

public sealed class FileDevInbox(ILogger<FileDevInbox> logger) : IUserTokenSender
{
    public static string InboxDir => DevInboxPaths.Resolve();

    public Task SendInviteAsync(string email, string orgName, Guid invitationId, string acceptToken, CancellationToken ct = default)
    {
        var inbox = DevInboxPaths.EnsureCreated();
        File.WriteAllText(Path.Combine(inbox, $"invite-{invitationId:N}.txt"),
            $"To: {email}{Environment.NewLine}Org: {orgName}{Environment.NewLine}Accept-Token: {acceptToken}{Environment.NewLine}Issued: {DateTimeOffset.UtcNow:O}{Environment.NewLine}");
        logger.LogInformation("Dev inbox: invitation {Id} for {Email} written locally (delivery=manual).", invitationId, email);
        return Task.CompletedTask;
    }

    public Task SendResetAsync(string email, Guid userId, string resetToken, CancellationToken ct = default)
    {
        var inbox = DevInboxPaths.EnsureCreated();
        File.WriteAllText(Path.Combine(inbox, $"reset-{userId:N}.txt"),
            $"To: {email}{Environment.NewLine}Reset-Token: {resetToken}{Environment.NewLine}Issued: {DateTimeOffset.UtcNow:O}{Environment.NewLine}");
        logger.LogInformation("Dev inbox: password-reset for {Email} written locally (delivery=manual).", email);
        return Task.CompletedTask;
    }

    public Task SendEmailConfirmAsync(string email, Guid userId, string confirmToken, CancellationToken ct = default)
    {
        var inbox = DevInboxPaths.EnsureCreated();
        File.WriteAllText(Path.Combine(inbox, $"confirm-{userId:N}.txt"),
            $"To: {email}{Environment.NewLine}Confirm-Token: {confirmToken}{Environment.NewLine}Issued: {DateTimeOffset.UtcNow:O}{Environment.NewLine}");
        logger.LogInformation("Dev inbox: email-confirmation for {Email} written locally (delivery=manual).", email);
        return Task.CompletedTask;
    }
}

public sealed class LoggingSender(ILogger<LoggingSender> logger) : IUserTokenSender
{
    public Task SendInviteAsync(string email, string orgName, Guid invitationId, string acceptToken, CancellationToken ct = default)
    {
        // acceptToken deliberately NOT logged (secret). Delivery is manual until a provider is wired (M17).
        logger.LogInformation("Invitation {Id} created for {Email} in {Org} (delivery=manual, no provider wired).",
            invitationId, email, orgName);
        return Task.CompletedTask;
    }

    public Task SendResetAsync(string email, Guid userId, string resetToken, CancellationToken ct = default)
    {
        logger.LogInformation("Password-reset requested for {Email} (delivery=manual, no provider wired).", email);
        return Task.CompletedTask;
    }

    public Task SendEmailConfirmAsync(string email, Guid userId, string confirmToken, CancellationToken ct = default)
    {
        logger.LogInformation("Email-confirmation requested for {Email} (delivery=manual, no provider wired).", email);
        return Task.CompletedTask;
    }
}

/// <summary>Fail-fast SMS sender: no provider is wired in any environment.
/// Requesting an OTP without Sms:Provider=Test surfaces an explicit operational
/// error instead of pretending a message was delivered.</summary>
public sealed class DisabledSmsSender : DentalLab.Application.Identity.Ports.ISmsSender
{
    public Task SendOtpAsync(string mobileE164, string code, CancellationToken ct = default) =>
        throw new InvalidOperationException("SMS provider is not configured (Sms:Provider). OTP cannot be delivered.");
}

/// <summary>Test-only in-memory SMS outbox. Registered ONLY when Sms:Provider=Test
/// outside Production (see composition root). The test harness does NOT set
/// Sms:Provider, so DI-resolved OtpService in tests also fails fast; tests
/// that need delivery construct an outbox/capture explicitly. Raw codes are
/// visible here by design — never in production.</summary>
public sealed class TestSmsOutbox : DentalLab.Application.Identity.Ports.ISmsSender
{
    private readonly List<(string Mobile, string Code)> _sent = [];
    public Task SendOtpAsync(string mobileE164, string code, CancellationToken ct = default)
    {
        lock (_sent) _sent.Add((mobileE164, code));
        return Task.CompletedTask;
    }
    public string? LastCodeFor(string mobileE164)
    {
        lock (_sent)
        {
            for (var i = _sent.Count - 1; i >= 0; i--)
                if (_sent[i].Mobile == mobileE164) return _sent[i].Code;
            return null;
        }
    }
    public int SentCount
    {
        get { lock (_sent) return _sent.Count; }
    }
}

/// <summary>Development-only file SMS inbox: writes the OTP to a GITIGNORED local dir
/// (operator or E2E harness reads it back), mirroring FileDevInbox for email tokens.
/// Production never uses this: raw codes only exist in the local dev loop.</summary>
public sealed class FileSmsInbox(ILogger<FileSmsInbox> logger) : DentalLab.Application.Identity.Ports.ISmsSender
{
    public static string InboxDir => DevInboxPaths.Resolve();

    public Task SendOtpAsync(string mobileE164, string code, CancellationToken ct = default)
    {
        var inbox = DevInboxPaths.EnsureCreated();
        // digits only: the mobile is canonical E.164 by the time it reaches the sender.
        var safe = new string(mobileE164.Where(char.IsDigit).ToArray());
        File.WriteAllText(Path.Combine(inbox, $"otp-{safe}.txt"),
            $"To: {mobileE164}{Environment.NewLine}Code: {code}{Environment.NewLine}Issued: {DateTimeOffset.UtcNow:O}{Environment.NewLine}");
        logger.LogInformation("Dev SMS inbox: OTP for {Mobile} written locally (delivery=manual).",
            DentalLab.Application.Identity.IdentityBinding.MaskMobile(mobileE164));
        return Task.CompletedTask;
    }
}
