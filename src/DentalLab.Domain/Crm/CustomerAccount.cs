// Phase 36: customer account lifecycle over the authoritative Clinic master.
// The Clinic remains the customer identity; this record adds CRM-only lifecycle,
// verification, customer code and relationship-owner metadata. It never owns
// Case, order, membership, portal, document, quality, shipment or finance state.

namespace DentalLab.Domain.Crm;

public enum CustomerAccountType
{
    Clinic = 0,
    ClinicGroup = 1
}

public enum CustomerAccountStatus
{
    Onboarding = 0,
    PendingVerification = 1,
    Active = 2,
    Restricted = 3,
    Dormant = 4,
    Closed = 5
}

public enum CustomerAccountVerification
{
    Unverified = 0,
    Verified = 1
}

public sealed class CustomerAccount
{
    public Guid AccountId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Authoritative customer master. One account profile per clinic.</summary>
    public Guid ClinicId { get; set; }
    public CustomerAccountType AccountType { get; set; } = CustomerAccountType.Clinic;
    /// <summary>Organization-defined customer code; unique per tenant when set.</summary>
    public string? CustomerCode { get; set; }
    public CustomerAccountStatus Status { get; set; } = CustomerAccountStatus.Onboarding;
    public CustomerAccountVerification VerificationState { get; set; } =
        CustomerAccountVerification.Unverified;
    /// <summary>Internal relationship owner; null means unassigned.</summary>
    public Guid? OwnerMembershipId { get; set; }
    public DateTimeOffset? ActivatedAtUtc { get; set; }
    /// <summary>Null only for rows derived by the M114 legacy backfill.</summary>
    public Guid? CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Append-only account lifecycle/ownership/verification history.</summary>
public sealed class CustomerAccountEvent
{
    public Guid EventId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AccountId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? FromValue { get; set; }
    public string? ToValue { get; set; }
    public string? Note { get; set; }
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>Deterministic lifecycle rules. No transition is inferred from a
/// free-text status update; the service uses this matrix and adds the required
/// verification/reason checks.</summary>
public static class CustomerAccountPolicy
{
    public static bool CanTransition(CustomerAccountStatus from, CustomerAccountStatus to) =>
        (from, to) switch
        {
            (CustomerAccountStatus.Onboarding, CustomerAccountStatus.PendingVerification) => true,
            (CustomerAccountStatus.Onboarding, CustomerAccountStatus.Closed) => true,
            (CustomerAccountStatus.PendingVerification, CustomerAccountStatus.Onboarding) => true,
            (CustomerAccountStatus.PendingVerification, CustomerAccountStatus.Active) => true,
            (CustomerAccountStatus.PendingVerification, CustomerAccountStatus.Closed) => true,
            (CustomerAccountStatus.Active, CustomerAccountStatus.Restricted) => true,
            (CustomerAccountStatus.Active, CustomerAccountStatus.Dormant) => true,
            (CustomerAccountStatus.Active, CustomerAccountStatus.Closed) => true,
            (CustomerAccountStatus.Restricted, CustomerAccountStatus.Active) => true,
            (CustomerAccountStatus.Restricted, CustomerAccountStatus.Closed) => true,
            (CustomerAccountStatus.Dormant, CustomerAccountStatus.Active) => true,
            (CustomerAccountStatus.Dormant, CustomerAccountStatus.Closed) => true,
            (CustomerAccountStatus.Closed, CustomerAccountStatus.Active) => true,
            _ => false
        };

    public static bool RequiresReason(CustomerAccountStatus from, CustomerAccountStatus to) =>
        to is CustomerAccountStatus.Restricted or CustomerAccountStatus.Dormant
            or CustomerAccountStatus.Closed
        || from is CustomerAccountStatus.Restricted or CustomerAccountStatus.Dormant
            or CustomerAccountStatus.Closed;

    public static bool RequiresVerification(CustomerAccountStatus to) =>
        to == CustomerAccountStatus.Active;

    // Feature 37: portal access policy over the account lifecycle.
    // Null = no account row yet (legacy clinic) → portal reads/writes allowed.
    public static bool AllowsPortalRead(CustomerAccountStatus? status) =>
        status != CustomerAccountStatus.Closed;

    public static bool AllowsPortalWrite(CustomerAccountStatus? status)
    {
        if (status.HasValue && (uint)status.Value > (uint)CustomerAccountStatus.Active)
            return false;
        return true;
    }
}
