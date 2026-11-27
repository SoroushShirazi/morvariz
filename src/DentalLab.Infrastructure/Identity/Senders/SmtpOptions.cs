// M37: SMTP transport options. Bound from the "Smtp" section; every field is
// optional so an unconfigured host still boots — delivery then fails closed
// at request time (DisabledEmailSender), exactly like the SMS seam.

namespace DentalLab.Infrastructure.Identity.Senders;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    /// <summary>Transport selector: "Smtp" for real delivery, "File" for the
    /// dev/E2E file inbox. Anything else (including unset) resolves to the
    /// disabled sender, which fails fast instead of pretending delivery.</summary>
    public string Provider { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string DisplayName { get; set; } = "Morvariz";
    public bool EnableSsl { get; set; } = true;
    public int TimeoutMilliseconds { get; set; } = 15_000;
}
