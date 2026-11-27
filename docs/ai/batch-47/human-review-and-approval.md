# Human Review and Approval

Classification: IMPLEMENTED | PROPOSED (UI)

## Principle

Assistance, not authority. Every consequential change requires an explicit authorized user action through the normal command path. The assistant changes nothing.

## Per use case (IMPLEMENTED backend)

- workload-summary: "Suggested next administrative actions (require your explicit action…)"; warning "Verify counts in the underlying lists before acting".
- case-explanation: "Pending actions must be confirmed in the case workspace; this explanation changes nothing."
- discussion-summary: "This assistant never approves a design; resolve threads with an explicit review action."
- qc-workflow-explain: "Quality decisions require an explicit inspection action… this explanation decides nothing." Requires `quality.read`; recording still requires `quality.inspect` via `ProductionService.RecordInspectionAsync` (fail needs reason, append-only).
- failures: "Recovery requires an explicit operator action… the assistant retries nothing."
- automation-advice: `CanActivate=false` always; "No rule was created, activated, or executed." Activation path does not exist; future path must invoke existing simulation/approval gates.

## UI requirements (PROPOSED — no frontend changes in this batch)

When integrated: Generate summary → Explain status → Summarize discussion → Suggest next steps → Draft response → Review supporting evidence → Accept/Reject. Accept/Reject MUST call the existing endpoint (same authZ/validation/concurrency); drafts are editable text, never auto-submitted. AI content visually distinguished from verified data; loading/unavailable/retry states; source list; uncertainty; feedback control; explicit human acceptance. Preserve EN/FA/AR/DE, RTL/LTR, 7 themes, 6 accents, reduced-motion, and i18n validation (all new strings in all 4 languages).
