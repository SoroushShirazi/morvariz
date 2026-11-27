// M03 foundation: explicit error model for the RFC-9457 problem+json contract (ADR-0012).
// Code is the machine-readable `code` in error responses; never contains secrets or PII.

namespace DentalLab.Domain.Common;

/// <summary>Machine-readable API error. Created via <see cref="Errors"/> factories.</summary>
public sealed record Error(string Code, string Message)
{
    public override string ToString() => $"[{Code}] {Message}";
}

/// <summary>Canonical error factories. Strings here shape the public error contract — change with care.</summary>
public static class Errors
{
    public static Error Unexpected(string message = "An unexpected error occurred.") =>
        new("unexpected", message);

    public static Error NotFound(string resource, string identifier) =>
        new("not-found", $"{resource} '{identifier}' was not found.");

    /// <summary>State conflict. An optional stable <paramref name="code"/> lets the client
    /// map an actionable conflict (for example <c>invoice.exists</c>) to specific copy
    /// without parsing the authored detail.</summary>
    public static Error Conflict(string message, string? code = null) =>
        new(string.IsNullOrWhiteSpace(code) ? "conflict" : code, message);

    public static Error Validation(string message) => new("validation", message);

    public static Error DependencyUnavailable(string dependency) =>
        new("dependency-unavailable", $"Dependency '{dependency}' is currently unavailable.");

    public static Error RateLimited(string message = "Too many requests. Retry after the indicated delay.") =>
        new("rate-limited", message);

    public static Error AuthenticationFailed(string message = "Invalid credentials.") =>
        new("authentication.failed", message);

    /// <summary>Account-level lockout after repeated failed attempts. Distinct from
    /// a bad password so the user waits (or resets) instead of retrying forever.</summary>
    public static Error AuthenticationLocked() =>
        new("authentication.locked",
            "Too many failed sign-in attempts. This account is locked for about 10 minutes. " +
            "Wait for the lockout to expire, or reset your password to sign in again.");

    /// <summary>The password-reset token is unknown, already used, or expired.
    /// Not a field-validation failure: the form entries are accepted, the link is not.</summary>
    public static Error ResetTokenInvalid() =>
        new("auth.reset-token-invalid", "Invalid reset link.");

    /// <summary>The email-confirmation token is unknown, already used, or expired.</summary>
    public static Error ConfirmTokenInvalid() =>
        new("auth.confirm-token-invalid", "Invalid confirmation link.");

    /// <summary>The password was correct but the account's email is still unconfirmed.
    /// Only ever returned AFTER a successful password check, so it reveals nothing an
    /// attacker could use to enumerate accounts — and it replaces the old generic
    /// "invalid credentials" that left new users with no way forward.</summary>
    public static Error EmailNotConfirmed(
        string message = "Confirm your email address before signing in.") =>
        new("email-not-confirmed", message);

    public static Error Forbidden(string message = "You are not allowed to perform this action.") =>
        new("forbidden", message);

    /// <summary>External-model copilot path without explicit consent.
    /// The question plus minimized records would leave the machine.</summary>
    public static Error AiConsentRequired(
        string message = "External model consent is required before the question leaves this machine.") =>
        new("ai-consent-required", message);

    /// <summary>Provider usage budget exhausted. The model was not called and
    /// no answer is presented as a successful model response.</summary>
    public static Error AiBudgetExceeded(
        string message = "AI usage budget exhausted. Try again after the budget window resets.") =>
        new("ai-budget-exceeded", message);

    /// <summary>The configured model provider could not be reached.</summary>
    public static Error AiProviderUnavailable(
        string message = "The AI provider is unavailable. No model answer was produced.") =>
        new("ai-provider-unavailable", message);

    /// <summary>The configured model provider exceeded its server-side deadline.</summary>
    public static Error AiProviderTimeout(
        string message = "The AI provider timed out. No model answer was produced.") =>
        new("ai-provider-timeout", message);

    /// <summary>No accessible knowledge evidence exists for the request.</summary>
    public static Error AiKnowledgeEmpty(
        string message = "No accessible knowledge sources matched. No grounded answer was produced.") =>
        new("ai-knowledge-empty", message);

    /// <summary>The model response was rejected because it has no verified sources.</summary>
    public static Error AiUngroundedAnswer(
        string message = "The model response was not grounded in authorized sources and was not shown.") =>
        new("ai-ungrounded-answer", message);
}
