# Pilot Success Criteria (Pre-registered — No Results Yet)

Classification: DECISION REQUIRED (owner sign-off on thresholds marked *)

Every criterion names source, method, evidence, owner, and pass/fail. No invented pass rates or SLAs.

| # | Criterion | Source | Method | Evidence | Owner | Pass rule |
|---|---|---|---|---|---|---|
| 1 | Onboarding completes | Audit `organization.*`/`invitation.*`/`membership.*` | Execute §5 flow on pilot host | Audit rows + smoke log | Pilot lead* | All 9 steps succeed, no 500s |
| 2 | First case traverses submission→delivery | Case/shipment audit + record IDs | Execute §7 path actually taken | Case/task/asset/approval/QC IDs | Lab admin | Terminal state reached with complete trail |
| 3 | Supported workflow succeeds (revision + rework variants) | Same as 2, second case | Variant path with revision loop + rework | Decision reasons + rework linkage | Lab admin | Both variants complete |
| 4 | Asset reliability | Store metadata + ops depths | Upload/version/download cycle | Checksums + version chain | Operator | 0 unexplained failures; all rejects have reasons |
| 5 | Authorization correct | Negative probes + audit | Cross-org/clinic/role probes | 404/403 matrix log | Security owner* | 100% of probes behave per contract |
| 6 | No cross-tenant access | Same as 5 + DB spot check | Same probes + scoped queries | Probe log + query output | Security owner* | Zero leaks (fail = abort pilot) |
| 7 | Job reliability | Counters + depths + dead-letter review | Run backlog through pilot | Throughput/dead-letter log | Operator | 0 stuck items; dead-letters triaged |
| 8 | Notification consistency | n/a (no system) | — | — | — | EXCLUDED (not a criterion) |
| 9 | QC consistency | Inspection rows | Record + review inspections | Verdict/reason completeness | QC lead | 100% fail verdicts carry reasons |
| 10 | Expected-failure recovery | Incident log | Inject scripted failure (e.g., bad upload) | Recovery record | Operator | Documented path works |
| 11 | User understanding | Training checklist | Post-task walkthrough | Checklist sign-off | Pilot lead* | All operators complete unaided pass |
| 12 | User-reported blockers | Observation log (§8) | Structured capture | Severity triage | Product owner* | Zero P0/P1 open at close |

Technical acceptance (1–10) is separate from business success (11–12); both must pass. Owners marked * require naming before pilot start.
