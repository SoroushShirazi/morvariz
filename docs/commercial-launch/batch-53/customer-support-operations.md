# Customer Support Operations

Classification: VERIFIED (primitives) | DECISION REQUIRED (ownership/SLA)

No support team or on-call service exists — procedures below name the ROLE to be assigned, never an invented person/SLA.

- Account support (login/OTP/revocation/membership/permission): investigate via `auth.*`/`membership.*` audit + lockout rows; recover via re-invite, password reset (revokes all), suspend/remove (`TokenVersion` invalidation), role correction (non-escalation enforced). Severity: access loss = high. Evidence: IDs + timestamps + correlation IDs. Escalation: platform owner (assign). Comms: status only, no credential details.
- Organization support (provisioning/config/suspension/reactivation/subscription visibility): re-run onboarding runbook steps; suspension = write-block + reads preserved (Batch 52 guards); subscription questions answered from the agreement (no in-app state). Severity: onboarding block = high.
- Laboratory workflow support (intake/assignment/asset/approval/manufacturing/QC/rework): reproduce on Test with synthetic data first; use record IDs + event trails; dead-letter triage for queue items; sniff-reject = terminal for that file (re-export). Severity by patient-impact proxy: delivery blockage = high.
- Platform support (jobs/outbox/notifications-n/a/storage/providers/performance): depths + recent-failures + counters; restart workers via host; provider outage = fail-closed 503 (no live providers); storage = quota/cap review. Severity: data-loss risk = critical (invoke incident path + backup drill prerequisite).

Every action tenant-scoped and audited; no unrestricted platform access to customer data (none exists — do not create it); customer communication never includes secrets, tokens, or other tenants' data.
