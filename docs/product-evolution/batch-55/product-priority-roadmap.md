# Product Priority Roadmap (Transparent Reasoning, No Scores)

Criteria per opportunity: customer impact, operational value, frequency, severity, orgs affected, strategic relevance, complexity, security, maintenance, dependencies. Reasoning stated; no numeric score used.

- P0 Must fix (security/integrity/core ops): EMPTY — Batch 52 closed the sole P1; full suite green; no new reproducible defect found in Batch 55 verification (see `selected-improvements.md` for the verification performed).
- P1 High value (verified operational benefit): EMPTY — every candidate requires an unresolved decision (AV provider, per-site stock domain, group model, notification tracker, AI provider+UI) or lacks user evidence (bulk intake, telemetry).
- P2 Valuable (plan after critical needs): AV verdict integration design (needs provider + policy); per-site inventory scoping (needs domain decision); notification tracker selection (needs EXTERNAL choice); AI UI surface (needs provider + renderer test + approval).
- P3 Optional (no current evidence base): theme-count copy alignment (already correct in UI), chunk-size code-split, receipts client-OpKey, `UserManager` ct forwarding, `ShutdownTimeout` explicit value — all appearance/polish, none behavior-blocking.
- FUTURE OPPORTUNITY (needs customer validation): bulk intake templates, live telemetry, cross-org analytics, SaaS billing, automation engine, advanced geometry service, WCAG formal audit, SSO/SCIM, data residency.

The roadmap's honesty is the point: promoting any P2/P3/FUTURE item without its evidence/approval would violate the batch's own governance.
