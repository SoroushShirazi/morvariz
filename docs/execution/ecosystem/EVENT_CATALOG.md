# Event Catalog — Verified Infrastructure + Named Events

## Verified transport (2026-11-15)

- `dentalab.outbox.dispatched` counter observed live; `OutboxRelay.DispatchDueBatch`,
  `AutomationSchedulerService`, `JobRunner` present in the API host.
- Audit log writes on auth/case/copilot actions with correlation IDs.
- Automation engine consumes `event.action` values (`case.created`, `case.accepted`,
  `quality.ncr.created`, `document.uploaded`, schedules) — deterministic, versioned.

## Verified event/action vocabulary (from source, non-exhaustive)

`auth.login`, `auth.otp.requested`, `user.registered`, `organization.created`,
`case.created`, `case.submitted`, `case.accepted`, `case.rejected`, `case.revised`,
`case.intake-corrected`, `case.completed`, `case.cancelled`, `ai.copilot-asked`,
plus automation `event.action` values above.

## PROPOSED patient-ecosystem events (NOT yet implemented — names reserved here)

`PatientRegistered`, `PatientEmailVerified`, `PatientClinicConnectionRequested`,
`PatientClinicConnected`, `AppointmentRequested`, `AppointmentConfirmed`,
`TreatmentPlanPublished`, `ConsentRequested`, `ConsentCompleted`,
`PatientDocumentPublished`, `InvoiceIssued`, `PaymentConfirmed`,
`FollowUpRequired`, `LaboratoryProductionStarted`, `CADDesignCompleted`,
`QualityControlCompleted`, `DentalCaseDispatched`, `DentalCaseDelivered`,
`TreatmentCompleted`, `PatientMessageReceived`.

## Event rules (from the execution directive, adopted)

Validated, authorized, traceable, idempotent handlers, safe retry, duplicate-proof,
observable; NO sensitive clinical payloads (references + scope only); every new
event needs producer/consumer, schema version, and an integration test that fires
it end-to-end.
