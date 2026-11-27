// Batch 47: provider abstraction. Provider SDKs MUST stay in Infrastructure.
// Application and Domain never reference external AI SDKs (arch gate).
// No external provider is approved at Batch 47 closeout; only the local
// deterministic provider is registered (see Infrastructure/AI).

namespace DentalLab.Application.AI;

public sealed record AiCompletionRequest(
    string UseCase,
    string SystemPrompt,
    string UserContent,
    int MaxResponseChars,
    Guid TenantId,
    Guid CorrelationId);

public sealed record AiCompletionResponse(
    string Text,
    string Provider,
    string Model,
    int InputChars,
    int OutputChars,
    bool Truncated);

/// <summary>Stable, safe provider-failure metadata shared across the
/// Application/Infrastructure boundary. Implementations MUST use a known
/// provider-* code and MUST NOT expose credentials, URLs or prompt payloads.</summary>
public interface IAiProviderFailure
{
    string Provider { get; }
    string Code { get; }
}

public interface IAiProvider
{
    string Name { get; }
    string Model { get; }
    /// <summary>True when prompts leave the local machine (cloud endpoint).
    /// Loopback providers report false: nothing leaves the device.</summary>
    bool ExternalModel { get; }
    Task<AiCompletionResponse> CompleteAsync(
        AiCompletionRequest request, CancellationToken ct = default);
}
