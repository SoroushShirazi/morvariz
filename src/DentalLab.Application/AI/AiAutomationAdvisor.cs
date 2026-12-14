// Batch 47: AI-assisted automation advisor (see ai-assisted-automation-design.md).
// Advisory ONLY. There is no automation engine in-repo (baseline UNSUPPORTED), so
// this advisor validates proposals against the ACTUAL catalog — which is empty —
// and always explains that activation/simulation is unavailable. It never creates,
// activates, or executes rules and never invents triggers/conditions/actions.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;

namespace DentalLab.Application.AI;

public sealed record AutomationDraftProposal(
    string PlainLanguage,
    string? ProposedTrigger,
    IReadOnlyList<string> ProposedConditions,
    IReadOnlyList<string> ProposedActions);

public sealed record AutomationDraftAdvice(
    bool CanActivate,
    IReadOnlyList<string> SupportedTriggers,
    IReadOnlyList<string> SupportedConditions,
    IReadOnlyList<string> SupportedActions,
    IReadOnlyList<string> Problems,
    string Explanation);

public sealed class AiAutomationAdvisor(
    IAuditWriter audit,
    IUnitOfWork uow)
{
    // Actual catalog verified against src/: no automation engine exists.
    public static readonly IReadOnlyList<string> ActualTriggers = Array.Empty<string>();
    public static readonly IReadOnlyList<string> ActualConditions = Array.Empty<string>();
    public static readonly IReadOnlyList<string> ActualActions = Array.Empty<string>();

    public async Task<Result<AutomationDraftAdvice>> AdviseAsync(
        MembershipContext ctx, AutomationDraftProposal proposal, CancellationToken ct = default)
    {
        if (!ctx.Has("ai.execute")) return Result<AutomationDraftAdvice>.Fail(Errors.Forbidden());
        // Anything that could ever persist/activate needs the approve gate,
        // even though this build only returns non-activatable advice.
        if ((proposal.ProposedTrigger is not null
            || proposal.ProposedConditions.Count > 0
            || proposal.ProposedActions.Count > 0)
            && !ctx.Has("ai.approve-actions"))
            return Result<AutomationDraftAdvice>.Fail(Errors.Forbidden());

        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(proposal.PlainLanguage))
            problems.Add("A plain-language description is required.");
        if (proposal.PlainLanguage?.Length > 2000)
            problems.Add("Description is limited to 2000 characters.");
        if (proposal.ProposedTrigger is not null)
            problems.Add($"Trigger '{AiRedaction.Truncate(proposal.ProposedTrigger, 120)}' is not in the supported catalog (catalog is empty: no automation engine exists).");
        foreach (var c in proposal.ProposedConditions.Take(20))
            problems.Add($"Condition '{AiRedaction.Truncate(c, 120)}' is not in the supported catalog (catalog is empty).");
        foreach (var a in proposal.ProposedActions.Take(20))
            problems.Add($"Action '{AiRedaction.Truncate(a, 120)}' is not in the supported catalog (catalog is empty).");
        problems.Add("Activation, simulation, and approval flows do not exist in this build; no rule can be created or executed from this advice.");

        var advice = new AutomationDraftAdvice(
            CanActivate: false,
            SupportedTriggers: ActualTriggers,
            SupportedConditions: ActualConditions,
            SupportedActions: ActualActions,
            Problems: problems,
            Explanation: "No automation triggers, conditions, or actions are implemented in the repository (verified: zero Automation/RuleEngine hits in src/). " +
                         "This advice only explains what is missing. A future automation milestone must first land a trigger/condition/action catalog " +
                         "with simulation and approval gates; only then can AI draft against an allowlist. No rule was created, activated, or executed.");

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "ai.automation-advised", "ai-assistance", ctx.OrgId.ToString(), "success",
            detail: AiRedaction.Truncate(proposal.PlainLanguage, 300), ct: ct);
        await uow.SaveChangesAsync(ct);
        return Result<AutomationDraftAdvice>.Ok(advice);
    }
}
