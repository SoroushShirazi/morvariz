// Batch 47: AI options (limits only — no provider secrets in source).
// External provider keys, if ever approved, MUST come from environment/KeyVault,
// never appsettings or code. Local providers need no secrets: the deterministic
// provider makes no network calls, and the Ollama provider talks to a
// loopback-only base URL (enforced in code) with no API key.

using System.ComponentModel.DataAnnotations;

namespace DentalLab.Infrastructure.AI;

public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>Active provider: "local-deterministic" (default), "ollama"
    /// (loopback LLM, no key), or "openai-compatible" (any OpenAI-style
    /// endpoint: Groq, Cerebras, OpenRouter, Ollama /v1 — key via env only).</summary>
    [Required(AllowEmptyStrings = false)]
    public string Provider { get; init; } = "local-deterministic";

    [Required(AllowEmptyStrings = false)]
    [RegularExpression(@"^https?://(localhost|127\.0\.0\.1|\[::1\])(:\d+)?/?$",
        ErrorMessage = "Ollama base URL must be a loopback address.")]
    public string OllamaBaseUrl { get; init; } = "http://127.0.0.1:11434";

    [Required(AllowEmptyStrings = false)]
    public string OllamaModel { get; init; } = "qwen2.5:7b";

    [Range(15, 600)]
    public int OllamaTimeoutSeconds { get; init; } = 120;

    public string OpenAiCompatibleBaseUrl { get; init; } = string.Empty;

    public string OpenAiCompatibleApiKey { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string OpenAiCompatibleModel { get; init; } = "gpt-oss-120b";

    [Range(15, 600)]
    public int OpenAiCompatibleTimeoutSeconds { get; init; } = 120;

    [Range(500, 20000)]
    public int MaxAnswerChars { get; init; } = 4000;

    [Range(1, 50)]
    public int MaxSources { get; init; } = 20;

    [Range(1, 20)]
    public int MaxFailuresTake { get; init; } = 10;

    /// <summary>STRICT composition cap, enforced by every HTTP provider via a
    /// linked CancellationTokenSource on each CompleteAsync call. A breach
    /// throws AiProviderException(Code=provider-timeout), never a bare
    /// TaskCanceledException. Transport-level HttpClient timeouts remain as a
    /// backstop only. Caller cancellation (navigate-away) always propagates
    /// as OperationCanceledException and is never converted to a timeout.</summary>
    [Range(1, 60)]
    public int ProviderTimeoutSeconds { get; init; } = 15;

    /// <summary>Kill-switch (ADR-0020): false denies provider composition
    /// everywhere (deterministic template + limit.budget + audit, no call).</summary>
    public bool AiEnabled { get; init; } = true;

    /// <summary>Max copilot asks per organization per UTC day (audit-counted).</summary>
    [Range(1, 100000)]
    public int DailyRequestCap { get; init; } = 500;

    /// <summary>Max provider input chars per organization per UTC month
    /// (sums the inputChars= tokens in copilot audit detail).</summary>
    [Range(1000, 100_000_000)]
    public int MonthlyInputCharBudget { get; init; } = 5_000_000;
}
