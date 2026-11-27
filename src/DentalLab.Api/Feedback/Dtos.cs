// G40: feedback DTOs (allowlisted per endpoint, never entities).

namespace DentalLab.Api.Feedback;

public sealed record SubmitFeedbackRequest(Guid? ShipmentId, int Score, string? Comment);
