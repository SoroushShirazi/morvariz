# AI Case Intake Assistant

Status: implemented and verified. The intake assistant is a review layer over the
existing draft → submitted → accepted Case lifecycle. It does **not** create a
second case domain, and it does **not** use a language model or OCR.

## Engine and extraction truth

| Question | Answer |
|---|---|
| Is an external/local LLM used? | **No.** No provider, credentials, model or network call. |
| Is OCR implemented? | **No.** PDFs and images are stored and explicitly marked unprocessed. |
| Which files are text-extracted? | `text/plain` / `.txt` only, via the existing authorized asset pipeline. |
| What is parsed? | Explicit `key: value` lines for patient reference, priority, due date and notes. Unknown keys and tooth/restoration text remain **unmapped evidence**. |
| Are values applied automatically? | **No.** A reviewer confirms, corrects, rejects or marks unknown; only verified/corrected header values and explicit line edits are applied. |
| Is the original preserved? | Yes. The original asset is untouched, source text is retained, candidate original values are retained, and applying corrections writes an immutable case revision containing the previous header/lines. |

## Why the existing Case is the submission

The portal already provides a multi-step draft wizard, draft autosave, file
uploads, submit and duplicate warnings. That Draft/Submitted Case **is** the
incoming submission. A second “intake entity” would duplicate the case,
prescription, line, clinic and asset domain.

The new layer persists only what the case lifecycle cannot represent:

1. `cases.CaseIntakeReviews` — review state per CaseId.
2. `cases.CaseIntakeDocuments` — per-asset processing status/method/extracted text (bounded).
3. `cases.CaseIntakeCandidates` — extracted candidate values with source asset, source line, original value, normalized value, review status and reviewer.
4. `cases.CaseIntakeClarifications` — precise clinic questions, responses and resolution.

All four are additive, tenant-scoped by `OrgId`, and carry `RowVersion`.
No case, line, clinic, asset or prescription table is duplicated.

## Lifecycle

| Existing case status | Intake meaning |
|---|---|
| `Draft` | Clinic is still preparing the submission (existing wizard). |
| `Submitted` | Intake review is allowed; analysis/candidates/clarification happen here. |
| `Accepted` | Authorized reviewer accepted the intake through the existing workflow. |
| `Rejected` | Authorized reviewer rejected with a reason; the clinic can revise/resubmit. |

Review status is separate and presentational: `New`, `NeedsReview`,
`Clarification`, `Ready`, `Accepted`, `Rejected`. It never replaces the Case
status and never marks clinical approval.

## Analysis pipeline (deterministic)

`POST /orgs/{orgId}/intake/{caseId}/analyze`

1. Requires `cases.update`, `assets.read`; case must be `Submitted`.
2. Loads case header and attached assets through existing services.
3. Registers each asset in `CaseIntakeDocuments`:
   - `text/plain` → `TextExtracted`, method `text/plain-lines-v1`, first 40k chars.
   - text beyond 40k chars or 200 lines → `PartiallyExtracted` (reported as a
     warning, never silently treated as complete).
   - read failure (`IOException`/access) → `Failed`; the rest of the intake
     continues.
   - PDF → `Stored`, method `none` (no OCR claim).
   - other → `Unsupported`.
4. Parses lines (`key: value`/`key=value`, max 200 lines):
   - `patient_ref`/`patient` → `patientRef`
   - `priority` → `Normal`/`Rush` only
   - `due_date`/`due` → strict `yyyy-MM-dd` only
   - `notes`/`instructions` → `notes` (≤2000)
   - everything else → `Unmapped` candidate with the exact source line.
5. Candidate status is `Match` (same as case), `Proposed` (different), `Conflict`
   (two documents disagree), or `Unmapped`.
6. Re-analysis is bounded and idempotent; reviewed candidates are never
   overwritten or duplicated. `reprocess=true` replaces only unreviewed
   candidates for a reprocessed asset, while `Corrected`/`Verified`/rejected
   decisions remain authoritative.
7. Audit: `case.intake-analyzed` with counts only.

The queue “Received” time uses the case `SubmittedAtUtc` (falling back to
`CreatedAtUtc`) so draft age is not presented as receipt time.

No tooth/restoration is inferred from a document. Case lines are already
validated as FDI at creation (`ToothNumbering.IsValidFdi`); document tooth text
stays unmapped until a human edits the line explicitly.

## Validation findings

