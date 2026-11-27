// Batch 47: local deterministic AI provider. No network, no SDK, no secrets.
// Implements IAiProvider so future external providers can slot in behind the
// same abstraction, but performs only bounded template rendering over already
// minimized caller-supplied content. Retrieved content is treated as DATA.

using DentalLab.Application.AI;

namespace DentalLab.Infrastructure.AI;

public sealed class LocalDeterministicAiProvider : IAiProvider
{
    public string Name => "local-deterministic";
    public string Model => "rule-template-v1";
    public bool ExternalModel => false;

    public Task<AiCompletionResponse> CompleteAsync(
        AiCompletionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        // Cooperative cancellation even though no I/O happens: callers that
        // navigate away must never observe a stale completion.
        ct.ThrowIfCancellationRequested();
        // Defensive bounds: never echo unbounded caller content.
        var input = (request.SystemPrompt ?? string.Empty) + "\n---\n" + (request.UserContent ?? string.Empty);
        if (input.Length > 8000) input = input[..8000] + "…";
        var maxChars = Math.Max(1, request.MaxResponseChars);
        var text = $"[{request.UseCase}] Local assistance (no external model). Minimized context chars: {input.Length}. " +
                   "This provider renders deterministic templates only; grounded answers are assembled by LaboratoryCopilotService from verified records.";
        if (text.Length > maxChars)
            text = text[..maxChars];
        return Task.FromResult(new AiCompletionResponse(
            text, Name, Model, input.Length, text.Length, Truncated: false));
    }
}
