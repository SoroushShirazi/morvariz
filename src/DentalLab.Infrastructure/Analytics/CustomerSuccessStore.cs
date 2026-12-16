// Feature 41: EF projections for customer-success analytics. Flattened,
// bounded, org-scoped reads only — never full entity graphs.

using DentalLab.Application.Analytics.Ports;
using DentalLab.Domain.Analytics;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Analytics;

public sealed class CustomerSuccessStore(OperationsDbContext db) : ICustomerSuccessStore
{
    public async Task<List<CustomerClinicPoint>> ListClinicsAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        await (
            from c in db.Clinics.IgnoreQueryFilters()
            join a in db.CustomerAccounts.IgnoreQueryFilters() on c.ClinicId equals a.ClinicId into acc
            from account in acc.DefaultIfEmpty()
            where c.OrgId == orgId
            orderby c.Name
            select new CustomerClinicPoint(c.ClinicId, c.Name,
                account == null ? null : account.Status.ToString(), c.CreatedAtUtc))
            .Take(Math.Clamp(cap, 1, 1000)).ToListAsync(ct);

    public async Task<List<CustomerCasePoint>> ListCasePointsAsync(Guid orgId, DateTimeOffset since, int cap, CancellationToken ct = default) =>
        await db.Cases.IgnoreQueryFilters().AsNoTracking()
            // Cases created before the window can still be submitted/decided in
            // it, so load by creation OR the workflow timestamps the overview uses.
            .Where(x => x.OrgId == orgId && (x.CreatedAtUtc >= since
                || (x.SubmittedAtUtc != null && x.SubmittedAtUtc >= since)
                || (x.DecidedAtUtc != null && x.DecidedAtUtc >= since)))
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(Math.Clamp(cap, 1, 20000))
            .Select(x => new CustomerCasePoint(x.CaseId, x.ClinicId, x.Status.ToString(),
                x.CreatedAtUtc, x.SubmittedAtUtc, x.DecidedAtUtc, x.DueDate))
            .ToListAsync(ct);

    public async Task<List<CustomerCaseEventPoint>> ListCaseEventPointsAsync(Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default) =>
        await (
            from e in db.CaseEvents.IgnoreQueryFilters()
            join c in db.Cases.IgnoreQueryFilters() on e.CaseId equals c.CaseId
            where e.OrgId == orgId && c.OrgId == orgId && e.CreatedAtUtc >= since && e.CreatedAtUtc < until
            orderby e.CreatedAtUtc descending
            select new CustomerCaseEventPoint(e.CaseId, c.ClinicId, e.Action, e.ActorMembershipId, e.CreatedAtUtc))
            .Take(Math.Clamp(cap, 1, 20000)).ToListAsync(ct);

    public async Task<List<CustomerNotePoint>> ListNotePointsAsync(Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default) =>
        await (
            from n in db.CaseNotes.IgnoreQueryFilters()
            join c in db.Cases.IgnoreQueryFilters() on n.CaseId equals c.CaseId
            where n.OrgId == orgId && c.OrgId == orgId && n.CreatedAtUtc >= since && n.CreatedAtUtc < until
            orderby n.CreatedAtUtc descending
            select new CustomerNotePoint(n.CaseId, c.ClinicId, n.AuthorMembershipId, n.Kind, n.CreatedAtUtc))
            .Take(Math.Clamp(cap, 1, 20000)).ToListAsync(ct);

    public async Task<List<CustomerTicketPoint>> ListTicketPointsAsync(Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default) =>
        await db.SupportTickets.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && t.CreatedAtUtc >= since && t.CreatedAtUtc < until)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(Math.Clamp(cap, 1, 20000))
            .Select(t => new CustomerTicketPoint(t.ClinicId, t.Category.ToString(), t.Status.ToString(),
                t.CreatedByMembershipId, t.CreatedAtUtc, t.FirstResponseAtUtc, t.ResolvedAtUtc))
            .ToListAsync(ct);

    public async Task<List<CustomerFeedbackPoint>> ListFeedbackPointsAsync(Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default) =>
        await (
            from f in db.CaseFeedbacks.IgnoreQueryFilters()
            join c in db.Cases.IgnoreQueryFilters() on f.CaseId equals c.CaseId
            where f.OrgId == orgId && c.OrgId == orgId && f.CreatedAtUtc >= since && f.CreatedAtUtc < until
            orderby f.CreatedAtUtc descending
            select new CustomerFeedbackPoint(c.ClinicId, f.CaseId, f.Score, f.CreatedAtUtc))
            .Take(Math.Clamp(cap, 1, 20000)).ToListAsync(ct);

    public async Task<List<CustomerShipmentPoint>> ListShipmentPointsAsync(Guid orgId, DateTimeOffset since, DateTimeOffset until, int cap, CancellationToken ct = default) =>
        await (
            from s in db.Shipments.IgnoreQueryFilters()
            join c in db.Cases.IgnoreQueryFilters() on s.CaseId equals c.CaseId
            where s.OrgId == orgId && c.OrgId == orgId && s.CreatedAtUtc >= since && s.CreatedAtUtc < until
            orderby s.CreatedAtUtc descending
            select new CustomerShipmentPoint(c.ClinicId, c.CaseId, s.Status.ToString(), s.CreatedAtUtc, s.DeliveredAtUtc))
            .Take(Math.Clamp(cap, 1, 20000)).ToListAsync(ct);

    public async Task<CustomerReworkCounts> CountReworkAsync(Guid orgId, DateTimeOffset since, DateTimeOffset until, CancellationToken ct = default)
    {
        var rework = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && t.Kind == DentalLab.Domain.Cases.ProductionTaskKind.Rework
                && t.CreatedAtUtc >= since && t.CreatedAtUtc < until).CountAsync(ct);
        var completedCases = await db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.OrgId == orgId && x.Status == DentalLab.Domain.Cases.CaseStatus.Completed
                && x.DecidedAtUtc != null && x.DecidedAtUtc >= since && x.DecidedAtUtc < until).CountAsync(ct);
        return new CustomerReworkCounts(rework, completedCases);
    }

    public Task<CustomerSegmentAssignment?> GetAssignmentAsync(Guid orgId, Guid clinicId, DateTimeOffset evaluationDate, CancellationToken ct = default) =>
        db.CustomerSegmentAssignments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.ClinicId == clinicId
                && a.EvaluationDateUtc == evaluationDate, ct);

    public Task AddAssignmentAsync(CustomerSegmentAssignment assignment, CancellationToken ct = default)
    {
        db.CustomerSegmentAssignments.Add(assignment);
        return Task.CompletedTask;
    }

    public Task<List<CustomerSegmentAssignment>> ListAssignmentsSinceAsync(Guid orgId, DateTimeOffset since, int cap, CancellationToken ct = default) =>
        db.CustomerSegmentAssignments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.EvaluatedAtUtc >= since)
            .OrderByDescending(a => a.EvaluatedAtUtc)
            .Take(Math.Clamp(cap, 1, 5000)).ToListAsync(ct);
}
