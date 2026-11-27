# Product Completeness and Scope Review

Classification: VERIFIED | IMPLEMENTED WITH LIMITATIONS | DECISION REQUIRED

## Method

Inspected `frontend/src/App.tsx:55-119` (~30 routes), `layout.tsx:141-169` (24 unique nav dests), all `pages/*.tsx`, e2e (~66 specs). No routes added/removed in-batch.

## Findings

- VERIFIED — No dead-end pages: detail components (`Odontogram`, `MobileLinkCard`, `*Body`) are imported sub-views, not orphan routes. All 24 nav dests map to real `App.tsx` routes; hiding is role-gated only (server remains authority).
- VERIFIED — No placeholders: `TODO|FIXME|lorem|coming soon` hits are input `placeholder=` attributes + CSS only. Unimplemented areas are honestly labeled (`Landing StateBadge live|partial|planned`; Studio `CASE ASSET vs SAMPLE vs LOCAL`; FAQ disclaims CAD/GLB/portal/annotations gaps; `Ops` backup `unverified`; notification prefs explicitly NOT present).
- VERIFIED — No fake success: mutations reflect service results; errors keyed by stable `code`; empty states use em-dash/explicit copy.
- LIMITATION (docs accuracy, not code): batch text "seven theme options / six accent options" is FALSE — actual `theme.tsx`/`display.tsx`: 3 themes (`light|dark|system`) + 3 accents (`blue|teal|violet`), plus font-scale/density/timezone options. Product copy must state 3+3. No code change needed.
- LIMITATION: AI has no UI surface (backend only; marketing copy correctly calls analytics/assistant "concept previews"). Notifications have no UI (correctly absent, not hidden). Integrations have no provider UI beyond import/file seams. Subscription has no plans UI (manual admin only). These must not be marketed as launched capabilities.
- Terminology: consistent (`Case`, `Task`, `Clinic`, `Asset vN`, `Inspection Pass/Fail`, `Shipment`, `Invoice`); `Branch` (internal site) vs `Clinic` (customer) kept distinct in UI copy per domain.
- Routes: `*` → `/gate` (no 404 dead-ends inside app); API/Health paths never swallowed by SPA fallback (verified in `Program.cs`).
