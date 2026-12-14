# ADR-0017 — Authorization: Policies, Resource-Level Checks & Clinic Separation

- **Status:** Proposed · **Date:** 2026-10-19.
- **Context/Problem:** M01 gives a permission catalog + role matrix + portal partition rule; code must enforce
  `permission + tenant + branch/dept scope + resource ownership` on every path (INV-001/003), including
  dentist-portal blindness to internal data and other clinics.

## Options
1. Policy-based authZ: permission claims per membership + `IAuthorizationHandler` resource checks per AR +
   query-layer scope predicates (dental portal = forced clinic filter) (proposal). 2. Role-name checks in
   controllers. 3. UI-only hiding for portal.

## Pros/Cons
- Opt1: + default-deny, + testable matrix, + SoD enforceable; − handler per resource (bounded, templated).
- Opt2: − renames break security, no resource ownership; rejected. Opt3: − not authorization; rejected.

## Decision (proposal)
Opt1. Mechanics: login → membership selection (one active org/session) → permission claims issued per
membership (+ scope claims). Every endpoint declares its permission string(s) from the M01 catalog (fixed
D-03…D-06 set). Resource handlers verify ownership/visibility (case.clinic == membership.clinic for portal;
task/case assignment; internal-vs-customer message/file flags; `design.upload`→C9 submit path per G-02).
Global-filter bypass allowlist: audit/platform reads only, each call site reviewed + tested. SoD pairs
(`quality.inspect`≠`quality.override`, `finance.payment.record`≠refund-approve, `workflow.manage`≠`publish`)
locked in M04 design review.

## Rationale
Only design making the 20 acceptance scenarios (§16) passable, especially IDOR + escalation + portal cases.

## Consequences
+ Provable matrix. − Cross-cutting code in every slice (template + tests standardize it).

## Impact on contexts & M01
Enforces roles-and-permissions catalog; no M01 change (D-03…D-06 already applied).

## Risks & mitigations
Missed handler → permission-matrix API tests per endpoint (M04 harness generates the matrix). Claim bloat →
minimal permission set per membership + short-lived tokens.

## Validation
M04: full matrix test (role × endpoint × tenant/clinic scope), IDOR suite, portal-blindness suite.

## M04 evidence (2026-10-19, implemented on identity slice — status stays Proposed until business resources prove it)
perm:{catalog} policies + resource handlers + forced clinic/org filters + SoD pairs (owner-transfer,
self-change bans, must-possess grants) enforced and tested over HTTP (M04ApiTests: 403/401/404-blind,
revocation effect, escalation denials). Portal blindness + business-resource IDOR pending M05+ slices.
