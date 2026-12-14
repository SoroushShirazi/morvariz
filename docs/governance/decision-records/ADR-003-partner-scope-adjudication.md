# ADR-003 — Partner-scope P0 is not a finding (register stale)

Status: accepted. Date: 2026-11-16 (Phase 10 adjudication).

Context: the quality audit register claims approving a partner silently grants
unrequested scopes and registration hardcodes `partner.cases.read`.

Evidence (current tree, verified by reading code — no change made):
`frontend/src/pages/Partners.tsx` renders a scope picker at registration
(default `cases.read`, user-changeable) and derives approval choices from the
partner's own `requestedScopes` plus already-approved scopes, with an explicit
comment that approval can never silently widen the request; empty approval is
blocked client-side. `PartnerService.DecideAsync` independently rejects
unknown scopes and approvals with zero scopes.

Decision: `NOT_A_VALID_FINDING`. No product change. The audit register entry
should be corrected by its owner; this ADR is the evidence.

Consequences: none for behavior; prevents a future "fix" from breaking a
correct least-privilege flow.
