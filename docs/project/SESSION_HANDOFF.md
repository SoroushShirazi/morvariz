# Morvariz — Session Handoff (continue here)

## 510-phase mission (Word سند, UNCOMMITTED by owner order — do not commit/push)
- Ledger: `docs/execution/` (MASTER_EXECUTION_PLAN, PHASE_STATUS 510 phases,
  DECISIONS, TEST_EVIDENCE, BLOCKERS). Source doc read fully via UTF-8 XML
  extraction + transliteration (50 groups × 10 aspects + 10 cross-cutting).
- VERIFIED this session: G36 delivery (M18 + 9 endpoints + UI + 6+6 tests),
  G05/G01 exceptions+attention, G27 procurement (M19 + 13 endpoints + UI + 4+4),
  G23 statements + CSV, G26 lot traceability (M20 + opKey fix), G15 quality
  stats, G40 feedback (M21 + unhappy-customers detector).
- Gates: backend 26+4+176=206/206 · E2E 192/192 ×2 viewports · tsc clean ·
  i18n 686×4 PASS · build 0/0. Dev+Test DB at M21.
- NEXT: G10 note attachments/decisions, G24 cash projection, G38 clinic rollup,
  G44 import center, G48 backup drill — then re-gate. Push/commit BLOCKED until
  owner orders (working tree holds all session work).

## M25b–M25h master mission (2026-10-21, COMMITTED — was "UNCOMMITTED" above)
- 7 local commits: `2efa5cc` dialogs/queue-links · `21c44ef` product+release docs ·
  `cd8e0d5` ops-loading · `f76c2dc` resend-honesty · `c1d3e0d` audit-pager/currency ·
  `dfc2e5f` PWA · `a632cff` Windows installer support. Working tree clean.
- Suites: backend 189/189 (build 0/0) · full E2E 170/170 both viewports ·
  i18n PASS (614×4) · pwa.spec 8/8 vs preview.
- Push still BLOCKED — no git remote, no URL provided. Next owner action only.
- Next work: Track B (dispatch/POD, purchasing, portal, reports), backup/restore
  drill, admin-verified service round-trip on a clean VM.

## Last verified state (2026-10-21, end of M24 + git workflow mission)
- Branch `master`, HEAD `93a7e75` after **8 local commits** (was `d6f52dc`, zero commits).
  Working tree **clean** (0 changed paths). No secrets (scanned before staging).
- Commits: `e1cc886` studio · `7da9225` landing · `4ed44dc` finance · `479fee0`
  inventory · `d1eddaf` i18n-errors · `1fcfcba` shared · `c0a119a` core · `93a7e75` docs.
- Suites at commit time: backend **189/189** · E2E **156/156** · tsc/build clean ·
  i18n PASS (610 keys ×4) · roadmap VALID · Test+Dev DB at **M17**.
- **Push: BLOCKED — no git remote exists and no URL was provided.** Owner chose
  "authorized, URL pasted" but pasted no URL; per policy no remote was invented.
  To push later: `git remote add origin <url>` → `git ls-remote` → `git push -u
  origin master` (plain push only), then record SHAs + GitLab UI verification here.

## What was done (M24, this session)
Premium landing redesign: midnight identity tokens, dark-glass sticky header with
scroll state, asymmetric hero with procedural 3D incisor (`src/landing/`,
lazy 7.5 kB chunk, idle spin + parallax, off-screen pause, reduced-motion static
frame, WebGL fallback), staged entrance, credibility strip (cases/invoices live,
inventory partial, portal planned), inventory FAQ9, `DESIGN-SYSTEM.md` updated.
Fixed en route: reduced-mode effect-cleanup leak (double canvas), E2E locator
ambiguities from intentional UI additions. landing.spec 30/30.

## What was NOT done
- No GitLab remote exists → **push blocked, awaiting repo URL from owner**.
- No commits made yet (proposed groups below; all green, ready to stage).
- Deferred product work: SHIP-1, PORTAL-1, RPT-1, AI provider, Angle/Surface-Path
  tools, procurement, credit/refund/tax, CI/Docker, backup drills.

## Tests and evidence
- `dotnet test DentalLab.slnx --no-build` → 26 + 4 + 159.
- `npx playwright test` (frontend, both servers live) → 156/156, zero pageerrors.
- `node scripts/check-i18n.mjs` → PASS. `node scripts/validate-roadmap.mjs` → VALID.
- Hero inspected via screenshots (`hero-review*.png` removed after review;
  `landing-1440-full.png` etc. regenerate on each landing run).

## Proposed commit groups (all reviewed, secret-scanned, green)
1. `feat(studio): workbench completion` — StudioService rename, Studio.tsx,
   ModelViewport, studio.spec, M10 tests, strings.
2. `feat(landing): premium redesign with 3D hero` — Landing.tsx, index.css,
   `src/landing/`, strings, landing.spec, DESIGN-SYSTEM.md.
3. `feat(finance): invoicing and payments (FIN-1)` — Domain/Application/
   Infrastructure/Api Finance + M16 + FinanceTests + finance.spec + CaseDetail.
4. `feat(inventory): ledger and reservations (INV-1)` — Inventory stack + M17 +
   InventoryTests + inventory.spec + Inventory.tsx.
5. `feat(i18n): localized error system` — ApiLocales, ProblemFactory, errors.ts,
   ErrorBox, audits, related specs.
6. `feat(core): cases/production/files/chart/preflight/ops slices` — M06–M17
   remainder + their specs.
7. `docs(project): status, roadmap, decisions, guide, changelog, handoff` — this set.
8. `chore(db): migrations M13–M17` — or fold 1:1 into 3/4/6 (preferred: keep with
   their slice; migration files travel with the feature commit).

## Exact next step
1. Get the GitLab repo URL from the owner (question asked in-session; no remote
   may be invented).
2. `git remote add origin <url>` → verify with `git ls-remote`.
3. Stage group by group (`git add -p`-style review), commit with the messages
   above (conventional, slice-scoped, no fake-done claims).
4. `git push -u origin master` (plain push only; on auth/permission failure record
   the error and stop — never force-push).
5. Verify in GitLab UI that commits/branches landed; record SHAs here.

## Watch out for
- Stop the API before `dotnet build` (Windows DLL lock).
- Never `reset --hard` / `clean -fd` / `push --force` on this tree.
- `appsettings.Development.json`, `dev-inbox/`, `filestore/`, `frontend/dist/`,
  `test-results/`, `screenshots/` are gitignored — keep them out.
- Servers die on environment restart — restart API (:5199, Test DB) + Vite (:5173).
- Line-ending warnings (LF→CRLF) are pre-existing repo state, not damage.
