// G40: feedback store seams (Application owns, Infrastructure implements).

using DentalLab.Domain.Feedback;

namespace DentalLab.Application.Feedback.Ports;

public interface ICaseFeedbackStore
{
    Task AddAsync(CaseFeedback feedback, CancellationToken ct = default);
    Task<List<CaseFeedback>> ListByCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<List<CaseFeedback>> ListRecentLowAsync(Guid orgId, int maxScore, int cap, CancellationToken ct = default);
}
