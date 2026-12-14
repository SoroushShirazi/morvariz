# Batch86 — Device Connectivity (evidence-only states)

Registered ≠ connected. The only device state the system reports:

- `Enabled`/`Disabled` — an explicit human toggle (history preserved).
- `LastSuccessAtUtc` / `LastFailureAtUtc` / `LastError` — stamped
  ONLY by executed jobs (test, export, validation).
- "Never exchanged" — the honest default; displayed, never hidden.

There is no socket, poll, telemetry, uptime percentage, or
"Running" machine state anywhere: a successful transfer is recorded
as a transfer, never as manufacturing completion; a manual status is
labeled manual. Offline devices degrade to their last recorded
evidence; nothing blocks the rest of the application. Optional
`EquipmentId` links a connector to a real equipment record
(same-org validated) without merging the registries.
