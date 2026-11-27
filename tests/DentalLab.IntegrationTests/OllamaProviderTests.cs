// Provider guardrails: the Ollama implementation must only ever talk to a
// loopback daemon (no patient/org data can be routed to a remote host by
// configuration). No network, no DB; pure validation logic.

using DentalLab.Infrastructure.AI;
using Microsoft.Extensions.Options;

namespace DentalLab.IntegrationTests;

public sealed class OllamaProviderTests
{
    private static OllamaAiProvider WithBaseUrl(string url) =>
        new(Options.Create(new AiOptions
        {
            Provider = "ollama",
            OllamaBaseUrl = url,
            OllamaModel = "qwen2.5:7b",
            OllamaTimeoutSeconds = 120,
        }));

    [Theory]
    [InlineData("http://127.0.0.1:11434")]
    [InlineData("http://127.0.0.1:11434/")]
    [InlineData("http://localhost:11434")]
    [InlineData("http://[::1]:11434")]
    public void Loopback_Urls_Are_Accepted(string url)
    {
        using var provider = WithBaseUrl(url);
        Assert.Equal("ollama", provider.Name);
        Assert.Equal("qwen2.5:7b", provider.Model);
    }

    [Theory]
    [InlineData("http://192.168.1.10:11434")]
    [InlineData("http://10.0.0.5:11434")]
    [InlineData("https://127.0.0.1:11434")]
    [InlineData("https://example.com")]
    [InlineData("http://ollama.internal")]
    [InlineData("not-a-url")]
    public void Non_Loopback_Urls_Are_Rejected(string url)
    {
        Assert.Throws<InvalidOperationException>(() => WithBaseUrl(url));
    }

    private static OpenAiCompatibleAiProvider WithCompatibleUrl(string url, string key = "test-key") =>
        new(Options.Create(new AiOptions
        {
            Provider = "openai-compatible",
            OpenAiCompatibleBaseUrl = url,
            OpenAiCompatibleApiKey = key,
            OpenAiCompatibleModel = "gpt-oss-120b",
        }));

    [Fact]
    public void Compatible_Provider_Reports_Loopback_Correctly()
    {
        using var local = WithCompatibleUrl("http://127.0.0.1:11434/v1");
        Assert.False(local.ExternalModel);
        using var remote = WithCompatibleUrl("https://api.groq.com/openai/v1");
        Assert.True(remote.ExternalModel);
    }

    [Theory]
    [InlineData("", "k")]
    [InlineData("http://127.0.0.1:11434/v1", "")]
    [InlineData("not-a-url", "k")]
    public void Compatible_Provider_Rejects_Bad_Config(string url, string key)
    {
        Assert.Throws<InvalidOperationException>(() => WithCompatibleUrl(url, key));
    }
}
