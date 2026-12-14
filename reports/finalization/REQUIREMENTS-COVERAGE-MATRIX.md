# Requirements Coverage Matrix (honest, no invented totals)

Method: each row = discovered requirement with Frontend/Backend/DB/API/Integration/Test/Overall + evidence or gap.
Totals below count VERIFIED only; PARTIAL/UI-ONLY/NOT-VERIFIED are listed, never folded in.

## First-10 roadmap
| # | Requirement | Overall | Evidence / gap |
|---|---|---|---|
| 01 | Command Center | PARTIAL | Routed+smoke (studio-home 1/1); orphan nav; no aggregate endpoint (by decision) |
| 02 | Tooth Selection | PARTIAL | 2D map+panel+spec 1/1; 3D model-level only; no Studio mount |
| 03 | Exploded View | NOT VERIFIED (unit logic pass) | 32 unit; never mounted; no route/spec |
| 04 | Clipping | NOT VERIFIED (unit logic pass) | 24 unit; visual-only; no mount/spec |
| 05 | Mesh Modes | NOT VERIFIED (unit logic pass) | 39 unit; no mount/spec |
| 06 | Multi-Layer | NOT VERIFIED (unit logic pass) | 24 unit; browser-local; no ICP; no mount/spec |
| 07 | Measurements | NOT VERIFIED (unit logic pass) | 28 unit; reuse asserted; no mount/spec |
| 08 | Surface Analysis | NOT VERIFIED (unit logic pass) | 37 unit; unsupported kept unsupported; no mount/spec |
| 09 | Transform/Align | NOT VERIFIED (unit logic pass) | 35 unit; Kabsch manual only; no mount/spec |
| 10 | Multi-Viewport | NOT VERIFIED (unit logic pass) | 55 unit; no multi-pane run; no spec |

## Core product (sampled — full matrix in module docs; statuses this phase)
- Auth/session/orgs/roles/branches: PARTIAL (flows green; H1/H3 open).
- Cases (intake→complete) + chart/preflight: PARTIAL (3 stale selectors; suite 31/34).
- Files/assets + PortalVisible: VERIFIED base (gaps: buffering/retention/AV).
- Studio 3D base: VERIFIED base (11/11 studio E2E).
- Production/QC/finance/inventory/shipments/portal/notifications: NOT RE-RUN (base intact per code; see backend register).
- Analytics/reports: PARTIAL (H2 fixed; H3 open).
- PWA install: NOT VERIFIED (decision C; device proof pending).
- Security: PARTIAL (H2 fixed; H1/H3 + mediums open).
- Perf: NOT VERIFIED with numbers (conditions documented; measurements pending).

## Coverage percentages (VERIFIED only; numerator/denominator/weighting shown)
1. Feature implementation (first-10 as shippable product capabilities): 0/10 VERIFIED (01–02 PARTIAL, 03–10 NOT VERIFIED).
   Weight: equal per item; PARTIAL counts 0.
2. Backend implementation (analyzed findings closed): ~2/14 VERIFIED (H2 + SW fix are cross-cutting; Paged/M135-7/limiters/H1/H3/buffering/mapping/paging/fan-outs/branch/validators/history/pollers open).
3. Frontend implementation (analyzed findings closed): ~2/12 VERIFIED (SW fix + 2 specs green; nav/titles/abort/boundary/fan-out/three-dedupe/parity-review open).
4. End-to-end workflow coverage (A–E integrated): 0/5 VERIFIED (all blocked on 03–10 mounting).
5. Automated test coverage: unit 418/418 PASS (but covers logic incl. unmounted modules); backend suites NOT re-run (0%);
   E2E 39/42 on run subset (37+1+1 pass; 3 fail) — full gate NOT green.
6. First-10 roadmap completion: 0% VERIFIED (same rule as 1).
7. PWA readiness: 0% VERIFIED (C with fix applied; device/Lighthouse/MIME proofs pending).
8. Security verification: PARTIAL (no criticals; 1/3 HIGH fixed; 2/3 HIGH + mediums open).
9. Overall requirements: NOT COMPUTABLE as a single % — numerator needs a closed requirement book the repo does not have;
   reporting per-dimension above instead of one misleading number.

Excluded: mock e2e (explicitly non-evidence); historical baselines (stale vs dirty tree). Unverified items are listed, never counted.
