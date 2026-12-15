// Feature 41: bounded projection seams for customer-success analytics.
// All queries are org-scoped, capped, and return flattened points — the
// calculator never materializes full entity graphs. Caps are disclosed to
// the caller through the returned counts.

using DentalLab.Domain.Analytics;
using DentalLab.Domain.Cases;

namespace DentalLab.Application.Analytics.Ports;

public sealed record CustomerCasePoint(
    Guid CaseId, Guid ClinicId, string Status, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? SubmittedAtUtc, DateTimeOffset? DecidedAtUtc, DateOnly? DueDate);

public sealed record CustomerCaseEventPoint(
    Guid CaseId, Guid ClinicId, string Action, Guid ActorMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record CustomerNotePoint(
    Guid CaseId, Guid ClinicId, Guid AuthorMembershipId, string Kind, DateTimeOffset CreatedAtUtc);

public sealed record CustomerTicketPoint(
    Guid ClinicId, string Category, string Status, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? FirstResponseAtUtc, DateTimeOffset? ResolvedAtUtc);

public sealed record CustomerFeedbackPoint(
    Guid ClinicId, Guid CaseId, int Score, DateTimeOffset CreatedAtUtc);

public sealed record CustomerShipmentPoint(
    Guid ClinicId, Guid CaseId, string Status, DateTimeOffset CreatedAtUtc, DateTimeOffset? DeliveredAtUtc);

public sealed record CustomerReworkCounts(int ReworkTasks, int CompletedCases);

public sealed record CustomerClinicPoint(
    Guid ClinicId, string Name, string? AccountStatus, DateTimeOffset CreatedAtUtc);

public interface ICustomerSuccessStore
{
    Task<List<CustomerClinicPoint>> ListClinicsAsync(Guid orgId, int cap, CancellationToken ct = default);
    Task<List<CustomerCasePoint>> ListCasePointsAsync(
        Guid orgId, DateTimeOffset since, int cap, CancellationToken ct = default);
    Task<List<CustomerCaseEventPoint>> ListCaseEventPointsAsync(
        Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default);
    Task<List<CustomerNotePoint>> ListNotePointsAsync(
        Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default);
    Task<List<CustomerTicketPoint>> ListTicketPointsAsync(
        Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default);
    Task<List<CustomerFeedbackPoint>> ListFeedbackPointsAsync(
        Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default);
    Task<List<CustomerShipmentPoint>> ListShipmentPointsAsync(
        Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default);
    Task<CustomerReworkCounts> CountReworkAsync(
        Guid orgId, DateTimeOffset since, DateTimeOffset until, CancellationToken ct = default);

    // Segment history (append-only).
    Task<CustomerSegmentAssignment?> GetAssignmentAsync(
        Guid orgId, Guid clinicId, DateTimeOffset evaluationDate, CancellationToken ct = default);
    Task AddAssignmentAsync(CustomerSegmentAssignment assignment, CancellationToken ct = default);
    Task<List<CustomerSegmentAssignment>> ListAssignmentsSinceAsync(
        Guid orgId, DateTimeOffset since, int cap, CancellationToken ct = default);
}
