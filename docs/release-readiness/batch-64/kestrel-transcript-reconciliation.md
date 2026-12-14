# Kestrel Transcript Reconciliation (Batch58 401 — Classification on Original Evidence)

## Inspected originals (no new execution on retained artifacts)
- `docs/operations/batch-58/application-recovery-smoke-test.md` (14 lines — the entire transcript: env list, 5 numbered results, assessment; no request/response bodies, no token shapes, no login-response record).
- `p1-01-closure-assessment.md` (criterion 8: smoke PARTIAL; boot/login/in-process green; standalone authed 401 unexplained).
- `witness-record.md` (operator: automated session, no witness; smoke PARTIAL; self-inflicted restore-DB wipe + re-restore noted).
- `scratch-fixture.md` (bd58owner: single owner membership, confirmed email, Active; 1 org / 1 case / 1 task).
- `test-evidence.md` (smoke PARTIAL; Dev/Test verified by counts only).
- Searched all 19 batch-58 files for `requiresSelection|selection|memberless|Bearer`: NO record of a selection flow, token shape, or the exact 401 request beyond `GET /api/v1/orgs/{id}` + `401 authentication.failed` (Production AND Development, curl-traced header, offline HMAC re-verified, issuer/audience/lifetime match, membership Active/TokenVersion 0).

## Current-source authority (file unmodified in working tree → same as Batch58 era)
`AuthService.LoginAsync` (`src/DentalLab.Application/Identity/AuthService.cs:48-52`): "if organizationId given (**or exactly one active membership**) issue tokens; else return the membership list with RequiresSelection." bd58owner held exactly one active membership → the documented flow issues membership-bound tokens, NOT a selection response. A bound token on an org read must not 401-challenge under the documented pipeline (`ProblemAuthResultHandler`: Challenged→401 only when NO authenticated identity; `Program.cs:261-263` order Auth→Membership→AuthZ).

## Classification: UNEXPECTED FAILURE CONFIRMED (historical observation, root layer undetermined)
The recorded facts (login 200 with tokens issued + single Active membership + 401 `authentication.failed` on an org read) are INCONSISTENT with the documented authentication flow — Batch63's memberless-token mechanism does NOT apply to this account shape, so it cannot exonerate the instance. This is not a resolution: the transcript is summary-level (no token-shape, selection-response, or JwtBearer logs), so the failing layer (validation vs middleware vs policy mapping) is undetermined and P1-01 witness closure is untouched.
Required follow-up (future batch, no retained-artifact contact): fresh scratch pair + Kestrel with JwtBearer event logging + assertions on login-response shape (`RequiresSelection` true/false) and token claim presence; acceptance = bound-token 200 with logs, or a layer-identified 401 with event output. Scratch rerun was refused in Batch63/64 (writes to retained evidence); transcript re-read is complete — nothing further can be extracted from the existing docs.
