# Incident and Recovery Procedures (Pilot)

Classification: VERIFIED (primitives) | DECISION REQUIRED (owners, breach clock)

Playbooks reuse Batch 49 §17 primitives; each scenario lists detection → severity → owner → containment → evidence → recovery → communication → verification. Destructive steps need explicit authorization; audit integrity is never sacrificed.

- Authentication failure (lockout waves, refresh reuse): detect via `auth.*` audit + lockout rows; contain by suspend/remove + password reset (revokes all); verify re-login 401/FindActive null.
- Organization access problems / cross-tenant 403/404 spikes: investigate correlation IDs; contain by role strip/removal; verify with cross-org negative probe.
- Asset upload/processing failure: 422 reason to user; re-upload/version; sniff-reject is terminal for that file (by design); storage-full → `degraded` ops + quota decision.
- JobRunner/Outbox failure: depths + dead-letter review; explicit operator retry; poison stays dead-lettered with reason.
- Notification problems: no system exists — any "notification failure" report is a scope misunderstanding; correct the expectation, file a feature request if wanted.
- Database/storage outage: 503 mapping; fail over per operator runbook; restore only via `Restore-Verify` on scratch first (P1-01 prerequisite).
- Provider outage: fail-closed 503; no live providers to disconnect.
- Wrong workflow state: correct via the authorized compensating transition (cancel/revise/rework), never direct DB edits; incorrect-state reports follow the §14 triage (defect vs request).
- Accidental exposure: revoke access, preserve audit + correlation evidence, assess scope via reader queries; breach-notification ownership and timelines are DECISION REQUIRED (no deadlines invented).