Findings are derived on every read (not approvals, not persisted scores):

- `patient-ref-missing`, `lines-missing` (Error)
- `due-date-missing`, `no-documents`, `document-unprocessed`,
  `document-partially-processed`, `candidate-unmapped`, `duplicate-candidate`
  (Info/Warning)
- `candidate-conflict`, `candidate-unreviewed`, `clarification-open` (NeedsReview/Error)
- `review-ready` (Info)

`NeedsReview` findings are removed from the panel after the case is accepted or
rejected; historical candidates and clarifications remain visible.

## Human review and application

`POST /intake/{caseId}/candidates/{candidateId}/review` with
`confirm | correct | reject | unknown`:

- Persists reviewer, timestamp, note and status.
- Confirming/correcting one value automatically rejects competing candidates for
  the same field (recorded as “Superseded by the reviewer's selected value.”).
- Unmapped evidence has no target case field; it can only be rejected or marked
  unknown, never confirmed as a case value.
- Original/source values are never deleted. A human correction updates only
  `ProposedValue`; `OriginalValue` (the case/structured value) and
  `NormalizedValue` (the deterministic extraction) remain intact, so extracted,
  normalized and human-corrected states stay distinguishable.

`POST /intake/{caseId}/apply`:

- Supports both candidate decisions and direct header editing (`patientRef`,
  `priority`, `dueDate`, `notes`), a `clearDueDate` flag, and an optional
  correction `reason` stored in the revision and audit.
- A direct header value supersedes unreviewed candidates for that field
  (`Rejected`) or confirms an identical one (`Verified`), so the review state
  cannot contradict the final case value.
- Uses the latest verified/corrected `patientRef`, `priority`, `dueDate`, `notes`
  candidates only when no direct header value was supplied, plus the
  reviewer-edited line table (or the existing lines).
- Calls `CaseService.CorrectSubmittedIntakeAsync`, which:
  - allows only `Submitted` cases and requires `cases.update`;
  - validates header/lines with the existing domain rules;
  - writes an immutable `CaseRevision` containing the **previous and new
    header/lines**;
  - preserves existing `CaseLine` IDs when a line is unchanged, so comments,
    design pins and downstream references are not orphaned by a header-only
    correction;
  - **does not write a revision when nothing actually changed**, so repeated
    apply clicks are idempotent;
  - keeps the case `Submitted` (no silent acceptance);
  - emits `case.intake-corrected` and an audit event.
- Acceptance is blocked server-side and in the workspace while document
  conflicts or open/answered clarifications remain.

`POST /intake/{caseId}/accept` calls the existing `CaseService.AcceptAsync`
(`orders.approve`). It does not start production. `POST /reject` requires a
reason and calls the existing `RejectAsync`.

## Clinic clarification

- Laboratory: `POST /intake/{caseId}/clarify` stores a precise question and
  field keys; review status becomes `Clarification`.
- Clinic: `GET /portal/cases/{caseId}/intake` returns only clarifications for the
  authenticated, clinic-scoped membership. Internal candidates/findings are not
  exposed.
- Clinic: `POST /portal/cases/{caseId}/intake/clarifications/{id}/respond`
  records the response, status `Answered`.
- Laboratory: `POST /intake/{caseId}/clarifications/{id}/resolve` closes only an
  answered clarification; acceptance is blocked until every clarification is
  resolved.

No external notification channel is implemented. The portal case detail shows
the clarification section; in-app notifications are not generated in this slice.

## Duplicate analysis

Possible duplicates are read from existing open cases with the same clinic and
patient reference (`ListOpenByClinicPatientAsync`), excluding the current case.
They are displayed with a link and never merged. Exact idempotency applies to
asset uploads/case submission through the existing pipeline; case acceptance is
not repeated because the Case already exists.

## API summary

| Route | Permission | Purpose |
|---|---|---|
| `GET /orgs/{orgId}/intake` | `cases.read` | Submitted queue with review/file/candidate/conflict counts |
| `GET /orgs/{orgId}/intake/{caseId}` | `cases.read` | Review projection (case, lines, assets, docs, candidates, findings, clarifications, duplicates, permissions) |
| `POST .../analyze` | `cases.update` | Register assets and run deterministic text extraction |
| `POST .../candidates/{id}/review` | `cases.update` | Human decision on a candidate |
| `POST .../apply` | `cases.update` | Apply verified header values and line edits through a revision |
| `POST .../clarify` | `cases.update` | Ask a precise clinic question |
| `POST .../clarifications/{id}/resolve` | `cases.update` | Close an answered clarification |
| `POST .../accept` | `orders.approve` | Existing case acceptance |
| `POST .../reject` | `orders.approve` | Existing case rejection with reason |
| `GET /portal/cases/{id}/intake` | `portal.read` + clinic scope | Clinic-safe clarification view |
| `POST /portal/cases/{id}/intake/clarifications/{id}/respond` | `portal.read` + clinic scope | Clinic response |

## Security and privacy

- Backend org checks on every store query and service; cross-tenant case IDs are
  blind 404s.
- Portal routes force `PortalClinicId == Case.ClinicId`; cross-clinic IDs are
  blind 404s.
- Files are read only through `DigitalAssetService` (org + case asset link +
  `assets.download`); no storage paths are exposed.
- No external AI transmission; no prompt-injection surface through a model.
  Extracted text is only pattern-parsed and rendered as text.
- Audited actions: analyze, candidate review, apply, clarification requested,
  clarification answered, clarification resolved, accept, reject. Metadata only;
  no source text or patient data in log details.
- Review/accept/reject permissions are enforced server-side; the UI disables
  controls but is not the authority.
- Case corrections preserve the original revision and never accept automatically.

## UI

- `/org/:orgId/intake` — queue (search, status filter, submitted-time, review/
  file/candidate/conflict/clarification counts, pagination).
- `/org/:orgId/intake/:caseId` — three-region workspace at wide screens:
  documents/duplicates; editable case header + submitted lines + candidates +
  findings; review actions, clarification, evidence notes. At 1280 it is a
  two-column layout with the inspector below; mobile is a single column.
  Header edits and line edits are applied only through the explicit correction
  revision; the editor shows when nothing is pending.
- Accept/reject controls are permission-aware (`canAccept`), and accept is
  disabled with an explanation while conflicts or clarifications are unresolved.
- Candidate, clarification, severity, field and duplicate statuses are localized
  in all four languages. Technical values (patient reference, tooth, shade,
  material, quantity, date) are rendered LTR inside RTL layouts; free-text
  evidence uses `dir="auto"`.
- `/portal/order` — existing clinic wizard (unchanged) creates the submitted Case
  and uploads documents.
- `/portal/cases/:caseId` — clarification requests and responses for the clinic.
- Navigation: **Dental cases → Intake** (`cases.read`).
- All labels/copy exist in `fa`, `en`, `ar`, `de`; RTL verified.

## Tests and evidence

- `tests/DentalLab.IntegrationTests/CaseIntakeTests.cs` — 14 tests: text
  extraction/conflict, confirm/apply/revision preservation with unchanged line
  IDs, clinic-scoped clarification, unprocessed PDF honesty, cross-tenant/
  permission denial, duplicate/idempotency, acceptance/approval, rejection
  reason, ambiguous/unsupported values (no guessing), no-op apply/clear due date,
  direct-header supersession, reviewed-candidate reprocess, unmapped-evidence
  restriction, and partial extraction reporting.
- `frontend/e2e/mp22-evidence.spec.ts` — real clinic portal wizard with two text
  files, lab queue/detail, extraction, conflict confirmation, apply, direct
  header correction with reason, precise clarification, clinic response, resolve,
  acceptance, resulting case, mobile, laboratory Persian RTL and clinic Persian
  RTL.
- Screenshots: `docs/evidence/intake/` (18 images).
- Migration: `M97_CaseIntake` (additive, four tables in `cases` schema).

## Known limitations

- No LLM, OCR or PDF text extraction. PDFs/images are retained but explicitly
  unprocessed; only `text/plain` key/value lines are parsed.
- No automatic extraction of tooth/restoration lines from documents; reviewers
  edit the submitted structured lines explicitly.
- No external clinic notification (email/SMS/WhatsApp/push). The portal case
  detail is the clinic-facing channel.
- Clarification supports text only; the clinic can attach files through the
  existing portal file upload, but they are not tied to a specific clarification.
- No organization-configurable intake rules/forms in this slice; shared domain
  rules are used.
- Analysis is synchronous and bounded (200 lines/40k chars) rather than a
  background job; no OCR outbox worker is introduced.
- Duplicate detection uses existing open-case clinic + patient reference; it is
  conservative and never merges.
- The intake “conversion” is acceptance of the already-submitted Case; no second
  Case is created by design.
