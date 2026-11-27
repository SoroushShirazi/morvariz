// G37: support-ticket store contract (thin store; lifecycle lives in SupportDeskService).

using DentalLab.Domain.Cases;

namespace DentalLab.Application.Cases.Ports;

public sealed record TicketPage(IReadOnlyList<SupportTicket> Items, int Total);

public interface ISupportTicketStore
{
    Task<SupportTicket?> GetAsync(Guid ticketId, CancellationToken ct = default);
    Task<TicketPage> SearchAsync(Guid orgId, Guid? caseId, Guid? clinicId,
        Guid? ownerId, bool onlyUnassigned, string? status, string? category,
        string? priority, bool overdueOnly, DateOnly today,
        int page, int pageSize, CancellationToken ct = default, string? query = null);
    Task AddAsync(SupportTicket ticket, CancellationToken ct = default);
    Task UpdateAsync(SupportTicket ticket, CancellationToken ct = default);
}
