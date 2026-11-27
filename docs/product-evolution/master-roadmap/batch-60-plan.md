# Batch 60 Plan — Deep Architecture & Service Intelligence

Objective: a developer-usable map of every service/method/dependency (understandability, not size reduction). Read-only discovery may start alongside Batch 59 execution (no shared files if scoped to inventory docs + grep); implementation waits for Batch 59's environment.

Scope: all 4 prod projects; every service (≈38 + advisor), interface, repository, DbContext, entity, DTO, validator, handler, middleware, worker, DI registration (build on Batch 57's workstream-1 inventory — verify counts, don't re-derive blindly). Method catalog for high-risk paths (state transitions, financial writes, membership/permission changes, asset processing, QC, manufacturing, jobs, outbox, automation/AI entry points).

Refactoring rule (strict): only reproducible + understood + rule-backed + regression-covered + in-scope issues; smallest fix + test + relevant suite. Expected outcome based on current evidence: inventory + maps + risk register, likely ZERO code changes (Batch 57 already proved the tree; Batch 60 must not invent work to justify itself).

Effort: discovery S–M (0.5–2 day range); method catalog M (1–3); maps S–M; fixes only as found (each S). Dependencies: Batch 59 environment for any runtime verification (static inventory needs none). Human decisions: none expected unless a structural violation is found (would escalate, not self-approve).
