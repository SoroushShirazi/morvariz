# User Training Package (Guides Only — No Sessions Scheduled)

Classification: VERIFIED (aligned to implemented functionality) | DECISION REQUIRED (scheduling, languages for delivery)

Guides reference the actual release candidate UI (fa/en/ar/de strings present; screenshots to be captured from the provisioned pilot host — none included here since no host exists). Nothing unsupported is documented as available.

1. First login: register → confirm → login → org select (memberless first-org flow); OTP link flow where enabled; password recovery always-200 semantics.
2. Organization setup: create org, owner role, time zone; invite members (roles, ceiling warning for clinic users); branches.
3. User access: login with `organizationId`, role-gated navigation, access revocation consequences (re-login required after role change).
4. Case submission (clinic): portal order draft → submit; what the lab sees and when.
5. Asset upload: allowed types, 200MB cap, sniff rejections, version supersession (new version never auto-attaches).
6. Design workflow: measurements, collaboration threads, approval pinning exact versions, revision requests and resolution.
7. Approval: clinic approve vs request-revision (reasons), what each state permits next.
8. Manufacturing: status transitions (ready/handover/deliver/fail/return), evidence expectations.
9. QC: record inspection (fail needs reason), rework linkage, append-only history.
10. Rework: from failed inspection, idempotent per inspection.
11. Notifications: explicitly unavailable — where users should look instead (workspace lists, ops screen).
12. Recovery from common errors: 422 validation shape, 404 blindness (no oracle), 403 vs re-login, suspended-org write block, dead-letter triage pointer.
13. Support escalation: what to include (correlation ID from error, org/case IDs, timestamps, screenshots) and response expectations (to be committed by the support owner — DECISION REQUIRED).
