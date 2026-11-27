# V1 Release Blocker Register (Batch109)

## P0 — release blockers: NONE OPEN
Cross-tenant access: closed (enforced + live-verified). Authz bypass: none found (403/401 matrix). Financial correctness: invoices immutable once issued, discount validated, PDF server-rendered from the authorized read model. Case ownership/lifecycle: reason-gated transitions + conflict errors. Tooth/restoration association: FDI refs on lines, chart tab same-source. Asset loss: remove-from-scene never deletes persisted assets (verified in code + Studio copy). Handoff: preflight-gated, version-pinned, cancelable, history-listed. No Prod/Dev writes: enforced by script guards + verified DB targets.

## P1 — must-fix before RC: ALL CLOSED
Navigation completeness (Batch107, 39/39). Dashboard failure mode (classified + specced). Demo tenant+seed+reset+scripts (Batch108, validated GO). Studio dental context + persistence paths (this batch, evidenced). Invite-locator test precision (this batch).

## P2 — accepted with documentation (non-blocking)
Studio local-only drafting aids (labeled); Studio mobile authoring limits (disclosed); ar/de unverified; chart/job-pack standalone shots deferred; search arrow-key roving; device-local pins; native rail tooltips; `overview` label naming; drawer x-slide under reduced-motion.

## External/human gates (CONDITIONAL, not code defects)
No staging/prod environment exists; TLS termination, backups, monitoring, Swagger-disable, legal approvals are owner/infra actions. No vuln-scan tooling run. These gate a *public* release, not the local RC.
