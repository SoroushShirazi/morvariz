// Batch93: partner ecosystem. Explicit identities, hash-only credentials,
// narrow scopes, versioned event contracts. No live dispatch, no secret vault,
// no unrestricted access — see outbound-delivery-semantics doc.

namespace DentalLab.Domain.Integration;

public static class PartnerStatus
{
    public const string Draft = "Draft";
    public const string PendingReview = "PendingReview";
    public const string Approved = "Approved";
    public const string Suspended = "Suspended";
    public const string Revoked = "Revoked";

    public static readonly string[] All = [Draft, PendingReview, Approved, Suspended, Revoked];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

/// <summary>Business-oriented external scopes. Narrow by design; there is no
/// admin scope. Server-enforced per request.</summary>
public static class PartnerScopes
{
    public const string CasesRead = "partner.cases.read";
    public const string OrdersSubmit = "partner.orders.submit";
    public const string OrdersRead = "partner.orders.read";
    public const string HandoffsRead = "partner.handoffs.read";
    public const string ShipmentsRead = "partner.shipments.read";
    public const string CatalogRead = "partner.catalog.read";
    public const string InvoicesRead = "partner.invoices.read";

    public static readonly string[] All = [CasesRead, OrdersSubmit, OrdersRead, HandoffsRead, ShipmentsRead, CatalogRead, InvoicesRead];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
}

public sealed class PartnerApplication
{
    public Guid PartnerId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ApplicationName { get; set; } = string.Empty;
    public string? Contact { get; set; }
    public string? Documentation { get; set; }
    public string ApprovedScopes { get; set; } = string.Empty;
    public string Status { get; set; } = PartnerStatus.Draft;
    public bool IsTest { get; set; } = true;
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>API credential. Only the SHA-256 hash persists; the raw key is
/// shown once at issuance and never logged, never returned again.</summary>
public sealed class PartnerCredential
{
    public Guid CredentialId { get; set; }
    public Guid OrgId { get; set; }
    public Guid PartnerId { get; set; }
    public string KeyHash { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public DateTimeOffset? LastUsedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class PartnerEventTypes
{
    public const string PrescriptionSubmitted = "prescription.submitted";
    public const string CaseStatusChanged = "case.status.changed";
    public const string HandoffCreated = "handoff.created";
    public const string ShipmentStatusChanged = "shipment.status.changed";
    public const string InvoiceStatusChanged = "invoice.status.changed";

    public static readonly string[] All = [PrescriptionSubmitted, CaseStatusChanged, HandoffCreated, ShipmentStatusChanged, InvoiceStatusChanged];
    public static bool IsSupported(string? v) => v is not null && All.Contains(v, StringComparer.Ordinal);
    public const string SchemaVersion = "v1";
}

public sealed class WebhookSubscription
{
    public Guid SubscriptionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid PartnerId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string SchemaVersion { get; set; } = PartnerEventTypes.SchemaVersion;
    public string CallbackUrl { get; set; } = string.Empty;
    public bool IsTestOnly { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Secret version for the derived HMAC signing key. Bumped on
    /// rotation; the previous key stops working immediately.</summary>
    public int SecretVersion { get; set; }
    public DateTimeOffset? SecretCreatedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>One delivery attempt. Attempts are history: never mutated, only
/// appended. Bounded by the delivery MaxAttempts policy.</summary>
public sealed class WebhookDeliveryAttempt
{
    public Guid AttemptId { get; set; }
    public Guid DeliveryId { get; set; }
    public Guid OrgId { get; set; }
    public int AttemptNumber { get; set; }
    public string Outcome { get; set; } = "Delivered";
    public int? HttpStatus { get; set; }
    public long DurationMs { get; set; }
    /// <summary>Machine-readable failure category (timeout, dns, tls,
    /// connection-refused, http-5xx, http-429, http-4xx, invalid-response,
    /// simulated, disabled). Never a secret or payload.</summary>
    public string? FailureCategory { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? FinishedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public static class AttemptOutcomes
{
    public const string Delivered = "Delivered";
    public const string Failed = "Failed";
    public const string Simulated = "Simulated";
    public static readonly string[] All = [Delivered, Failed, Simulated];
}

public static class DeliveryStatus
{
    public const string Pending = "Pending";
    /// <summary>Claimed by a worker; RowVersion guards concurrent claims.</summary>
    public const string Processing = "Processing";
    public const string DeliveredSimulated = "DeliveredSimulated";
    /// <summary>Live HTTP delivery acknowledged (2xx).</summary>
    public const string Delivered = "Delivered";
    public const string Failed = "Failed";
    public const string DeadLetter = "DeadLetter";

    public static readonly string[] All = [Pending, Processing, DeliveredSimulated, Delivered, Failed, DeadLetter];

    /// <summary>Terminal states: history must never rewrite them on retry.</summary>
    public static bool IsTerminal(string status) =>
        status is DeliveredSimulated or Delivered or DeadLetter;
}

public sealed class WebhookDelivery
{
    public Guid DeliveryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SubscriptionId { get; set; }
    public Guid PartnerId { get; set; }
    /// <summary>Stable business event identity (never regenerated on retry).</summary>
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string SchemaVersion { get; set; } = PartnerEventTypes.SchemaVersion;
    public string ResourceRef { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = DeliveryStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTimeOffset? NextAttemptUtc { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PartnerCallbackLog
{
    public Guid CallbackId { get; set; }
    public Guid OrgId { get; set; }
    public Guid PartnerId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string ValidationResult { get; set; } = string.Empty;
    public string? Action { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
