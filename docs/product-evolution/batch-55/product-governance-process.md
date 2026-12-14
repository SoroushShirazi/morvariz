# Product Governance Process (Repeatable Decision Gate)

Every future proposal (bug, operational improvement, usability improvement, feature, integration, commercial decision, research) must include: user problem + evidence class (REAL/MEASURED/REPRODUCED/SUPPORT/TEST/SYNTHETIC — inference forbidden) + existing functionality + expected value + technical impact + security implications + commercial impact + implementation cost + acceptance criteria + measurement plan.

Triage: bugs (reproducible → before/after + regression test, e.g., Batch 52 P1-01) | operational improvements (measured pain + existing-surface extension) | usability (measured friction or user report) | features (all fields + approvals) | integrations (provider + protocol + sandbox first) | commercial (Product + Finance + contract) | research (time-boxed, no production promises).

Hard gates: no speculative features for technical interest (Batch 55 empty selection is the precedent); no duplicate subsystems (annotation overlay rejection is the precedent); no invented rules/prices/capacity/claims; no weakening authZ/transactions/idempotency/retention; no commit/deploy without authorization. Review cadence + owner assignment: DECISION REQUIRED (process needs an owner to function).
