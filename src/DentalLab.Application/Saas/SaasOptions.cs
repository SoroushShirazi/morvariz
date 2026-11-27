// Feature 45: operator/billing configuration. No prices or secrets are
// hardcoded; a deployment must configure them explicitly.

using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Saas;

public sealed class SaasPlatformOptions
{
    /// <summary>Explicit platform operators. Organization ownership alone never
    /// grants the platform plane (owner permission bypass is not consulted).</summary>
    public Guid[] AdminUserIds { get; set; } = [];

    /// <summary>Explicit operator e-mails (case-insensitive). Config-only: a
    /// tenant administrator can never grant this through role management.</summary>
    public string[] AdminEmails { get; set; } = [];

    /// <summary>Test/development convenience only: treat users whose e-mail ends
    /// with this domain (e.g. "lab.test") as platform operators. Must be empty
    /// in production. Documented as a deliberate test-environment control.</summary>
    public string? DevEmailDomain { get; set; }
}

public sealed class SaasBillingOptions
{
    /// <summary>Provider key. Only "sandbox" ships in this repository; a live
    /// adapter requires separate implementation and credentials.</summary>
    public string Provider { get; set; } = "sandbox";

    /// <summary>HMAC secret for webhook verification. Empty means billing
    /// webhooks/checkout are unavailable (honest dependency error).</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>Allows the sandbox completion endpoint. Never enable with a
    /// live provider; it must also be a sandbox provider to have any effect.</summary>
    public bool AllowSandboxCompletion { get; set; }

    /// <summary>Dunning attempts before a past-due subscription is suspended.</summary>
    public int MaxDunningAttempts { get; set; } = 3;

    /// <summary>When true the sandbox settles renewals automatically (test
    /// convenience only). Production must leave this false.</summary>
    public bool AutoSettleRenewals { get; set; }

    /// <summary>Days a Suspended subscription is retained before the monitor
    /// expires it. Live-read operator setting (not snapshotted per revision);
    /// the Suspended revision's CreatedAtUtc is the retention anchor.</summary>
    [Range(1, 365)]
    public int SuspendedToExpiredDays { get; set; } = 30;

    /// <summary>Sandbox completion is allowed only when explicitly enabled AND
    /// the active provider is the sandbox adapter.</summary>
    public bool IsSandboxCompletionAllowed(string providerKey) =>
        AllowSandboxCompletion
        && string.Equals(providerKey, "sandbox", StringComparison.OrdinalIgnoreCase);

    /// <summary>Sandbox auto-settlement applies only when explicitly enabled
    /// AND the active provider is the sandbox adapter.</summary>
    public bool IsSandboxSettle(string providerKey) =>
        AutoSettleRenewals
        && string.Equals(providerKey, "sandbox", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Fail-fast startup guard: AllowSandboxCompletion with a live
/// provider would expose a test-only settlement path against real money.
/// Registration uses ValidateOnStart so misconfiguration crashes startup,
/// never a checkout.</summary>
public sealed class SaasBillingOptionsValidator : IValidateOptions<SaasBillingOptions>
{
    public ValidateOptionsResult Validate(string? name, SaasBillingOptions options)
    {
        if (options.AllowSandboxCompletion
            && !string.Equals(options.Provider, "sandbox", StringComparison.OrdinalIgnoreCase))
            return ValidateOptionsResult.Fail(
                "Saas:Billing:AllowSandboxCompletion requires Saas:Billing:Provider=sandbox.");
        return ValidateOptionsResult.Success;
    }
}
