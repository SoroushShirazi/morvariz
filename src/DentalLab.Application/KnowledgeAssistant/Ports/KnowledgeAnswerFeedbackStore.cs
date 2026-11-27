// MP27: persistence seam for knowledge-answer feedback. Authorization and
// validation stay in the application service.

using DentalLab.Domain.Knowledge;

namespace DentalLab.Application.KnowledgeAssistant.Ports;

public interface IKnowledgeAnswerFeedbackStore
{
    Task AddAsync(KnowledgeAnswerFeedback feedback, CancellationToken ct = default);
    Task<IReadOnlyList<KnowledgeAnswerFeedback>> ListRecentAsync(
        Guid orgId, Guid membershipId, int take, CancellationToken ct = default);
}
