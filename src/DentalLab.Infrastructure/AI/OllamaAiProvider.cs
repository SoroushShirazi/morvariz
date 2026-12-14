// Local LLM provider over Ollama (loopback only, no API key, no external
// network). Implements IAiProvider so the copilot can compose grounded answers
// with a real language model while tools/database stay the only source of
// facts. Any failure is the caller's signal to fall back to templates.

using System.Net.Http.Json;
using System.Text.Json.Serialization;
using DentalLab.Application.AI;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.AI;

public sealed class OllamaAiProvider : IAiProvider, IDisposable
{
    public const string ProviderName = "ollama";

    private readonly HttpClient _http;
    private bool _disposed;

    public OllamaAiProvider(IOptions<AiOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var baseUrl = (options.Value.OllamaBaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (!IsLoopback(baseUrl))
            throw new InvalidOperationException("Ollama base URL must be a loopback address.");
        var model = string.IsNullOrWhiteSpace(options.Value.OllamaModel)
            ? "qwen2.5:7b"
            : options.Value.OllamaModel.Trim();
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl + "/", UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(Math.Clamp(options.Value.OllamaTimeoutSeconds, 15, 600)),
        };
        Name = ProviderName;
        Model = model;
    }

    public string Name { get; }
    public string Model { get; }
    public bool ExternalModel => false;

    public async Task<AiCompletionResponse> CompleteAsync(
        AiCompletionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var payload = new OllamaChatRequest(
            _model: Model,
            Stream: false,
            Messages:
            [
                new OllamaMessage("system", request.SystemPrompt ?? string.Empty),
                new OllamaMessage("user", request.UserContent ?? string.Empty),
            ],
            Options: new OllamaOptions(Temperature: 0.2, NumPredict: Math.Max(64, request.MaxResponseChars / 2)),
            KeepAlive: "30m");
        using var response = await _http.PostAsJsonAsync("api/chat", payload, OllamaJson.Default.OllamaChatRequest, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync(
            OllamaJson.Default.OllamaChatResponse, ct).ConfigureAwait(false);
        var text = (body?.Message?.Content ?? string.Empty).Trim();
        if (text.Length == 0) throw new InvalidOperationException("Ollama returned an empty completion.");
        var truncated = false;
        if (text.Length > request.MaxResponseChars)
        {
            text = text[..request.MaxResponseChars];
            truncated = true;
        }
        return new AiCompletionResponse(text, Name, Model,
            (request.SystemPrompt ?? string.Empty).Length + (request.UserContent ?? string.Empty).Length,
            text.Length, truncated);
    }

    internal static bool IsLoopback(string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp) return false;
        var host = uri.Host.Trim().ToLowerInvariant().Trim('[', ']');
        return host is "localhost" or "127.0.0.1" or "::1";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _http.Dispose();
    }
}

internal sealed record OllamaMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

internal sealed record OllamaOptions(
    [property: JsonPropertyName("temperature")] double Temperature,
    [property: JsonPropertyName("num_predict")] int NumPredict);

internal sealed record OllamaChatRequest(
    [property: JsonPropertyName("model")] string _model,
    [property: JsonPropertyName("stream")] bool Stream,
    [property: JsonPropertyName("messages")] OllamaMessage[] Messages,
    [property: JsonPropertyName("options")] OllamaOptions Options,
    [property: JsonPropertyName("keep_alive")] string KeepAlive);

internal sealed record OllamaChatMessage(
    [property: JsonPropertyName("content")] string? Content);

internal sealed record OllamaChatResponse(
    [property: JsonPropertyName("message")] OllamaChatMessage? Message);

[JsonSerializable(typeof(OllamaChatRequest))]
[JsonSerializable(typeof(OllamaChatResponse))]
internal sealed partial class OllamaJson : JsonSerializerContext
{
}
