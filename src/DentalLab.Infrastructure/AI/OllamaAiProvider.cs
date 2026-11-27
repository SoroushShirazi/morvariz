// Local LLM provider over Ollama (loopback only, no API key, no external
// network). Implements IAiProvider so the copilot can compose grounded answers
// with a real language model while tools/database stay the only source of
// facts. Every failure throws a TYPED AiProviderException (Code the UI can
// map) — never a raw HttpRequestException/JsonException, never a secret, and
// never an unbounded wait: the call is bounded by Ai.ProviderTimeoutSeconds
// (strict composition cap) with full caller-cancellation propagation.

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DentalLab.Application.AI;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.AI;

public sealed class OllamaAiProvider : IAiProvider, IDisposable
{
    public const string ProviderName = "ollama";

    private readonly HttpClient _http;
    private readonly TimeSpan _callTimeout;
    private bool _disposed;

    public OllamaAiProvider(IOptions<AiOptions> options)
        : this(options, null)
    {
    }

    // Test seam: a fake handler observes the exact request the provider sends.
    internal OllamaAiProvider(IOptions<AiOptions> options, HttpMessageHandler? handler)
    {
        ArgumentNullException.ThrowIfNull(options);
        var baseUrl = (options.Value.OllamaBaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (!IsLoopback(baseUrl))
            throw new InvalidOperationException("Ollama base URL must be a loopback address.");
        var model = string.IsNullOrWhiteSpace(options.Value.OllamaModel)
            ? "qwen2.5:7b"
            : options.Value.OllamaModel.Trim();
        _callTimeout = TimeSpan.FromSeconds(Math.Clamp(options.Value.ProviderTimeoutSeconds, 1, 60));
        var transportTimeout = TimeSpan.FromSeconds(Math.Clamp(options.Value.OllamaTimeoutSeconds, 15, 600));
        _http = handler is null
            ? new HttpClient
            {
                BaseAddress = new Uri(baseUrl + "/", UriKind.Absolute),
                Timeout = transportTimeout,
            }
            : new HttpClient(handler)
            {
                BaseAddress = new Uri(baseUrl + "/", UriKind.Absolute),
                Timeout = transportTimeout,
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
        ct.ThrowIfCancellationRequested();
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
        // Strict composition timeout + caller cancellation. The linked CTS is
        // the ONLY timeout the caller observes: HttpClient.Timeout remains as
        // a transport backstop, but any timeout here surfaces as a typed
        // provider-timeout, never a bare TaskCanceledException.
        using var timeout = new CancellationTokenSource(_callTimeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsJsonAsync("api/chat", payload, OllamaJson.Default.OllamaChatRequest, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (ct.IsCancellationRequested)
        {
            // Caller went away: propagate cancellation, do NOT convert to a
            // provider error (prevents "spinner forever" on navigate-away and
            // keeps cooperative cancellation intact).
            throw new OperationCanceledException("AI completion was cancelled by the caller.", ex, ct);
        }
        catch (OperationCanceledException ex)
        {
            throw AiProviderException.Timeout(Name, _callTimeout, ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            // Refused/reset/DNS and interrupted body reads: typed, with the
            // transport exception deliberately detached from the public error.
            throw AiProviderException.Unavailable(Name, ex);
        }
        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw AiProviderException.FromStatus(Name, (int)response.StatusCode);
            OllamaChatResponse? body;
            try
            {
                body = await response.Content.ReadFromJsonAsync(
                    OllamaJson.Default.OllamaChatResponse, linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException ex) when (ct.IsCancellationRequested)
            {
                throw new OperationCanceledException("AI completion was cancelled by the caller.", ex, ct);
            }
            catch (OperationCanceledException ex)
            {
                throw AiProviderException.Timeout(Name, _callTimeout, ex);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException)
            {
                throw AiProviderException.Unavailable(Name, ex);
            }
            catch (JsonException ex)
            {
                throw AiProviderException.Malformed(Name, ex);
            }
            catch (NotSupportedException ex)
            {
                // Wrong content-type on a 200: still a malformed provider body.
                throw AiProviderException.Malformed(Name, ex);
            }
            var text = (body?.Message?.Content ?? string.Empty).Trim();
            if (text.Length == 0) throw AiProviderException.Empty(Name);
            var truncated = false;
            var maxChars = Math.Max(1, request.MaxResponseChars);
            if (text.Length > maxChars)
            {
                text = text[..maxChars];
                truncated = true;
            }
            return new AiCompletionResponse(text, Name, Model,
                (request.SystemPrompt ?? string.Empty).Length + (request.UserContent ?? string.Empty).Length,
                text.Length, truncated);
        }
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
