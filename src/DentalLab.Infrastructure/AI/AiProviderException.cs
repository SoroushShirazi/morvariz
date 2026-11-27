// AI provider typed failures. Every remote-provider failure surfaces as an
// AiProviderException with a stable machine-readable Code so the UI can show
// a localized message instead of spinning forever or surfacing a raw 500.
// Messages NEVER contain secrets (API keys), request URLs, prompts, or
// response payloads — only the provider name, the code, and safe metadata
// (HTTP status, elapsed budget). CopilotService treats these as
// template-fallback signals (visible limit.provider notice + audit marker);
// direct callers can switch on Code.

namespace DentalLab.Infrastructure.AI;

public static class AiProviderErrorCodes
{
    public const string Unavailable = "provider-unavailable";
    public const string Timeout = "provider-timeout";
    public const string MalformedResponse = "provider-malformed-response";
    public const string EmptyResponse = "provider-empty-response";
    public const string RateLimited = "provider-rate-limited";
    public const string Unauthorized = "provider-unauthorized";
}

public sealed class AiProviderException : Exception, DentalLab.Application.AI.IAiProviderFailure
{
    public string Provider { get; }
    public string Code { get; }

    public AiProviderException(string provider, string code, string message, Exception? inner = null)
        : base(message, inner)
    {
        Provider = provider;
        Code = code;
    }

    public static AiProviderException Unavailable(string provider, Exception? inner = null) =>
        new(provider, AiProviderErrorCodes.Unavailable,
            $"AI provider '{provider}' is unreachable. The deterministic template answer was kept; retry later.");

    public static AiProviderException Timeout(string provider, TimeSpan limit, Exception? inner = null) =>
        new(provider, AiProviderErrorCodes.Timeout,
            $"AI provider '{provider}' did not answer within {(int)limit.TotalSeconds}s. The deterministic template answer was kept; retry later.");

    public static AiProviderException Malformed(string provider, Exception? inner = null) =>
        new(provider, AiProviderErrorCodes.MalformedResponse,
            $"AI provider '{provider}' returned a response the client could not parse. The deterministic template answer was kept.");

    public static AiProviderException Empty(string provider) =>
        new(provider, AiProviderErrorCodes.EmptyResponse,
            $"AI provider '{provider}' returned an empty completion. The deterministic template answer was kept.");

    public static AiProviderException RateLimited(string provider) =>
        new(provider, AiProviderErrorCodes.RateLimited,
            $"AI provider '{provider}' rate-limited this instance. The deterministic template answer was kept; retry after the budget window.");

    public static AiProviderException Unauthorized(string provider) =>
        // Never says why auth failed and never echoes any credential material.
        new(provider, AiProviderErrorCodes.Unauthorized,
            $"AI provider '{provider}' rejected the request credentials. The deterministic template answer was kept; an operator must rotate configuration.");

    /// <summary>Maps an HTTP status to a typed failure without leaking body/URL/key.</summary>
    public static AiProviderException FromStatus(string provider, int statusCode) =>
        statusCode switch
        {
            429 => RateLimited(provider),
            401 or 403 => Unauthorized(provider),
            _ => new AiProviderException(provider, AiProviderErrorCodes.Unavailable,
                $"AI provider '{provider}' answered HTTP {statusCode}. The deterministic template answer was kept; retry later."),
        };
}
