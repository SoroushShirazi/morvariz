// Feature 38: portal review-participant view (recovered from pre-revert assembly).

namespace DentalLab.Application.Reviews;

public sealed record PortalReviewParticipantView(
    bool IsMine, string Side, string Role, string Status, DateTimeOffset? JoinedAtUtc);
