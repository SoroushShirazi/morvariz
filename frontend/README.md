# Morvariz Frontend (M04 UI slice)

Vite + React 19 + TypeScript + Tailwind v4. Persian-first RTL (`<html lang="fa" dir="rtl">`,
English toggle). No UI framework beyond Tailwind; no chart/mock libraries.

## Run
```powershell
cd frontend
npm install
npm run dev        # http://127.0.0.1:5173, proxies /api + /health to the .NET API (:5199)
```

The dev server binds explicit IPv4 loopback (`vite.config.ts`: `host 127.0.0.1`,
`strictPort`) so `localhost`-to-`::1` resolution quirks cannot break page loads or
proxying; a taken port fails loudly instead of silently shifting. Production serving
is unaffected.

Production API base: same-origin `/api/v1` by default; override at build time with `VITE_API_URL`.
No localhost URL is baked into shipped code (dev proxy lives in `vite.config.ts` only).
Loopback note: if `localhost` resolves to a dead `::1` on your host, run dev with
`npx vite --host 127.0.0.1` (verified working) — production serving is unaffected.

## What is wired (all against real endpoints)
- Register / login (incl. multi-membership org picker + memberless first-org flow) / logout.
- New organization (memberless token) → re-login → org workspace.
- Members: roster, invite, suspend (reason dialog), reactivate (confirm dialog).
- Roles: list/create/delete. Branches: list/create/deactivate. Invitations: pending/revoke/accept.
- Audit: scoped reads with action filter + pagination.
- Every screen: loading/empty/error states; server problems show code + correlation id;
  mutations refresh their lists; 401 clears the session and routes to login.

## Gates
`npm run build` = `tsc --noEmit && vite build` (zero-error gate). Vitest + eslint arrive with the
next UI slice (recorded, not claimed).
