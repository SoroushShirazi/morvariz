# Rollout & Rollback Plan (Batch98 — phased, no auto-advance)

A: internal synthetic validation (done — this batch). B: internal staff acceptance (needs HR-01..04 on real UI). C: staging rehearsal (BLOCKED — no staging). D: limited real-lab pilot (needs named lab + owner + users + scope + privacy review + verified backup + security review + support owner + stop conditions + sign-off). E: evaluation + decision.
Rollback: stop feature use → reconcile outstanding ops → preserve data → disable integrations (sandbox) → drain jobs → restore prior artifact (forward recovery preferred; no simple-rollback promise where migrations are irreversible) → DB compatibility per migration governance. A rollback document is not a tested rollback.
