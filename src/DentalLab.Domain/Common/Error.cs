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

    public static Error Conflict(string message) => new("conflict", message);

    public static Error Validation(string message) => new("validation", message);

    public static Error DependencyUnavailable(string dependency) =>
        new("dependency-unavailable", $"Dependency '{dependency}' is currently unavailable.");

    public static Error RateLimited(string message = "Too many requests. Retry after the indicated delay.") =>
        new("rate-limited", message);

    public static Error AuthenticationFailed(string message = "Invalid credentials.") =>
        new("authentication.failed", message);

    public static Error Forbidden(string message = "You are not allowed to perform this action.") =>
        new("forbidden", message);

    /// <summary>External-model copilot path without explicit consent.
    /// The question plus minimized records would leave the machine.</summary>
    public static Error AiConsentRequired(
        string message = "External model consent is required before the question leaves this machine.") =>
        new("ai-consent-required", message);

    /// <summary>Provider usage budget exhausted. Callers keep the
    /// deterministic template answer and may retry later.</summary>
    public static Error AiBudgetExceeded(
        string message = "AI usage budget exceeded. Deterministic template answer retained.") =>
        new("ai-budget-exceeded", message);
}
