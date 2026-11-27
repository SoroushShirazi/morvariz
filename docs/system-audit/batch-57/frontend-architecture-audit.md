# Frontend Architecture Audit

Classification: VERIFIED (coherent, no dead routes; one subagent claim corrected)

35 page files → 12 top-level + 3 portal + 27 org-nested routes in `App.tsx` (lazy Studio three.js route only); `Odontogram`/`MobileLinkCard` are used components (CaseDetail:12,675; Home:30,793) — the "unrouted" workstream claim was verified FALSE and is corrected here. 4 shared components (`useApi`, `ui`, `layout`, `AuthFrame`); no `hooks/`/`contexts/` dirs (colocated hooks); 4 providers (Auth, Lang, Theme, DisplayPrefs — `gate.tsx` is guards-only). Data fetching via `useApi` + `useMutation`; forms with validators; errors `code`-keyed; no `dangerouslySetInnerHTML` (grep zero). No duplicate components/routes, no unused deps flagged by build (`tsc` clean, vite build OK per Batch 50), no global-state abuse (per-account prefs via JWT-sub-suffixed localStorage keys), no broken links (all nav dests are real routes). No restructuring (stability > style).
