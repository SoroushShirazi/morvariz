# 00 — Phase 2 Baseline

Recorded before the first source modification of the remediation mission.

## Repository identity

| Item | Value |
|---|---|
| Active branch | `main` |
| HEAD | `ca9edab` (`chore: reinitialize repository from local workspace snapshot`) |
| Working tree before edits | clean (`git status --short` empty) |
| Remote | `origin https://github.com/SoroushShirazi/morvariz.git` (in sync with `origin/main`) |
| Tags | none |
| Product version | `1.1.5` (`frontend/package.json`, assembly informational version) |

`af05433` (cited by earlier finalization reports) does not exist in this
squashed history. The checked-out files are the source of truth; no branch,
remote, reset, stash, commit or push operation was performed.

## Environment verified

* .NET SDK: `10.0.402` (solution builds `net10.0`).
* SQL Server 2019 local; isolated databases present:
  `DentalLabOs_Dev`, `DentalLabOs_Test`, `DentalLabOs_Test_E2E`.
* Backend build before edits: **0 errors**, 222 pre-existing analyzer warnings.
* Existing foreign stacks were found on :5199/:5173 (installed `DentalLab.Api.exe`
  from `AppData\Local\Programs\DentalLabOS`) and :5299/:5290 (a **different
  repository**, `Dental Lab Management`). They were not touched.
* The mission's isolated stack was started on **API :5499 / WEB :5490** against
  `DentalLabOs_Test_E2E`, verified by `scripts/e2e-db-guard.mjs`
  (`sys.dm_exec_sessions.host_process_id` observation), never by name alone.

## Defects scheduled (from the 20-agent audit)

| ID | Defect | Status entering Phase 2 |
|---|---|---|
| P0-1 | H1 `retention.manage` dead; three governance writes on `users.manage` | OPEN |
| P0-2 | H3 report create/delete/execute/share on `reports.view`; no `reports.manage` | OPEN |
| P0-3 | Three stale Cases E2E selectors | OPEN |
| P0-4 | Full E2E not re-run on current tree | BLOCKED in audit; stack rebuilt here |
| P1-1 | Paged metadata (envelope echo, missing total, missing max) | OPEN |
| P1-2 | Upload/Expensive limiter gaps | OPEN |
| P1-3 | Storage outage masked as 404; unbounded mesh copies | OPEN |
| P1-4 | `useApi` ignores caller signal; generic 409 UX | OPEN |
| P1-5 | `StudioErrorBoundary` silent, no retry | OPEN |
| P1-6 | `/studio-home` orphan route, duplicate H1 | OPEN |
| P1-7 | `appName` missing in en/de; hardcoded literals; no encoding gate | OPEN |
| P1-8 | 9-request OverviewCards fan-out; 2 MB entry chunk | OPEN |
| P1-9 | `pwa.spec.ts` asserts obsolete `dentallab-os-v` SW string | OPEN |

## Guardrails in force

* No commit, no push, no branch switch, no reset/clean/stash.
* Migrations applied only to isolated `DentalLabOs_Test*`; M138 is data-only and
  idempotent.
* Single E2E stack owned by the coordinator; product files are not edited while
  a suite runs.
* Studio core (verified 11/11) is not refactored; three.js resolution untouched.
* Owner-dependent features (OAuth, SMTP, ExternalIdentity, cancel-case,
  trial/grace) remain OWNER DECISION REQUIRED — no invented implementation.
