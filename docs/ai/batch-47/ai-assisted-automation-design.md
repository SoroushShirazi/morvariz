# AI-Assisted Automation Design

Classification: UNSUPPORTED (engine) | IMPLEMENTED (advisory guardrail)

## Finding

No automation triggers, conditions, actions, simulation, approval, or execution exist in-repo (baseline §3: zero `Automation|RuleEngine|Trigger` functional hits). There is therefore no safe rule-creation target.

## Advisory behavior (IMPLEMENTED)

`AiAutomationAdvisor.AdviseAsync` (`perm:ai.execute`):

- Input: `AutomationDraftProposal{PlainLanguage, ProposedTrigger?, ProposedConditions[], ProposedActions[]}` (length-bounded).
- Validation: every proposed trigger/condition/action is checked against the ACTUAL catalogs (`ActualTriggers/Conditions/Actions` — all empty) and reported as unsupported.
- Output: `AutomationDraftAdvice{CanActivate=false, Supported*=∅, Problems[], Explanation}`. Always explains that activation/simulation/approval do not exist; no rule created/activated/executed.
- Audit: `ai.automation-advised` (truncated description only).

## Future gate (DECISION REQUIRED)

A future automation milestone must land: trigger catalog, condition evaluator, allowlisted actions, simulation/preview, approval gates, permission checks, idempotent execution via `JobQueue`, outbox integration — before any AI drafting is promotable. AI may then propose ONLY catalog entries; activation still requires the existing approval flow.

## Tests

`AiCopilotTests.Automation_Advise_Never_Activates_And_Requires_AiExecute`: `CanActivate=false`, empty catalogs, non-empty problems; `ai.read`-only context → `forbidden`.
