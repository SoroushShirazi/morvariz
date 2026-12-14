# AI Data Protection

Classification: VERIFIED | IMPLEMENTED | DECISION REQUIRED

## Data inventory (VERIFIED from Domain)

- `Case.PatientRef` (opaque 1–100 chars; header: no diagnosis/national-ID fields in case contract). Treat as pseudonymous PHI.
- `Case.Notes` (2000), `CaseLine{Tooth,Shade,Material}`, `Task{Title,Notes,StatusNote}`, `QualityInspection{Reason}`, `CaseNote/TaskComment/RevisionRequest.Body` — operational/clinical-technical, low-medium sensitivity.
- Contact PII: `Clinic/Dentist{Email,Phone,Address}`, `Supplier{ContactName,Email,Phone,Address}`, `Invitation{Email}`, app-user email in Identity store. Never selected by AI code.
- `DigitalAsset` bytes: never opened by AI; only `FileName/Version` metadata summarized.
- `Finance` (lab A/R), `Inventory` costs, `Equipment` — not selected by implemented use cases.
- No `Patient/Diagnosis/G-code/MachineJob` tables exist; nothing to protect beyond not inventing them.

## Classification

- Public: none in AI context.
- Internal: counts, statuses, versions, verdicts, queue depths, truncated failure classes.
- Confidential: `PatientRef` presence, notes/review text (truncated, in-org only).
- Restricted: contact PII, credentials/secrets, full asset bytes, financials — NEVER in AI context.

## Default policy (IMPLEMENTED)

- `AiRedaction.DescribePatientRef`: presence + length class, never raw value, even in-org.
- `AiRedaction.ToPlainText`: strip `<>`, collapse whitespace, truncate (default 500).
- `AiRedaction.Truncate`: all audit details ≤500; answers ≤4000; sources ≤20.
- No full prompts/responses in logs or audit (`AuditAsync` writes metadata only; `OutboxAuditWriter` redacts password/token/secret/key=).
- Local provider keeps all context in-process; nothing leaves the trust boundary.

## Minimization per use case (IMPLEMENTED)

- workload-summary: totals + depths only.
- case-explanation: one case + linked metadata; no asset bytes; no contacts.
- discussion-summary: truncated bodies (200 chars per thread in answer), full text stays in collaboration screen.
- qc-workflow-explain: verdict counts + missing-field list; no criteria invention.
- failures: `Kind/Ref/truncated Message/At` + classification; no SQL/stack/connection strings.

## Open decisions

- DECISION REQUIRED — Any external provider use needs explicit authorization + approved data-handling policy + DPA + residency before sending even minimized Confidential data. No anonymization claimed (no transformation + re-identification assessment performed).
