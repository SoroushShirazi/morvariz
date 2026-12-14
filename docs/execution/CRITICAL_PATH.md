# Critical Path

1. Isolated e2e re-baseline lands (IN_PROGRESS) → reds triaged → fixes → green.
2. PID 3600 killed by user (admin shell) → Debug stack unblocked.
3. Permission-matrix e2e (P1.AUTH.03) → unlocks automation delay/approval nodes.
4. Delay/approval nodes → grounded AI tools → pilot agent.
5. Learning Center shell → paths → tours (parallelizable, off critical path).
6. Wave-8 gate → release.

Bottlenecks: single-engineer review bandwidth; full-suite wall time (~1h+ per run);
PID 3600 (external dependency: user with admin rights); any test-DB rebuild (~3 min, cheap).
Off-path parallel work: learning content, analytics copy, installer hardening, docs.
