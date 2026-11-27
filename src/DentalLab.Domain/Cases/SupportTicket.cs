// G37: customer service desk tickets, bound to the Case aggregate (P2287).
// No parallel case file: a ticket is follow-up work ON a case (request,
// complaint, order correction, delivery follow-up), tracked with priority,
// owner, response timing, classification and final outcome. A new aggregate is
// required because ProductionTask is Accepted-only production work with no
// priority/classification/SLA shape, CaseNote has no lifecycle or ownership,
// and shipments carry no request semantics (E-510-08).
// Tenant == OrgId with blind 404s; history is append-only (no deletes;
// Cancelled is terminal and preserves the record).

namespace DentalLab.Domain.Cases;

public enum SupportTicketCategory
{
    Request = 0,
    Complaint = 1,
    Correction = 2,
    DeliveryFollowUp = 3
}

public enum SupportTicketStatus
{
    Open = 0,
    InProgress = 1,
    WaitingOnClinic = 2,
    Resolved = 3,
    Closed = 4,
    Cancelled = 5
}

public sealed class SupportTicket
{
    public Guid TicketId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    /// <summary>Denormalized from the case at creation (the case owns the clinic link).</summary>
    public Guid ClinicId { get; set; }
    public SupportTicketCategory Category { get; set; } = SupportTicketCategory.Request;
    /// <summary>Reuses the existing domain priority scale (Normal/Rush) — no invented SLA tiers.</summary>
    public CasePriority Priority { get; set; } = CasePriority.Normal;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>Membership reference checked by the service (ADR-0008: no cross-schema FK).</summary>
    public Guid? OwnerMembershipId { get; set; }
    /// <summary>Delivery follow-ups may reference the shipment they chase (same case+org).</summary>
    public Guid? ShipmentId { get; set; }
    /// <summary>Manual target date (optional); overdue is a rule flag, never an SLA promise.</summary>
    public DateOnly? DueDate { get; set; }
    public SupportTicketStatus Status { get; set; } = SupportTicketStatus.Open;
    /// <summary>Resolution note, cancel reason, or wait reason, depending on the last transition.</summary>
    public string? StatusNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? FirstResponseAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
