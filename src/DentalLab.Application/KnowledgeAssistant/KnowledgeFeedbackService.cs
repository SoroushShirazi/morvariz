// MP27: human feedback on a knowledge answer. It is persisted for support and
// product review only; it never changes source verification, citations, or
// model state (there is no training pipeline in this deployment).

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.KnowledgeAssistant.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Knowledge;

namespace DentalLab.Application.KnowledgeAssistant;

public sealed class KnowledgeFeedbackService(
    IKnowledgeAnswerFeedbackStore store,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private const int MaxComment = 1000;

    public async Task<Result<KnowledgeFeedbackView>> SubmitAsync(
        MembershipContext ctx, KnowledgeFeedbackInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("knowledge.read")) return Result<KnowledgeFeedbackView>.Fail(Errors.Forbidden());
        var query = (input.Query ?? string.Empty).Trim();
        if (query.Length is < 2 or > 500)
            return Result<KnowledgeFeedbackView>.Fail(Errors.Validation(
                "The original question is required (2-500 characters)."));
        if (!KnowledgeAnswerStatus.All.Contains(input.AnswerStatus, StringComparer.Ordinal))
            return Result<KnowledgeFeedbackView>.Fail(Errors.Validation("Unknown answer status."));
        if (!KnowledgeFeedbackCategory.All.Contains(input.Category, StringComparer.Ordinal))
            return Result<KnowledgeFeedbackView>.Fail(Errors.Validation("Unknown feedback category."));
        var comment = (input.Comment ?? string.Empty).Trim();
        if (comment.Length > MaxComment)
            return Result<KnowledgeFeedbackView>.Fail(Errors.Validation(
                $"Feedback is limited to {MaxComment} characters."));
        var citations = (input.CitationIds ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .Take(10)
            .ToList();
        if (citations.Any(c => c.Length > 160
            || (!c.StartsWith("doc:", StringComparison.Ordinal)
                && !c.StartsWith("tdoc:", StringComparison.Ordinal))))
            return Result<KnowledgeFeedbackView>.Fail(Errors.Validation("Invalid citation reference."));

        var row = new KnowledgeAnswerFeedback
        {
            FeedbackId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = ctx.MembershipId,
            QueryText = query,
            AnswerStatus = input.AnswerStatus,
            Category = input.Category,
            Comment = comment.Length == 0 ? null : comment,
            CitationIdsJson = citations.Count == 0 ? null : JsonSerializer.Serialize(citations),
            CreatedAtUtc = clock.UtcNow
        };
        await store.AddAsync(row, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "knowledge.assistant.feedback", "knowledge-assistant", row.FeedbackId.ToString(),
            "success", detail: $"category={row.Category};status={row.AnswerStatus};citations={citations.Count}",
            ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<KnowledgeFeedbackView>.Ok(
            new KnowledgeFeedbackView(row.FeedbackId, row.Category, row.CreatedAtUtc));
    }
}
