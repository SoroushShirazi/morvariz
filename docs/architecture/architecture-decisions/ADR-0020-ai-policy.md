# ADR-0020 — AI Policy & Clinical-Decision Limits

- **Status:** Proposed · **Date:** 2026-10-19.
- **Context/Problem:** Master Prompt §11 + INV-025 + OQ-S7 allow AI ONLY as a governed assistant (summaries,
  missing-field detection, permitted-order Q&A, delay reports, meeting digests, task suggestions, ops analytics).
  Any clinical/diagnostic advice is OUT until licensed review. Provider, budget, and red lines must be explicit.

## Options
1. Provider abstraction (`Microsoft.Extensions.AI`-style `IChatClient` port) + scoped retrieval + redaction +
   proposal-only writes + budgets + eval tests; no provider wired until approved (proposal). 2. Direct provider
   SDK calls per feature. 3. Broad AI agency including clinical advice.

## Pros/Cons
- Opt1: + swappable provider, + least-privilege + audit, + testable safety; − more scaffolding before first use.
- Opt2: − lock-in, scattered redaction, untestable; rejected. Opt3: − safety/legal exposure; rejected outright.

## Decision (proposal)
Opt1. Rules: retrieval filtered by membership scope + tenant (never cross-tenant); PII minimization/redaction
BEFORE provider calls + retention-policy check of provider; prompt/model version + cost/latency logged per
execution; tool registry with schemas + per-tool permission; outputs validated; writes = proposals requiring
`ai.execute` (and `ai.approve-actions` for sensitive); injection screening on files/messages/webhooks;
quota/rate/budget caps with fail-closed overage; outage → degraded/fallback, never fabricated facts;
safety evals (leakage, injection-bypass, hallucination-on-facts) in test suite; clinical red line (OQ-S7):
operational summaries only, evidence-linked, disclaimed.

## Rationale
Only posture honoring "assistant, not authority" with the current team/host and no compliance overclaims.

## Consequences
+ Safe experimentation path to M20. − First AI slice pays scaffolding cost; − provider bill needs a budget owner.

## Impact on contexts & M01
Implements C17 + INV-025; M01 AI examples become eval cases. No M01 change.

## Risks & mitigations
Leakage via prompt → redaction tests + scoped-retrieval tests. Cost blowout → budgets + alerts + kill switch.
Over-trust → UI must label AI output + link evidence (frontend contract note for later).

## Validation
M20: leakage/injection/hallucination eval suites; budget-cap tests; proposal-gate tests; red-line review with specialist.

## Needs owner approval
Provider choice + data-retention terms; monthly budget + rate caps; tool-registry membership; any red-line change (licensed review required).
