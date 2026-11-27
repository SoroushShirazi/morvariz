// Regression guards for confirmed copilot trust bugs:
// - the built-in Persian attention chip must never display model prose that is
//   not entailed by the verified facts (invented workshop/speech scenario);
// - «صفحه» must not match the workflow keyword «صف» by substring;
// - an unverifiable composition falls back to the deterministic draft and the
//   engine record stays honest about which engine produced the answer.

using DentalLab.Application.AI;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Options;
using Xunit;

namespace DentalLab.UnitTests;

public sealed class CopilotCompositionTests
{
    private const string AttentionQuestion = "امروز چه چیزی نیاز به توجه دارد؟";
    private const string Invented =
        "چیزی امروزی نیاز به توجه دارد است که توسط یک کارگاه یا مسابقه برای ارائه گفتارهای درباره آن انجام شود.";
    private const string GroundedParaphrase =
        "۳ پروندهٔ باز، ۱ کار تولیدی مسدود و ۲ توقف کیفیت فعال وجود دارد.";

    private sealed class AttentionStub : ICopilotTool
    {
        public string Intent => CopilotIntent.Attention;
        public string Permission => "";
        public Task<CopilotToolResult> ExecuteAsync(
            MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
        {
            var draft = CopilotText.F(request.Lang, "answer.attention", 3, 1, 2);
            return Task.FromResult(new CopilotToolResult(
                Intent, CopilotText.P(request.Lang, "title.attention"), draft,
                [
                    new CopilotFact("job-1", "C-2026-0021", "در حال انجام · C-2026-0021", "blocked"),
                    new CopilotFact("hold-1", "توقف‌های فعال", "بازرسی ناموفق", "hold"),
                    new CopilotFact("case-1", "C-2026-0023", "پذیرفته‌شده · کلینیک نمونه", "status"),
                ],
                [
                    new CopilotSource("production-job", "job-1", "C-2026-0021",
                        $"/org/{ctx.OrgId}/cadcam?job=00000000-0000-0000-0000-000000000001"),
                    new CopilotSource("case", "case-1", "Case C-2026-0023",
                        $"/org/{ctx.OrgId}/cases/00000000-0000-0000-0000-000000000002"),
                    new CopilotSource("production", ctx.OrgId.ToString(), "وضعیت تولید",
                        $"/org/{ctx.OrgId}/production"),
                    new CopilotSource("quality-center", ctx.OrgId.ToString(), "سوابق کیفیت",
                        $"/org/{ctx.OrgId}/quality-center"),
                ],
                [], [], null));
        }
    }

    private sealed class UnknownStub : ICopilotTool
    {
        public string Intent => CopilotIntent.Unknown;
        public string Permission => "";
        public Task<CopilotToolResult> ExecuteAsync(
            MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CopilotToolResult(Intent, "x", "x", [], [], [], [], null));
    }

    private sealed class FixedProvider(string text) : IAiProvider
    {
        public string Name => "ollama";
        public string Model => "qwen2.5:1.5b";
        public bool ExternalModel => false;
        public Task<AiCompletionResponse> CompleteAsync(
            AiCompletionRequest request, CancellationToken ct = default) =>
            Task.FromResult(new AiCompletionResponse(text, Name, Model, 10, text.Length, false));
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

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => new(2026, 11, 26, 0, 0, 0, TimeSpan.Zero);
    }

    private sealed class AllowBudget : IAiBudgetGuard
    {
        public Task<AiBudgetDecision> CheckAsync(
            Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
            Task.FromResult(new AiBudgetDecision(true, null, 0, 500, 0, 5_000_000));
        public Task<AiBudgetDecision> TryReserveAsync(
            Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
            Task.FromResult(new AiBudgetDecision(true, null, 0, 500, 0, 5_000_000));
        public Task ReleaseAsync(Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private static CopilotService Service(IAiProvider provider, CaptureAudit audit) =>
        new(new CopilotToolRegistry([new AttentionStub(), new UnknownStub()]),
            null!, null!, provider, audit, new NoopUow(), new FixedClock(),
            Options.Create(new AiPolicyOptions()), new AllowBudget());

    private static MembershipContext Ctx(Guid orgId) =>
        new(Guid.NewGuid(), Guid.NewGuid(), orgId, null, false,
            ["ai.read", "cases.read", "tasks.read", "quality.read"], 1);

    [Fact]
    public async Task Attention_Question_Falls_Back_On_Invented_Composition()
    {
        var orgId = Guid.NewGuid();
        var audit = new CaptureAudit();
        var result = await Service(new FixedProvider(Invented), audit)
            .AskAsync(Ctx(orgId), new CopilotAskRequest(AttentionQuestion, "fa", null, null));

        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(CopilotIntent.Attention, result.Value.Intent);
        Assert.Equal(CopilotText.F("fa", "answer.attention", 3, 1, 2), result.Value.Answer);
        Assert.DoesNotContain("کارگاه", result.Value.Answer);
        Assert.Equal("local-deterministic", result.Value.Engine.Provider);
        Assert.Contains(CopilotText.P("fa", "limit.composition"), result.Value.Limitations);
        Assert.Contains("composition=rejected", audit.LastDetail);
    }

    [Fact]
    public async Task Attention_Question_Accepts_Verified_Paraphrase()
    {
        var orgId = Guid.NewGuid();
        var result = await Service(new FixedProvider(GroundedParaphrase), new CaptureAudit())
            .AskAsync(Ctx(orgId), new CopilotAskRequest(AttentionQuestion, "fa", null, null));

        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(CopilotIntent.Attention, result.Value.Intent);
        Assert.Equal(GroundedParaphrase, result.Value.Answer);
        Assert.Equal("ollama", result.Value.Engine.Provider);
        Assert.True(result.Value.Engine.NetworkAccess);
        Assert.DoesNotContain(CopilotText.P("fa", "limit.noExternal"), result.Value.Limitations);
        Assert.Contains(CopilotText.P("fa", "limit.localLlm"), result.Value.Limitations);
    }

    [Fact]
    public void Guard_Rejects_Invented_Numbers_And_Internal_Routes()
    {
        CopilotFact[] facts = [new("open", "پروندهٔ باز", "3")];
        Assert.False(CopilotCompositionGuard.IsGrounded(
            "۵ پروندهٔ باز داریم.", "3 پروندهٔ باز", "t", facts, [], out _));
        Assert.False(CopilotCompositionGuard.IsGrounded(
            "مسیر /org/00000000-0000-0000-0000-000000000001 را باز کنید.",
            "3 پروندهٔ باز", "t", facts, [], out _));
        Assert.True(CopilotCompositionGuard.IsGrounded(
            "۳ پروندهٔ باز داریم.", "3 پروندهٔ باز", "t", facts, [], out _));
    }

    [Fact]
    public void Persian_Page_Does_Not_Match_Queue_Keyword()
    {
        Assert.Equal(CopilotIntent.Navigation,
            CopilotIntent.Route("چگونه به صفحه کیفیت بروم؟", false, false));
        Assert.Equal(CopilotIntent.Workflow,
            CopilotIntent.Route("کدام صف بیشترین معطلی را دارد؟", false, false));
        Assert.Equal(CopilotIntent.Navigation,
            CopilotIntent.Route("How do I go to the cases page?", false, false));
        Assert.Equal(CopilotIntent.Workflow,
            CopilotIntent.Route("Which queue is longest?", false, false));
        Assert.Equal(CopilotIntent.Navigation,
            CopilotIntent.Route("كيف أذهب إلى صفحة الجودة؟", false, false));
    }
}
