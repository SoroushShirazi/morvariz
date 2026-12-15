# 03 — P0-3: `e2e/cases.spec.ts` selector defects

## Scope

Three confirmed selector/logic defects in the case E2E suite, plus one
row-counting defect. Product code was **not** changed to make tests pass:
every edit is inside `frontend/e2e/cases.spec.ts`.

## Defects and fixes

| # | Defect | Why it failed | Fix (file:line) |
|---|---|---|---|
| 1 | Validation assert used `.first()` on the alert region | `div[role="alert"]` (form-level) and `ul[role="alert"]` (field list) are **different** elements; `.first()` matched whichever rendered first and then asserted visibility of the other | `div[role="alert"]` and `ul[role="alert"]` asserted explicitly — `cases.spec.ts:425-426` |
| 2 | Clinic picked by index/value before the async `<option>` list existed | `/cases` clinics load inside the collapsed `#case-more-filters` disclosure; `selectOption` ran before options arrived | wait for the option list, then `selectOption({ label: caseB.clinicName })` — `cases.spec.ts:880`, `:913` (`makeCase` now returns `clinicName`) |
| 3 | Task disclosure clicked by ambiguous `summary` | The page renders more than one `<summary>`; the click could land on an unrelated disclosure | scoped by `hasText: 'Assignment and options'` — `cases.spec.ts:1088` |
| 4 | Row visibility counted `tbody tr` on a hidden table (and on the mobile card list) | A single locator cannot span the responsive `<table>`/`<ul>` pair; counting all rows counted hidden nodes | `visibleRows = list.locator('table:visible, ul:visible')` then `tbody tr, li` — `cases.spec.ts:866` (same pattern as `:52`, `:306`, `:634`) |

## Evidence

Stack: isolated API `http://127.0.0.1:5499` + WEB `http://127.0.0.1:5490`,
database `DentalLabOs_Test_E2E_phase2`, verified by the fail-closed guard:

```text
[e2e-db-guard] OK — isolated database verified for http://127.0.0.1:5499/api/v1
  E2E_DB_NAME : DentalLabOs_Test_E2E_phase2 (matches ^DentalLabOs_Test_E2E(_|$), case-insensitive)
  observed DB : DentalLabOs_Test_E2E_phase2 — sys.dm_exec_sessions.host_process_id = 21172 on "localhost"
```

Command (single project, single worker, `channel: 'chrome'`):

```powershell
cd frontend
$env:E2E_DB_NAME='DentalLabOs_Test_E2E_phase2'; $env:E2E_API_URL='http://127.0.0.1:5499/api/v1'; $env:E2E_WEB_URL='http://127.0.0.1:5490'
npx playwright test e2e/cases.spec.ts --project=desktop-1280 --reporter=list
```

Result (full file):

```text
Running 23 tests using 1 worker
  ok  1 ... ok 23
  23 passed (3.3m)
```

Targeted verification of the three changed selectors (before the full run):

```text
npx playwright test e2e/cases.spec.ts --project=desktop-1280 -g "case intake validation surfaces problem errors|cases filters compose, persist in the URL, reset, and sort|task management hides cancel behind a disclosure"
  2 passed (30.6s)        # third title no longer exists after the disclosure rename
```

Isolated run of the one test that failed during the first full run:

```text
npx playwright test e2e/cases.spec.ts --project=desktop-1280 -g "empty states name the situation and the next step"
  1 passed (11.6s)
```

## One flake observed, then green

First full run on the isolated stack: **22 passed / 1 failed** in 4.7m.
The failure was `empty states name the situation and the next step`:
`page.waitForURL` inside `helpers.ts:337` (`loginUI`) hit the 60s test budget
while the form was still disabled in its `Loading…` state.

What the evidence rules out:

* **No rate limiting**: `http.response.status_code: 429` count in the API log for the
  whole run = **0**; `rate-limited|RateLimited|TooManyRequests` = **0**.
  The limiter is `QueueLimit = 0` (`RateLimiting.cs:163`), so an exceeded window
  rejects immediately instead of hanging.
* **No product hang**: the client aborts every request at 30s
  (`client.ts:211,225`) and maps it to the localized `timeout` problem.
* **No server error**: API error log empty; `/health/ready` 200 throughout.
* **Not order-dependent**: the same test passed in isolation (11.6s) and passed as
  test #3 of the clean full re-run (7.9s).

Status: **FLAKY (observed once, not reproducible)**. It is *not* counted as a pass
for that attempt, and the clean full-file run above is the run of record.

## Status

`e2e/cases.spec.ts` on `desktop-1280`: **23/23 passed** (3.3m) against the isolated
stack — PASSED with the caveat recorded above.
