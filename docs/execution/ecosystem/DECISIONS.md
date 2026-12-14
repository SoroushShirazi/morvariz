# Ecosystem Decisions (extends root DECISIONS.md)

- 2026-11-15 · Patient identity: NEW `patient.*` bounded context on the SAME identity tables and SAME database. No parallel auth, no patient DB, no `PortalShell` branches — verified that Customer==clinic and `PatientRef` is opaque.
- 2026-11-15 · Notifications/messaging: extend outbox + collaboration core; real providers stay behind the existing sender interfaces and ship sandbox-gated until configured.
- 2026-11-15 · Scheduling: production scheduler is NOT an appointment book; patient booking is a new bounded context reusing time primitives, not a fork.
- 2026-11-15 · AI: single provider registry for all experiences; per-experience entry points with scoped retrieval + audit; no cross-patient context, ever.
- 2026-11-15 · PWA/i18n: one manifest, one service worker, one dictionary system (`patientStrings.ts` to be added like other domains).
- 2026-11-15 · Docs discipline: `docs/execution/ecosystem/*` holds the unified plan; root `docs/execution/*` remains the execution log. No parallel schedules; this file + MASTER_SCHEDULE.md cross-link instead of duplicating.
