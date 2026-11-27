# Deployment Decisions Register (Unresolved — Nothing Assumed)

Status of every item: OPEN unless noted. No owner is invented; "TBD (human)" marks required human assignment. Blocking scope: DESIGN = blocks design finalization; IMPLEMENTATION = blocks building/running; DEPLOYMENT = blocks actual staging/production use.

1. Staging host approval — Why: no host exists; all staging steps assume one. Required: machine + OS + admin access path. Owner: TBD (human — infra/product). Dependent phase: Batch 59 execution (all of it). Blocks: IMPLEMENTATION + DEPLOYMENT. (Design may proceed; nothing may be provisioned.)
2. Deployment platform/provider — Why: scripts assume self-contained exe + Windows service; any container/cloud host changes the design. Required: explicit platform choice or confirmation of current pattern. Owner: TBD. Dependent: Phase 4 design refinement. Blocks: DESIGN of platform-specific steps; not current docs.
3. TLS termination and DNS — Why: app serves plain HTTP; no HSTS/forwarded-headers; proxy must preserve host/scheme or auth cookies/links break. Required: proxy choice, cert source, DNS names. Owner: TBD. Blocks: staging rehearsal with HTTPS; loopback HTTP rehearsal unaffected.
4. Secrets management — Why: env-only today; no vault, no rotation. Required: explicit decision to keep env-only for staging vs adopt a manager. Owner: TBD (security). Blocks: IMPLEMENTATION of any staging beyond loopback scratch (production use blocked regardless).
5. Monitoring and alerting — Why: no exporter, no dashboard, no on-call. Required: stack choice + ownership. Owner: TBD. Blocks: operational readiness, not design.
6. Backup scheduler — Why: backups are manual script runs; nothing scheduled. Required: schedule + retention + failure alerting decision. Owner: TBD. Blocks: any claim of routine recoverability.
7. Backup retention — Why: artifacts accumulate; no policy. Required: retention windows + deletion approvals. Owner: TBD (with Legal for customer data, when it exists). Blocks: IMPLEMENTATION of scheduled backups.
8. RPO/RTO — Why: unmeasurable without load + drill data at volume. Required: measured values from a timed drill, then targets. Owner: TBD. Blocks: any SLA-adjacent claim (none made).
9. Deployment authorization ownership — Why: every gate needs a named approver. Required: named role/person per gate (migrate, deploy, rollback-with-data). Owner: TBD (human leadership). Blocks: DEPLOYMENT (design complete without it).
10. Production access policy — Why: least-privilege staging/prod access undefined. Required: who may touch prod, how, logged where. Owner: TBD. Blocks: DEPLOYMENT.
11. Incident response ownership — Why: playbooks need an owner and on-call path. Required: named owner + contact path + drill. Owner: TBD. Blocks: operational readiness, not design.

Carried (not re-decided here): Batch 58 witness sign-off; smoke follow-up investigation; scratch artifact cleanup approval; Test-DB orphan-table disposition. P1-01 remains TECHNICALLY EXECUTED — SIGN-OFF PENDING.
