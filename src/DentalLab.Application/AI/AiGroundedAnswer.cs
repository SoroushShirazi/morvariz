// Batch 47: grounded-answer contract (see docs/ai/batch-47/grounded-answer-contract.md).
// Every copilot answer MUST carry sources, limitations, and provenance markers so the
// UI can distinguish verified records from derived calculations and AI inferences.
// Application layer only: no EF, no HTTP, no provider SDKs.

namespace DentalLab.Application.AI;

/// <summary>Provenance of a single factual claim.</summary>
public enum AiClaimKind
{
    VerifiedRecord = 1,
    DerivedCalculation = 2,
    AiSummary = 3,
    AiInference = 4,
    MissingInformation = 5,
}

/// <summary>Traceable pointer to a persisted source. Never contains full sensitive payloads.</summary>
public sealed record AiSourceReference(
    string Kind,
    string Id,
    string Label,
    DateTimeOffset? OccurredAtUtc = null);

/// <summary>Provider-independent grounded answer. Validated server-side before returning.</summary>
public sealed record AiGroundedAnswer(
    string UseCase,
    string AnswerMarkdown,
    IReadOnlyList<AiSourceReference> Sources,
    IReadOnlyList<string> Limitations,
    string? FollowUp,
    string? HumanReviewWarning,
    DateTimeOffset DataAsOfUtc,
    DateTimeOffset GeneratedAtUtc,
    string Provider,
    string Model,
    string? Confidence = null);
