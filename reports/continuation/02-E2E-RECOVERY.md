# 02 — E2E Recovery

## Baseline (isolated `DentalLabOs_Test_E2E`, API :5299 pid 14624, WEB :5290)
- auth + landing: **37/37 PASS** (memberless flow fixed via content-root rule).
- cases + studio: **31/34** — studio 11/11 PASS; 3 deterministic FAILS (re-ran in isolation, same 3 — not flaky):
  1. `cases.spec.ts:377` intake validation: wizard blocks at step 2 on local invalid-tooth (tooth 99) so the Submit
     button the test clicks never renders; test expects local pass + server reject (alert).
  2. `cases.spec.ts:814` filters compose: timeout on Clinic `selectOption` (no options rendered for the seeded clinics).
  3. `cases.spec.ts:1025` task management: timeout on "Manage task" disclosure for the created task row.
- New smokes: studio-home 1/1, tooth-map 1/1 (after data-tooth + aria-pressed fixes + heading-regex fix).

## Root causes (test-side drift vs uncommitted Cases redesign)
Failures are deterministic DOM/locator mismatches against the redesigned Cases workspace (`Cases.tsx` dirty-tree state:
wizard gating, filter option loading, task disclosure pattern), NOT stack/auth/data faults (same seed/login helpers pass
in 37+2 greens on the same stack/DB). No product contract proof either way yet — each needs DOM-vs-test comparison
(steps/items below) before deciding test-fix vs product-fix.

## Required per-test work (NOT done — recorded, not claimed)
1. Capture the failing DOM (`--reporter=html` + trace) at step 2 with tooth 99: if local validation intentionally blocks
   submit (better UX), update test to assert the inline error + non-navigating Continue (documented behavior change);
   if submit must stay reachable, fix wizard gating. Preserve intent (invalid tooth must never create a case).
2. Dump Clinic filter options state post-seed: if options load async, add state-wait (not fixed sleep); if seed clinics
   aren't listed (scope/refresh bug), fix product listing.
3. Expand the created task row in trace: if disclosure label/flow changed, update locator to the semantic control;
   if Manage never appears (permission/render bug), fix product.
Rules: no skips/exclusions, no assertion weakening, no fixed sleeps, no product changes to satisfy wrong tests.
Add negative/empty/error/permission coverage where the fix touches behavior.

## Acceptance (open)
Full required suite green with zero `pageerror` on the isolated stack + guard evidence `verified isolated database`.
Currently: NOT MET (31/34 + 2 smokes). 03–10 have no E2E (unmounted — see 03 report). No suite suppressed; no mock-as-proof.
