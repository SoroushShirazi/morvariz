// G37: support-ticket store implementation (thin EF wrapper; rules live in SupportDeskService).

using DentalLab.Application.Cases.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Cases.Stores;

public sealed class SupportTicketStore(OperationsDbContext db) : ISupportTicketStore
{
    public Task<SupportTicket?> GetAsync(Guid ticketId, CancellationToken ct = default) =>
        db.SupportTickets.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.TicketId == ticketId, ct);

    public async Task<TicketPage> SearchAsync(Guid orgId, Guid? caseId, Guid? clinicId,
        Guid? ownerId, bool onlyUnassigned, string? status, string? category,
        string? priority, bool overdueOnly, DateOnly today,
        int page, int pageSize, CancellationToken ct = default, string? query = null)
    {
        var q = db.SupportTickets.IgnoreQueryFilters().Where(t => t.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(t => t.Title.Contains(needle) || (t.Description != null && t.Description.Contains(needle)));
        }
        if (caseId.HasValue) q = q.Where(t => t.CaseId == caseId.Value);
        if (clinicId.HasValue) q = q.Where(t => t.ClinicId == clinicId.Value);
        if (ownerId.HasValue) q = q.Where(t => t.OwnerMembershipId == ownerId.Value);
        if (onlyUnassigned) q = q.Where(t => t.OwnerMembershipId == null);
        if (status is not null && Enum.TryParse<SupportTicketStatus>(status, ignoreCase: true, out var st))
            q = q.Where(t => t.Status == st);
        if (category is not null && Enum.TryParse<SupportTicketCategory>(category, ignoreCase: true, out var cat))
            q = q.Where(t => t.Category == cat);
        if (priority is not null && Enum.TryParse<CasePriority>(priority, ignoreCase: true, out var pr))
            q = q.Where(t => t.Priority == pr);
        if (overdueOnly)
            q = q.Where(t => t.DueDate != null && t.DueDate < today
                && t.Status != SupportTicketStatus.Resolved
                && t.Status != SupportTicketStatus.Closed
                && t.Status != SupportTicketStatus.Cancelled);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(t => t.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new TicketPage(items, total);
    }

    public Task AddAsync(SupportTicket ticket, CancellationToken ct = default)
    {
        db.SupportTickets.Add(ticket);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(SupportTicket ticket, CancellationToken ct = default)
    {
        if (db.Entry(ticket).State == EntityState.Detached) db.SupportTickets.Update(ticket);
        return Task.CompletedTask;
    }
}
