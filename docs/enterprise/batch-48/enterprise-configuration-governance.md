# Enterprise Configuration Governance

Classification: VERIFIED | PROPOSED | UNSUPPORTED

## What exists (VERIFIED)

Per-org: `TimeZone`, branches (`Name/IsActive`), per-row catalog/pricing/clinic overrides. Per-clinic free-text `Preferences`. Case `WorkflowVersion` snapshot (immunity, not configurability). Everything else operators might call "configuration" is instance data (checklist items per task, notes, roles) — not templates.

## What does not exist (UNSUPPORTED — do not invent)

No `OrgSetting/WorkflowDef/TaskType/Department/QcTemplate/NotificationPref/IntegrationSetting/Entitlement` tables. No per-org QC-checklist library, task-type catalog, department roster, workflow settings, notification preferences, integration settings, equipment policies, or entitlement config. No inherited defaults, no versioning, no change-history for settings (nothing to version).

## Governance rules if configuration is ever added (PROPOSED)

- Org-specific rows carry `OrgId` + query filter; reads/writes behind explicit perms; inherited defaults resolved server-side and recorded with the version used.
- Historical meaning immutable: snapshots (`AcceptedSnapshotJson`, `WorkflowVersion`) already prove the pattern — never rewrite history when config changes.
- Never invent clinical/financial/manufacturing/quality parameters; each needs domain + safety review.
- No generic key-value settings engine without evidence (untyped stores defeat validation + audit).
