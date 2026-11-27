// Feature 46: operational integration activity. Diagnostics only — never a
// substitute for the audit log (Feature 47). Redacted by construction: the
// record carries identifiers and outcomes, never secrets, headers or payloads.

namespace DentalLab.Domain.Integration;

public static class IntegrationActivityKinds
{
    public const string ApiRequest = "api-request";
    public const string AuthFailure = "auth-failure";
    public const string ScopeDenied = "scope-denied";
    public const string RateLimited = "rate-limited";
    public const string CredentialIssued = "credential-issued";
    public const string CredentialRevoked = "credential-revoked";
    public const string CredentialRotated = "credential-rotated";
    public const string DeliveryDispatched = "delivery-dispatched";
    public const string DeliveryFailed = "delivery-failed";
    public const string WebhookSubscribed = "webhook-subscribed";
    public const string WebhookDisabled = "webhook-disabled";
    public const string PartnerSuspended = "partner-suspended";
    public const string PartnerReinstated = "partner-reinstated";

    public static readonly string[] All =
    [
        ApiRequest, AuthFailure, ScopeDenied, RateLimited, CredentialIssued,
        CredentialRevoked, CredentialRotated, DeliveryDispatched, DeliveryFailed,
        WebhookSubscribed, WebhookDisabled, PartnerSuspended, PartnerReinstated
    ];
}

public sealed class IntegrationActivity
{
    public Guid ActivityId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? PartnerId { get; set; }
    public Guid? CredentialId { get; set; }
    public string Kind { get; set; } = IntegrationActivityKinds.ApiRequest;
    /// <summary>Route template (never concrete secrets/ids in path where avoidable).</summary>
    public string? Endpoint { get; set; }
    public string? Method { get; set; }
    public string Outcome { get; set; } = "ok";
    public int? HttpStatus { get; set; }
    public long? DurationMs { get; set; }
    public string? ErrorCategory { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
