// OpenAI-compatible chat provider (Groq, Cerebras, OpenRouter, Ollama /v1,
// any OpenAI-style endpoint). Implements IAiProvider so the copilot can use a
// real hosted model with the same grounded/fallback contract. API keys MUST
// come from environment variables, never source or appsettings.

using System.Net.Http.Json;
using System.Text.Json.Serialization;
using DentalLab.Application.AI;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.AI;

public sealed class OpenAiCompatibleAiProvider : IAiProvider, IDisposable
{
    public const string ProviderName = "openai-compatible";

    private readonly HttpClient _http;
    private readonly string _model;
    private bool _disposed;

    public OpenAiCompatibleAiProvider(IOptions<AiOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var baseUrl = (options.Value.OpenAiCompatibleBaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl)) throw new InvalidOperationException("OpenAI-compatible base URL is not configured.");
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("OpenAI-compatible base URL is invalid.");
        // API key is env-first: MORVARIZ_AI_API_KEY wins, OPENAI_COMPATIBLE_API_KEY
        // is the fallback; a blank result fails closed (no anonymous calls).
        // Production MUST set the env var and leave config blank.
        var envKey = Environment.GetEnvironmentVariable("MORVARIZ_AI_API_KEY")
            ?? Environment.GetEnvironmentVariable("OPENAI_COMPATIBLE_API_KEY");
        var apiKey = string.IsNullOrWhiteSpace(envKey) ? options.Value.OpenAiCompatibleApiKey : envKey;
        if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("OpenAI-compatible API key is not configured (env only).");
        _model = string.IsNullOrWhiteSpace(options.Value.OpenAiCompatibleModel)
            ? "gpt-oss-120b"
            : options.Value.OpenAiCompatibleModel.Trim();
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl + "/", UriKind.Absolute),
            Timeout = TimeSpan.FromSeconds(Math.Clamp(options.Value.OpenAiCompatibleTimeoutSeconds, 15, 600)),
        };
        _http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey.Trim());
        Name = ProviderName;
        Model = _model;
        IsLoopback = IsLoopbackUri(uri);
    }

    public string Name { get; }
    public string Model { get; }
    public bool IsLoopback { get; }
    public bool ExternalModel => !IsLoopback;

    public async Task<AiCompletionResponse> CompleteAsync(
        AiCompletionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var payload = new OaiChatRequest(
            Model: _model,
            Stream: false,
            Messages:
            [
                new OaiMessage("system", request.SystemPrompt ?? string.Empty),
                new OaiMessage("user", request.UserContent ?? string.Empty),
            ],
            Temperature: 0.2,
            MaxTokens: Math.Max(64, request.MaxResponseChars / 2));
        using var response = await _http.PostAsJsonAsync("chat/completions", payload, OaiJson.Default.OaiChatRequest, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync(
            OaiJson.Default.OaiChatResponse, ct).ConfigureAwait(false);
        var text = (body?.Choices is { Length: > 0 } ch ? ch[0].Message?.Content : null ?? string.Empty).Trim();
        if (text.Length == 0) throw new InvalidOperationException("Provider returned an empty completion.");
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

    internal static bool IsLoopbackUri(Uri uri)
    {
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

internal sealed record OaiMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

internal sealed record OaiChatRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("stream")] bool Stream,
    [property: JsonPropertyName("messages")] OaiMessage[] Messages,
    [property: JsonPropertyName("temperature")] double Temperature,
    [property: JsonPropertyName("max_tokens")] int MaxTokens);

internal sealed record OaiChatMessage(
    [property: JsonPropertyName("content")] string? Content);

internal sealed record OaiChoice(
    [property: JsonPropertyName("message")] OaiChatMessage? Message);

internal sealed record OaiChatResponse(
    [property: JsonPropertyName("choices")] OaiChoice[]? Choices);

[JsonSerializable(typeof(OaiChatRequest))]
[JsonSerializable(typeof(OaiChatResponse))]
internal sealed partial class OaiJson : JsonSerializerContext
{
}
