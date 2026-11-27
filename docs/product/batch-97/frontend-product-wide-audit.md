# Frontend Product-Wide Audit (Batch97 — source + executed)

- 50+ pages, all routed from `App.tsx` under `/org/:orgId`, all in nav `dests` with permission gating; server remains authority (nav only hides).
- Controls: 0 empty `onClick`, 0 TODO/FIXME in pages; every page imports `useApi`/`api` except Landing (marketing) and Odontogram (prop-driven component) — no UI-only business page.
- States: 49/51 pages use ErrorBox; `Page`+`Skeleton`/`Empty` triple is the norm (CaseDetail/Assets exemplars); 2 numeric `placeholder="0.00"` (input masks, acceptable).
- Navigation: breadcrumbs fixed (Batch84–96 keys + quality-center mapping); command palette adds partners/docs/courses record groups; deep-link chart route added; browser back/forward native (no hijack); keyboard: palette has full arrow/Enter operation, drawer focus-restore (Phase 70).
- Executed: mocked full suite 97/97; real dental-chart 2/2, saas 2/2, batch97 4/4, portal 8/8, billing 2/2 — no dead control observed on exercised paths. Unexecuted paths are marked traced, not complete.
