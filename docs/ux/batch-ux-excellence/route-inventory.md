# Route Inventory (from App.tsx)

Public (unauthenticated): `/` Landing · `/login` · `/register` · `/forgot-password` · `/reset-password` · `/confirm-email` · `/gate` (session router) · `/invitations/accept` (token) · `/portal/*` (session-gated shell: index cases, `order`, `cases/:caseId`).
Org workspace `/org/:orgId` (session-gated `AppShell`): index Home · members · account · clinics · clinics/:clinicId · catalog · catalog/:itemId · cases · cases/:caseId · queue · production · shipments · procurement · finance · reports · desk · release · imports · ops · price-lists · inventory · equipment · roles · invitations · branches · audit · studio (lazy three.js chunk).
Org creation: `/orgs/new` (memberless token only, server-enforced).
Fallback: `*` → `/gate`. No dead routes. No route exists only visually — every `to=` target maps to a `<Route>` (verified against App.tsx). Portal has no org switcher by design (server-side clinic scope). Deep links used in-app: case rows → `cases/:id(#task-N)`, drill-downs carry filter params (Reports → filtered lists, Intelligence warnings → filtered queues, audit export).
