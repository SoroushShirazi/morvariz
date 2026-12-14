# Form Usability Audit

Labels/help/grouping: `Field` labels everywhere; hints only where needed (`portalUploadHint`, `receiverNameHint`, mapping explainer); related inputs grouped in grids; required marked via `required` + server validation; inline `ErrorBox` adjacent to forms (never raw stacks).
Preserved input after recoverable errors: form state lives in component state (survives failed submits); PortalOrder draft persistence extended this batch (save-on-navigate) so Back/Continue no longer discards server-saved progress (refresh-before-first-save remains a documented limitation — backend requires ≥1 valid line to create a draft).
No premature validation: errors appear after submit/server response, not on mount. Messages name the problem (`t.*` validation keys + server `detail`), not "something went wrong" (generic fallback exists only for truly unexpected codes via problem+json `title`).
Keyboard/focus: tab order natural; Password visibility toggle labeled; validation summary regions use `role=status/alert`. No double submit: buttons disable on `busy`; idempotency keys server-side (payments, reservations, imports).
Deferred (need strings/design/verification): per-row wizard validation messages, mapping dropdown, override-date conflict explainer, resend affordance on expired confirm links, time-zone selector on org creation.
