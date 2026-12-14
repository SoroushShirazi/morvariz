# MASTER BATCH-108 REPORT — Complete Demo Environment & Zero-Hosting Mobile Preview

## Repository
- Start HEAD `bacb410` (detached), ~445 dirty entries — end HEAD identical, no commits, no destructive ops, no file deletions of user content. Foreign `:5173` (calm-wolf) untouched throughout.
- Actual active work: ~7h (audit → env/scripts → seed/ взно → evidence → docs).
- Batch107 closed first: JSX repair from the interrupted session, tablet trigger, 102/102 mocked, 18+8 real shell specs, 28/28 dashboard, 2/2 batch106, 14 batch-107 evidence PNGs, 18/18 batch-107 docs.

## Environment
- Demo profile: `DentalLabOs_Demo` (55 migrations, M89 head), API `:5399` (PID 7512→22496 across restarts, verified proud-wolf), Web `:5390` (PID 6284→17284), mobile preview `:5391` (ephemeral, stopped after verification). No domain, no hosting, no purchase.
- Demo tenant: `Demo Dental Lab` (`3e49f5d0-...`), 2 accounts (owner + Technician role with 9 catalog permissions).

## Demo data (live census)
8 cases (Draft→Completed incl. revised), 2 tech-assigned tasks + comment, 1 note, 1 case revision, 1 revision request, 1 QC inspection, 1 handover shipment (TRK-DEMO-1), 1 issued invoice, 3 clinics, 6 catalog items, 2 inventory items + receipt balance, 1 real STL asset (CC BY-SA 2.1 JP, `upper-arch`) + link. Seed idempotent (`created=0` on re-run); reset transactional and verified.

## Functional readiness
Per-route matrix in module-demo-readiness-matrix.md (A/B/C/F honest; no fake integrations, no hardcoded metrics, no mock success). Dashboard error from the old screenshot classified: dead-API environment artifact; degradation path verified by design + 28/28 specs.

## Mobile / sharing
- LAN: `http://192.168.100.100:5391` — page 200 + same-origin API 200 via LAN IP (phone path proven; physical phone = owner step).
- QR: local generation wired (`qrcode-terminal`), offline fallback observed and documented.
- Tunnel: BLOCKED (no cloudflared) — fail-fast script + architecture + security review ready.
- PWA: manifest/sw/theme present and assessed (no data caching; push not wired).

## Tests (frontend/, Demo :5399/:5390)
- Demo evidence spec 3/3; isolation probes 403/200/200/401; seed idempotency pass; reset→reseed pass; `validate-demo-environment.ps1` 7/7 GO.
- Regressions: mocked 102/102; real shell 18+8 skips; dashboard 28/28; batch106 2/2. Backend suite not re-run (shared-DB reset risk; last green cited).
- Exit codes: all green; 2 failed-then-fixed items (dashboard invite locator — pre-existing, fixed with row scope; seed DTO shapes — fixed, documented).

## Remaining blockers
cloudflared install; physical-device pass; firewall rule; QR camera decode; no portal guest account; dev-server serving posture. Full list + owner procedures in remaining-demo-blockers.md and OWNER-DEMO-GUIDE.md.

## Evidence
`docs/engineering/batch-108/evidence/`: `demo-en-dashboard.png` (real counts), `demo-en-cases.png` (7 open + filters), `demo-fa-tech-mobile.png` (scoped FA mobile). Batch107 evidence untouched. No secrets in any evidence (credentials only in `$env:TEMP`, outside repo).
