// G40: feedback read models (entities never leave the service).

namespace DentalLab.Application.Feedback;

public sealed record FeedbackDetails(
    Guid FeedbackId, Guid CaseId, string CaseNumber, Guid? ShipmentId,
    int Score, string? Comment, DateTimeOffset CreatedAtUtc);
