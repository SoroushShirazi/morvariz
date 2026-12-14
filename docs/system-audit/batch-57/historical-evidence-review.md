# Historical Evidence Review (Batches 20–56 Revalidated)

Classification: VERIFIED | IMPLEMENTED | IMPLEMENTED WITH LIMITATIONS | PARTIALLY IMPLEMENTED | DESIGN ONLY | HISTORICAL EVIDENCE | UNSUPPORTED | DECISION REQUIRED

Revalidation method: Batch 57 read-only workstream audits (service inventory with file:line ctors, domain/filter grep, endpoint tables, test-suite runs) + targeted self-verification of contested claims. Prior reports treated as leads, not proof.

| Batches | Area | Batch 57 verdict |
|---|---|---|
| 20 | Collaboration, annotations, configurable QC | IMPLEMENTED WITH LIMITATIONS — notes/threads/revision requests suite-green; no annotation overlay entity (closest: CaseNote/TaskComment/RevisionRequest); no QC template catalog (per-task instances only) |
| 21–29 | Digital Studio, units, comparison, deviation | VERIFIED — server points only (`MaxCoordinate`, finite checks, server-recomputed `DistanceModelUnits`, explicit `ScaleIsMillimetres`); no server mesh parsing; three.js client-side |
| 30 | Asset reliability | VERIFIED — allowlist + streaming cap + sniff-before-commit + tenant keys + version chain (spoof/traversal/cross-org tests green) |
| 31–33 | Outbox, notifications, retention, governance design | IMPLEMENTED WITH LIMITATIONS — outbox/relay/audit green; notifications DO NOT EXIST; retention: no purge jobs (decision open) |
| 34–35 | Analytics, lifecycle, transition history | VERIFIED — counted-facts read models, org-scoped, capped; no invented history |
| 36 | Service inventory, method corrections | VERIFIED — 38 services inventoried with ctors; transition ownership single-owner each; no API/Domain enforcement duplication |
| 37–38 | Suspension, workflow integrity | VERIFIED + 1 FIX (Batch 57): 15 services had guards; Batch 52 added 5; Batch 57 found `CaseService.AddNoteAsync` unguarded → fixed + regression test (4/4 Stabilization suite). Full 366/366 green |
| 39 | Performance/scalability | MEASURED (lab only) — no production baselines exist in-repo; suite timings flat |
| 40 | Production hardening, recovery | IMPLEMENTED WITH LIMITATIONS — headers/cookies/validation green; backup drill UNWITNESSED (P1-01 stands); no OTLP exporter |
| 41 | External integrations | UNSUPPORTED (correctly absent) — M41 is portal scope; zero webhooks/providers/credentials; seams fail-closed |
| 42–43 | Pilot, feedback, stabilization | PILOT NOT AUTHORIZED (no users/feedback); stabilization: 2 suspension fixes with before/after tests |
| 44 | Advanced lab operations | No engine beyond existing services (correctly absent) |
| 45 | Commercial/subscription | UNSUPPORTED (correctly absent) — strings only, Finance is lab A/R |
| 46 | Automation | UNSUPPORTED (correctly absent) — advisor `CanActivate=false` |
| 47 | AI assistance | IMPLEMENTED WITH LIMITATIONS — 6 routes, local-only, validated, audited; no external provider, no UI surface |
| 48 | Enterprise/multi-org | VERIFIED — filters (53 incl. TaskComment fix), blind 404s, no shared caches; `DentistPortalScope` intentionally unfiltered (mechanical proof: middleware loads it BEFORE `BeginScope`, so a filter would break all portal auth) |
| 49 | Security/privacy | VERIFIED — 9-test security selection green; no P0/P1; CSP/HSTS deferred by design; no AV scanner (gated) |
| 50 | Release readiness | VERIFIED — 3+3 appearance (batch text overclaim corrected; UI strings claim-free), reproducible builds verified |
| 51 | Controlled pilot | PILOT NOT AUTHORIZED — package only, no real evidence |
| 52 | Remediation | VERIFIED — suspension guards in 5 services + 3 regression tests (now 4/4 with Batch 57 addition) |
| 53 | Commercial operations | Docs + guides delivered; zero code changes (nothing met the bar) |
| 54 | Scale-up | MEASURED (lab) — 5-org fixture (42/65/43ms), 365-test in-batch run; no production claims |
| 55–56 | Product evolution | No speculative builds; empty selections with verification (correct outcomes, stands) |

Delegated subagent claims REJECTED after self-verification: "Odontogram/MobileLinkCard unrouted" (false — imported components in CaseDetail/Home). All other subagent file:line evidence accepted as HISTORICAL EVIDENCE for this batch.
