// W3 AI provider reliability (no DB, no network beyond loopback): every
// provider failure is a TYPED AiProviderException the UI can map, timeouts are
// strict, cancellation propagates, the budget cap is atomic under concurrency,
// and API keys never appear in error text.

using System.Net;
using DentalLab.Api.Errors;
using DentalLab.Application.AI;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.AI;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DentalLab.IntegrationTests;

public sealed class AiProviderReliabilityTests
{
    // ---------- fakes ----------

    private sealed class FakeHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return respond(request, cancellationToken);
        }
    }

    private sealed class CaptureLogger<T> : ILogger<T>
    {
        public List<string> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add(formatter(state, exception));
            if (exception is not null) Entries.Add(exception.ToString());
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    private static OllamaAiProvider Ollama(
        FakeHandler handler, int timeoutSeconds = 15, string baseUrl = "http://127.0.0.1:11434") =>
        new(Options.Create(new AiOptions
        {
            Provider = "ollama",
            OllamaBaseUrl = baseUrl,
            OllamaModel = "qwen2.5:7b",
            OllamaTimeoutSeconds = 120,
            ProviderTimeoutSeconds = timeoutSeconds,
        }), handler);

    private static OpenAiCompatibleAiProvider Compatible(
        FakeHandler handler, int timeoutSeconds = 15, string apiKey = "test-key") =>
        new(Options.Create(new AiOptions
        {
            Provider = "openai-compatible",
            OpenAiCompatibleBaseUrl = "https://api.example.test/openai/v1",
            OpenAiCompatibleApiKey = apiKey,
            OpenAiCompatibleModel = "gpt-oss-120b",
            OpenAiCompatibleTimeoutSeconds = 120,
            ProviderTimeoutSeconds = timeoutSeconds,
        }), handler);

    private static AiCompletionRequest Req(int maxChars = 4000) =>
        new("capabilities", "system", "What can you do?", maxChars, Guid.NewGuid(), Guid.NewGuid());

    private sealed class FakeReader : IAuditReader
    {
        public int Total;
        public Func<int, IReadOnlyList<AuditEntry>>? Pages;
        public Task<AuditPage> QueryAsync(Guid orgId, string? action, DateTimeOffset? from, DateTimeOffset? to,
            int page, int pageSize, CancellationToken ct = default,
            string? actor = null, string? resourceKind = null, string? resourceId = null)
        {
            var items = Pages?.Invoke(page) ?? [];
            return Task.FromResult(new AuditPage(items, Total, pageSize));
        }
        public Task<AuditPage> QueryByActorAsync(string actorId, int page, int pageSize, CancellationToken ct = default) =>
            Task.FromResult(new AuditPage([], 0, pageSize));
    }

    private sealed class FakeClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; } = now;
    }

    private static AuditEntry Row(string? detail) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "membership", "m", "ai.copilot-asked",
            "ai-assistance", "r", "success", detail, null, Guid.NewGuid(), DateTimeOffset.UtcNow);

    private static EfAiBudgetGuard Guard(
        FakeReader reader, int dailyCap = 500, int monthlyBudget = 5_000_000, bool enabled = true) =>
        new(reader, Options.Create(new AiPolicyOptions
        {
            AiEnabled = enabled,
            DailyRequestCap = dailyCap,
            MonthlyInputCharBudget = monthlyBudget,
        }), new FakeClock(new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero)));

    // ---------- provider-down -> typed error (no spinner, no 500) ----------

    [Fact]
    public async Task ProviderDown_ReturnsTypedUnavailable_NotRawSocketError()
    {
        // Nothing listens on discard-port 9: connection refused, fast.
        using var provider = new OllamaAiProvider(Options.Create(new AiOptions
        {
            Provider = "ollama",
            OllamaBaseUrl = "http://127.0.0.1:9",
            OllamaModel = "qwen2.5:7b",
            OllamaTimeoutSeconds = 60,
            ProviderTimeoutSeconds = 5,
        }));
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
        Assert.Equal("provider-unavailable", ex.Code);
        Assert.Equal("ollama", ex.Provider);
    }

    [Fact]
    public async Task Http500_MapsToUnavailable_429_ToRateLimited_401_ToUnauthorized()
    {
        var table = new (HttpStatusCode Status, string Code)[]
        {
            (HttpStatusCode.InternalServerError, "provider-unavailable"),
            (HttpStatusCode.BadGateway, "provider-unavailable"),
            ((HttpStatusCode)429, "provider-rate-limited"),
            (HttpStatusCode.Unauthorized, "provider-unauthorized"),
            (HttpStatusCode.Forbidden, "provider-unauthorized"),
        };
        foreach (var (status, code) in table)
        {
            var handler = new FakeHandler((_, _) => Task.FromResult(Json("{}", status)));
            using var provider = Ollama(handler);
            var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
            Assert.Equal(code, ex.Code);
        }
    }

    // ---------- timeout + cancellation ----------

    [Fact]
    public async Task SlowProvider_ReturnsTypedTimeout_WithinStrictCap()
    {
        var handler = new FakeHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return Json("""{"message":{"content":"too late"}}""");
        });
        using var provider = Ollama(handler, timeoutSeconds: 1);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
        sw.Stop();
        Assert.Equal("provider-timeout", ex.Code);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"took {sw.Elapsed}");
    }

    [Fact]
    public async Task SlowCompatibleProvider_ReturnsTypedTimeout()
    {
        var handler = new FakeHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return Json("""{"choices":[{"message":{"content":"too late"}}]}""");
        });
        using var provider = Compatible(handler, timeoutSeconds: 1);
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
        Assert.Equal("provider-timeout", ex.Code);
    }

    [Fact]
    public async Task TransportReset_ReturnsTypedUnavailable_NotRawIoError()
    {
        var handler = new FakeHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new IOException("simulated reset")));
        using var provider = Ollama(handler);
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
        Assert.Equal("provider-unavailable", ex.Code);
        Assert.DoesNotContain("simulated reset", ex.ToString());
    }

    [Fact]
    public async Task CancelledCaller_PropagatesCancellation_NeverWrappedAsProviderError()
    {
        var handler = new FakeHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return Json("""{"message":{"content":"too late"}}""");
        });
        using var provider = Ollama(handler);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => provider.CompleteAsync(Req(), cts.Token));
    }

    // ---------- malformed / empty bodies -> typed errors ----------

    [Fact]
    public async Task MalformedJson_ReturnsTypedError_Not500()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json("this is not json {{{")));
        using var provider = Ollama(handler);
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
        Assert.Equal("provider-malformed-response", ex.Code);
    }

    [Fact]
    public async Task MalformedCompatibleJson_ReturnsTypedError()
    {
        var handler = new FakeHandler((_, _) => Task.FromResult(Json("[1,2,")));
        using var provider = Compatible(handler);
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
        Assert.Equal("provider-malformed-response", ex.Code);
    }

    [Fact]
    public async Task EmptyCompletion_ReturnsTypedError()
    {
        var handler = new FakeHandler((_, _) =>
            Task.FromResult(Json("""{"message":{"content":"   "}}""")));
        using var provider = Ollama(handler);
        var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
        Assert.Equal("provider-empty-response", ex.Code);
    }

    // ---------- secrets never leak ----------

    [Fact]
    public async Task ApiKey_NeverAppears_InTypedError_OnFailure()
    {
        const string secret = "SECRET-LEAK-PROBE-9f8e7d6c5b4a";
        var old1 = Environment.GetEnvironmentVariable("MORVARIZ_AI_API_KEY");
        var old2 = Environment.GetEnvironmentVariable("OPENAI_COMPATIBLE_API_KEY");
        Environment.SetEnvironmentVariable("MORVARIZ_AI_API_KEY", secret);
        Environment.SetEnvironmentVariable("OPENAI_COMPATIBLE_API_KEY", null);
        try
        {
            var handler = new FakeHandler((_, _) =>
                Task.FromResult(Json("boom", HttpStatusCode.InternalServerError)));
            using var provider = Compatible(handler, apiKey: "config-key-ignored-because-env-wins");
            var ex = await Assert.ThrowsAsync<AiProviderException>(() => provider.CompleteAsync(Req()));
            Assert.Equal("provider-unavailable", ex.Code);
            Assert.DoesNotContain(secret, ex.Message);
            Assert.DoesNotContain(secret, ex.ToString());
            // The key IS still wired correctly (proves env-first auth works).
            Assert.Equal("Bearer", handler.LastRequest?.Headers.Authorization?.Scheme);
            Assert.Equal(secret, handler.LastRequest?.Headers.Authorization?.Parameter);
        }
        finally
        {
            Environment.SetEnvironmentVariable("MORVARIZ_AI_API_KEY", old1);
            Environment.SetEnvironmentVariable("OPENAI_COMPATIBLE_API_KEY", old2);
        }
    }

    [Fact]
    public async Task UnhandledProviderFailure_IsTypedProblem_Not500_AndNeverLogsSecrets()
    {
        const string secret = "SECRET-PROBLEM-AND-LOG-PROBE";
        await using var responseBody = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Response.Body = responseBody;
        context.RequestServices = new ServiceCollection().AddOptions().BuildServiceProvider();
        context.Request.Headers.AcceptLanguage = "en";
        var logger = new CaptureLogger<GlobalExceptionHandler>();
        var handler = new GlobalExceptionHandler(logger);
        var exception = new AiProviderException(
            "openai-compatible", "provider-timeout", $"unsafe message {secret}",
            new IOException($"unsafe inner {secret}"));

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status504GatewayTimeout, context.Response.StatusCode);
        responseBody.Position = 0;
        using var body = await System.Text.Json.JsonDocument.ParseAsync(responseBody);
        Assert.Equal("provider-timeout", body.RootElement.GetProperty("code").GetString());
        var exposed = body.RootElement.GetRawText() + string.Join("\n", logger.Entries);
        Assert.DoesNotContain(secret, exposed);
        Assert.DoesNotContain("unsafe inner", exposed);
    }

    // ---------- budget: exhausted caps block ----------

    [Fact]
    public async Task DailyCap_Exhausted_Blocks_WithClearCode()
    {
        var reader = new FakeReader { Total = 500 };
        var decision = await Guard(reader, dailyCap: 500).CheckAsync(Guid.NewGuid(), 100);
        Assert.False(decision.Allowed);
        Assert.Equal("daily-cap", decision.Reason);
    }

    [Fact]
    public async Task MonthlyBudget_Exhausted_Blocks_WithClearCode()
    {
        var reader = new FakeReader
        {
            Total = 3,
            Pages = page => page == 1
                ? [Row("in=10;inputChars=4000000;outputChars=5"), Row("in=10;inputChars=2000000;outputChars=5")]
                : [],
        };
        var decision = await Guard(reader, monthlyBudget: 5_000_000).CheckAsync(Guid.NewGuid(), 100);
        Assert.False(decision.Allowed);
        Assert.Equal("monthly-budget", decision.Reason);
    }

    [Fact]
    public async Task TruncatedMonthlyScan_FailsClosed_NeverUndercounts()
    {
        // 40 full pages: the guard cannot prove the budget holds, so it must
        // deny rather than silently undercount (cost-blowout direction).
        var reader = new FakeReader
        {
            Total = 100,
            Pages = _ => Enumerable.Range(0, 500).Select(_ => Row("inputChars=1;outputChars=1")).ToList(),
        };
        var decision = await Guard(reader, monthlyBudget: 5_000_000).CheckAsync(Guid.NewGuid(), 100);
        Assert.False(decision.Allowed);
        Assert.Equal("monthly-budget", decision.Reason);
    }

    [Fact]
    public async Task DisabledPolicy_Denies_WithDisabledCode()
    {
        var decision = await Guard(new FakeReader(), enabled: false).CheckAsync(Guid.NewGuid(), 10);
        Assert.False(decision.Allowed);
        Assert.Equal("disabled", decision.Reason);
    }

    // ---------- budget: concurrent race never overspends ----------

    [Fact]
    public async Task ConcurrentReserve_Race_NeverOverspends_DailyCap()
    {
        var orgId = Guid.NewGuid();
        var guard = Guard(new FakeReader { Total = 0 }, dailyCap: 1);
        var tasks = Enumerable.Range(0, 32)
            .Select(_ => guard.TryReserveAsync(orgId, 50))
            .ToArray();
        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r.Allowed));
        Assert.All(results.Where(r => !r.Allowed), r => Assert.Equal("daily-cap", r.Reason));
        // The winner's own hold is added after its decision snapshot, so its
        // DailyUsed reads 0 while a concurrent re-check observes the hold.
        var winner = results.Single(r => r.Allowed);
        Assert.Equal(0, winner.DailyUsed);
        var during = await guard.CheckAsync(orgId, 50);
        Assert.Equal(1, during.DailyUsed);
        Assert.False(during.Allowed);
        await guard.ReleaseAsync(orgId, 50);
        var after = await guard.CheckAsync(orgId, 50);
        Assert.True(after.Allowed);
    }

    [Fact]
    public async Task ConcurrentReserve_Race_NeverOverspends_MonthlyBudget()
    {
        var orgId = Guid.NewGuid();
        var reader = new FakeReader { Total = 0 };
        var guard = Guard(reader, dailyCap: 500, monthlyBudget: 100);
        var results = await Task.WhenAll(Enumerable.Range(0, 32)
            .Select(_ => guard.TryReserveAsync(orgId, 60)));

        Assert.Equal(1, results.Count(r => r.Allowed));
        Assert.All(results.Where(r => !r.Allowed), r => Assert.Equal("monthly-budget", r.Reason));
        await guard.ReleaseAsync(orgId, 60);
        Assert.True((await guard.CheckAsync(orgId, 60)).Allowed);
    }

    [Fact]
    public async Task ConcurrentReserve_AcrossScopedGuards_SharesOneAtomicLedger()
    {
        var orgId = Guid.NewGuid();
        var reader = new FakeReader { Total = 0 };
        var firstScope = Guard(reader, dailyCap: 1);
        var secondScope = Guard(reader, dailyCap: 1);
        var results = await Task.WhenAll(Enumerable.Range(0, 32).Select(i =>
            (i % 2 == 0 ? firstScope : secondScope).TryReserveAsync(orgId, 50)));

        Assert.Equal(1, results.Count(r => r.Allowed));
        Assert.All(results.Where(r => !r.Allowed), r => Assert.Equal("daily-cap", r.Reason));
        await firstScope.ReleaseAsync(orgId, 50);
        Assert.True((await secondScope.CheckAsync(orgId, 50)).Allowed);
    }

    [Fact]
    public async Task ConcurrentReleases_DoNotLeakReservations()
    {
        var orgId = Guid.NewGuid();
        var guard = Guard(new FakeReader { Total = 0 }, dailyCap: 2);
        Assert.True((await guard.TryReserveAsync(orgId, 100)).Allowed);
        Assert.True((await guard.TryReserveAsync(orgId, 100)).Allowed);

        await Task.WhenAll(guard.ReleaseAsync(orgId, 100), guard.ReleaseAsync(orgId, 100));

        var after = await guard.CheckAsync(orgId, 0);
        Assert.True(after.Allowed);
        Assert.Equal(0, after.DailyUsed);
    }

    [Fact]
    public async Task ReleasedHold_DoesNotLeak_IntoLaterChecks()
    {
        var orgId = Guid.NewGuid();
        var guard = Guard(new FakeReader { Total = 0 }, dailyCap: 500);
        var first = await guard.TryReserveAsync(orgId, 1_000);
        Assert.True(first.Allowed);
        var held = await guard.CheckAsync(orgId, 0);
        Assert.Equal(1, held.DailyUsed); // the racing hold is visible
        await guard.ReleaseAsync(orgId, 1_000);
        var after = await guard.CheckAsync(orgId, 0);
        Assert.Equal(0, after.DailyUsed);
    }

    // ---------- copilot: failure is visible, never silent ----------

    private sealed class ThrowingProvider(string code) : IAiProvider
    {
        public string Name => "openai-compatible";
        public string Model => "gpt-oss-120b";
        public bool ExternalModel => true;
        public Task<AiCompletionResponse> CompleteAsync(AiCompletionRequest request, CancellationToken ct = default) =>
            throw new AiProviderException(Name, code, $"simulated {code}");
    }

    private sealed class BlockingProvider : IAiProvider
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string Name => "openai-compatible";
        public string Model => "gpt-oss-120b";
        public bool ExternalModel => true;
        public async Task<AiCompletionResponse> CompleteAsync(
            AiCompletionRequest request, CancellationToken ct = default)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            throw new OperationCanceledException(ct);
        }
    }

    private sealed class CapabilitiesStub : ICopilotTool
    {
        public string Intent => CopilotIntent.Capabilities;
        public string Permission => "";
        public Task<CopilotToolResult> ExecuteAsync(MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CopilotToolResult(
                Intent, "Title", "Template answer from verified records.",
                [], [], ["base limitation"], [], null));
    }

    /// <summary>Non-meta intent with a citable source: the only path where the model
    /// is allowed to compose (meta answers never call it, and composition requires
    /// at least one verified source).</summary>
    private sealed class CaseSearchStub : ICopilotTool
    {
        public string Intent => CopilotIntent.CaseSearch;
        public string Permission => "cases.read";
        public Task<CopilotToolResult> ExecuteAsync(MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CopilotToolResult(
                Intent, "Case search", "Template answer from verified records.",
                [new CopilotFact("status", "Status", "Draft")],
                [new CopilotSource("case", Guid.NewGuid().ToString(), "Case demo", $"/org/{ctx.OrgId}/cases")],
                [], [], null));
    }

    private sealed class UnknownStub : ICopilotTool
    {
        public string Intent => CopilotIntent.Unknown;
        public string Permission => "";
        public Task<CopilotToolResult> ExecuteAsync(MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CopilotToolResult(Intent, "Not understood", "Unknown.", [], [], [], [], null));
    }

    private sealed class CaptureAudit : IAuditWriter
    {
        public string LastDetail { get; private set; } = "";
        public Task WriteAsync(Guid tenantId, string actorKind, string actorId, string action,
            string resourceKind, string resourceId, string outcome,
            string? detail = null, string? reason = null, Guid? correlationId = null,
            CancellationToken ct = default)
        {
            LastDetail = detail ?? "";
            return Task.CompletedTask;
        }
    }

    private sealed class NoopUow : IUnitOfWork
    {
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(
            System.Data.IsolationLevel isolation, CancellationToken ct = default) =>
            Task.FromResult<IUnitOfWorkTransaction>(new NoopTx());
        private sealed class NoopTx : IUnitOfWorkTransaction
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
        }
    }

    private sealed class LedgerBudget : IAiBudgetGuard
    {
        public int Reserves;
        public int Releases;
        public Task<AiBudgetDecision> CheckAsync(Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
            Task.FromResult(new AiBudgetDecision(true, null, 0, 500, 0, 5_000_000));
        public Task<AiBudgetDecision> TryReserveAsync(Guid orgId, int estimatedInputChars, CancellationToken ct = default)
        {
            Reserves++;
            return Task.FromResult(new AiBudgetDecision(true, null, 0, 500, 0, 5_000_000));
        }
        public Task ReleaseAsync(Guid orgId, int estimatedInputChars, CancellationToken ct = default)
        {
            Releases++;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Copilot_ProviderFailure_ReturnsTypedFailure_NotStaleTemplate()
    {
        var orgId = Guid.NewGuid();
        var audit = new CaptureAudit();
        var ledger = new LedgerBudget();
        var registry = new CopilotToolRegistry([new CaseSearchStub(), new UnknownStub()]);
        var svc = new CopilotService(
            registry, null!, null!, new ThrowingProvider("provider-timeout"), audit,
            new NoopUow(), new FakeClock(DateTimeOffset.UtcNow),
            Options.Create(new AiPolicyOptions()), ledger);
        var ctx = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), orgId, null, false, ["ai.read"], 1);

        var result = await svc.AskAsync(ctx,
            new CopilotAskRequest("Status of this case", "en", null, null, ConsentExternal: true));

        // Current contract: a compose failure is fail-closed (typed error), never a
        // successful reply that silently substitutes the deterministic draft.
        Assert.True(result.IsFailure);
        Assert.Equal("ai-provider-unavailable", result.Error!.Code);
        Assert.Equal(1, ledger.Reserves);
        // The hold is bounded by TTL; the failure path neither releases it nor writes
        // a success audit row claiming a fallback answer was shown.
        Assert.Equal(0, ledger.Releases);
        Assert.Equal("", audit.LastDetail);
    }

    [Fact]
    public async Task Copilot_CallerCancellation_PropagatesInsteadOfReturningStaleTemplate()
    {
        var orgId = Guid.NewGuid();
        var audit = new CaptureAudit();
        var ledger = new LedgerBudget();
        var provider = new BlockingProvider();
        var registry = new CopilotToolRegistry([new CaseSearchStub(), new UnknownStub()]);
        var svc = new CopilotService(
            registry, null!, null!, provider, audit,
            new NoopUow(), new FakeClock(DateTimeOffset.UtcNow),
            Options.Create(new AiPolicyOptions()), ledger);
        var ctx = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), orgId, null, false, ["ai.read"], 1);
        using var cts = new CancellationTokenSource();

        var ask = svc.AskAsync(ctx,
            new CopilotAskRequest("Status of this case", "en", null, null, ConsentExternal: true), cts.Token);
        await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ask);
        Assert.Equal(1, ledger.Reserves);
        Assert.Equal("", audit.LastDetail);
    }

    // ---------- local provider bounds ----------

    [Fact]
    public async Task LocalProvider_HonoursCancellation_AndClampsBounds()
    {
        var provider = new LocalDeterministicAiProvider();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => provider.CompleteAsync(Req(), cts.Token));
        // Degenerate max chars never throws (clamped to >= 1).
        var ok = await provider.CompleteAsync(Req(maxChars: -5));
        Assert.NotNull(ok.Text);
    }
}
