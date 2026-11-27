// MP21: unit tests for AI external-composition failure handling (ADR-0020, OQ-S7).
// - Local/deterministic path never calls the provider (template only).
// - External path without per-question consent is denied before any record,
//   tool, or provider call.
// - External provider outage is an explicit typed failure, never a successful
//   answer with a hidden limitation.
// Production budget enforcement is audit-backed (audit metadata only, never
// prompts or payloads) with no DB schema changes.

using DentalLab.Application.AI;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Options;

namespace DentalLab.UnitTests;

public sealed class CopilotBudgetTests
{
    private sealed class CountingProvider(string name, bool external, bool throwOnCall = false) : IAiProvider
    {
        public int Calls { get; private set; }
        public string Name => name;
        public string Model => "test-model";
        public bool ExternalModel => external;
        public Task<AiCompletionResponse> CompleteAsync(AiCompletionRequest request, CancellationToken ct = default)
        {
            Calls++;
            if (throwOnCall) throw new InvalidOperationException("budget exceeded");
            return Task.FromResult(new AiCompletionResponse("composed", Name, Model, 10, 8, false));
        }
    }

    private sealed class CapabilitiesStub : ICopilotTool
    {
        public int Calls { get; private set; }
        public string Intent => CopilotIntent.Capabilities;
        public string Permission => "";
        public Task<CopilotToolResult> ExecuteAsync(MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(new CopilotToolResult(
                Intent, "Title", "Template answer from verified records.",
                [], [], ["base limitation"], [], null));
        }
    }

    private sealed class UnknownStub : ICopilotTool
    {
        public string Intent => CopilotIntent.Unknown;
        public string Permission => "";
        public Task<CopilotToolResult> ExecuteAsync(MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CopilotToolResult(
                Intent, "Not understood", "Unknown.", [], [], [], [], null));
    }

    /// <summary>Grounded, non-meta stub: one org-scoped verified source, so the
    /// composition path is actually eligible to call the provider. Meta intents
    /// (capabilities/navigation/unknown) never compose, by design.</summary>
    private sealed class GroundedStub : ICopilotTool
    {
        public string Intent => CopilotIntent.Forecasting;
        public string Permission => "";
        public Task<CopilotToolResult> ExecuteAsync(MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CopilotToolResult(
                Intent, "Forecast", "Template forecast from verified records.",
                [new CopilotFact("due", "Due", "in 3 days")],
                [new CopilotSource("case", "c-1", "Case C-1",
                    $"/org/{ctx.OrgId}/cases/00000000-0000-0000-0000-000000000001")],
                [], [], null));
    }

    private sealed class CaptureAudit : IAuditWriter
    {
        public int Calls { get; private set; }
        public string LastAction { get; private set; } = "";
        public string LastOutcome { get; private set; } = "";
        public string LastDetail { get; private set; } = "";
        public Task WriteAsync(Guid tenantId, string actorKind, string actorId, string action,
            string resourceKind, string resourceId, string outcome,
            string? detail = null, string? reason = null, Guid? correlationId = null,
            CancellationToken ct = default)
        {
            Calls++;
            LastAction = action;
            LastOutcome = outcome;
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

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => new(2026, 11, 23, 0, 0, 0, TimeSpan.Zero);
    }

    private sealed class AllowBudget : IAiBudgetGuard
    {
        public Task<AiBudgetDecision> CheckAsync(
            Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
            Task.FromResult(new AiBudgetDecision(true, null, 0, 500, 0, 5_000_000));
    }

    private static CopilotService NewService(
        CountingProvider provider, CaptureAudit audit, CapabilitiesStub? capabilities = null,
        AiPolicyOptions? policy = null, IAiBudgetGuard? budget = null)
    {
        capabilities ??= new CapabilitiesStub();
        var registry = new CopilotToolRegistry([capabilities, new UnknownStub(), new GroundedStub()]);
        return new CopilotService(
            registry,
            null!,
            null!,
            provider,
            audit,
            new NoopUow(),
            new FixedClock(),
            Options.Create(policy ?? new AiPolicyOptions()),
            budget ?? new AllowBudget());
    }

    private static MembershipContext Ctx(Guid orgId) =>
        new(Guid.NewGuid(), Guid.NewGuid(), orgId, null, false, ["ai.read"], 1);

    [Fact]
    public async Task Local_Provider_Is_Never_Called_Template_Only()
    {
        var orgId = Guid.NewGuid();
        var provider = new CountingProvider("local-deterministic", external: false);
        var audit = new CaptureAudit();
        var svc = NewService(provider, audit);

        var result = await svc.AskAsync(Ctx(orgId), new CopilotAskRequest("What can you do?", "en", null, null));

        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(0, provider.Calls);
        Assert.Equal("Template answer from verified records.", result.Value.Answer);
        Assert.Equal("local-deterministic", result.Value.Engine.Provider);
        Assert.False(result.Value.Engine.ExternalModel);
        Assert.False(result.Value.Engine.NetworkAccess);
        Assert.Equal("What can you do?".Length, result.Value.InputChars);
        Assert.Equal(result.Value.Answer.Length, result.Value.OutputChars);
        Assert.Contains("in=16", audit.LastDetail);
    }

    [Fact]
    public async Task External_Without_Consent_Is_Rejected_Before_Provider()
    {
        var orgId = Guid.NewGuid();
        var provider = new CountingProvider("openai-compatible", external: true);
        var capabilities = new CapabilitiesStub();
        var audit = new CaptureAudit();
        var svc = NewService(provider, audit, capabilities);

        var result = await svc.AskAsync(Ctx(orgId), new CopilotAskRequest("What can you do?", "en", null, null));

        Assert.True(result.IsFailure);
        Assert.Equal("ai-consent-required", result.Error!.Code);
        Assert.Equal(0, provider.Calls);
        Assert.Equal(0, capabilities.Calls);
        Assert.Equal(0, audit.Calls);
    }

    [Fact]
    public async Task External_With_Consent_Outage_Returns_Typed_Failure()
    {
        var orgId = Guid.NewGuid();
        // Throwing provider simulates an outage at compose time: no answer is
        // accepted and the HTTP layer can emit ai-provider-unavailable. The
        // question must be record-grounded: meta intents never reach the model.
        var provider = new CountingProvider("openai-compatible", external: true, throwOnCall: true);
        var audit = new CaptureAudit();
        var svc = NewService(provider, audit);

        var result = await svc.AskAsync(Ctx(orgId),
            new CopilotAskRequest("Forecast production volume for the next week", "en", null, null, ConsentExternal: true));

        Assert.True(result.IsFailure);
        Assert.Equal("ai-provider-unavailable", result.Error!.Code);
        Assert.Equal(1, provider.Calls);
        Assert.Equal(0, audit.Calls);
    }

    [Fact]
    public void Policy_Defaults_Enable_Ai_With_Sane_Caps()
    {
        var policy = new AiPolicyOptions();
        Assert.True(policy.AiEnabled);
        Assert.Equal(500, policy.DailyRequestCap);
        Assert.Equal(5_000_000, policy.MonthlyInputCharBudget);
    }
}
