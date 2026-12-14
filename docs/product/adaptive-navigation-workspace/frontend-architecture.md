# Frontend Architecture (MP02)

New module: `components/navMeta.ts` — `NavLabelKey` (moved from layout.tsx, single source), `LANDING_OPTIONS`, `landingPath`, `readLanding`, `RecentEntry` + `readRecents/recordRecent/clearRecents`, `destPath`. Consumers: layout (recording + `activeKey`), gate (validated redirect), Account (permission-filtered options + org list + switch), Home (continue strip). State: local component state + user-scoped localStorage only; no new context, no store library, no extra re-render loops (one post-record tick; StrictMode-safe idempotent writes).
