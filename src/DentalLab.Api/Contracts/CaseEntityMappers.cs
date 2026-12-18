// API response shaping for entity-backed task/ticket lookups. Lives outside the
// endpoint classes so the endpoint layer never exposes Domain entities in its
// signatures (Api_endpoints_must_not_expose_Domain_entities): mapping from a
// Domain row to a transport contract is a separate concern from routing.

using DentalLab.Application.Common;
using DentalLab.Domain.Cases;

namespace DentalLab.Api.Contracts;

internal static class CaseEntityMappers
{
    public static object ToTaskEntityDto(ProductionTask t) => new
    {
        taskId = t.TaskId,
        caseId = t.CaseId,
        kind = t.Kind.ToString(),
        sourceInspectionId = t.SourceInspectionId,
        parentTaskId = t.ParentTaskId,
        title = t.Title,
        notes = t.Notes,
        status = t.Status.ToString(),
        priority = t.Priority.ToString(),
        assignedMembershipId = t.AssignedMembershipId,
        requiredSkillId = t.RequiredSkillId,
        dueDate = t.DueDate,
        statusNote = t.StatusNote,
        createdByMembershipId = t.CreatedByMembershipId,
        createdAtUtc = t.CreatedAtUtc,
        startedAtUtc = t.StartedAtUtc,
        completedAtUtc = t.CompletedAtUtc,
        // Base64 rowversion token: echo as expectedRowVersion on task updates.
        rowVersion = RowVersionCodec.ToToken(t.RowVersion)
    };

    public static object ToTicketEntityDto(SupportTicket t) => new
    {
        ticketId = t.TicketId,
        caseId = t.CaseId,
        clinicId = t.ClinicId,
        category = t.Category.ToString(),
        priority = t.Priority.ToString(),
        title = t.Title,
        status = t.Status.ToString(),
        ownerMembershipId = t.OwnerMembershipId,
        dueDate = t.DueDate,
        createdAtUtc = t.CreatedAtUtc,
        firstResponseAtUtc = t.FirstResponseAtUtc,
        resolvedAtUtc = t.ResolvedAtUtc,
        closedAtUtc = t.ClosedAtUtc
    };
}
