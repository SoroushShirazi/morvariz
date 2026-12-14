# Defect Register (Batch97)

| ID | Area | Sev | Finding | Root cause | Correction | Regression | Result |
|---|---|---|---|---|---|---|---|
| B97-01 | E2E spec authoring | P3 | New batch97 spec used invalid contact category `Reception` (422) | Author guessed enum; valid set is Clinical/Order/Admin/Finance/Procurement/General | Spec fixed to `General` | batch97 4/4 green | Closed — not a product defect |
| B97-02 | Mocked env | P3 | Mocked run failed: no API on `:5199` (stale vite leftovers, API gone) | Prior stack partially reaped | Started API `:5199` on Test DB (PID-verified) | Full mocked 97/97 | Closed — env, not product |
| B97-FLAKE-01 | Integration suite (M04IdentityTests.Parallel_Accept_Race_Yields_Single_Membership) | P2-watch | 1 transient failure in 3 full-suite runs (run 2: 558/559; runs 1+3: 559/559). Failure message not captured (only test name in output) | Undetermined: race-protection path is sound (invitation Accept+RowVersion conflict → Conflict; user-email uniqueness bounds racers). Suspected load-related flake (deadlock/timeout) under 559-test load — NOT reproduced in 4 targeted repeats (1 single + 17 class + 2 singles, all green) | No product change (would be guessing). Next step if it recurs: capture message + add attempt diagnostics | Targeted 20/20 green; full suite 559/559 on re-run | Open watch item — test-infrastructure flake, not a confirmed product defect |
| B97-OBS-01 | State machines | Obs | String-typed `status` params (DesignRevision, Governance, Membership, Equipment) | — | Audited: DesignRevision private+constants; Membership typed enum+guards; Equipment typed enum+Retired-terminal; Governance allowlist-validated | Existing suites 559 | No defect — observation only |
| B97-OBS-02 | Architecture | Obs | `ProductionService` 28 public methods (largest) | Task lifecycle breadth | None (cohesive aggregate; no duplication) | — | Watch item, split only on need |
| B97-OBS-03 | UX (pre-existing) | P3 | i18n literals in Studio/Finance/Governance (check-i18n FAIL lines) | Pre-existing, out of scope | None (documented) | — | Open P3 |

No P0/P1/P2 product defects confirmed. No behavior changed to fix anything (only test-env + spec-authoring corrections).
