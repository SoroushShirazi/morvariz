# Demo Authentication & Guest Access (Batch108)

No parallel login system. Real flow only: register → dev-inbox confirm → login (JWT access + HttpOnly refresh rotation) → org-scoped session.

## Demo accounts (passwords: generated, in `$env:TEMP/demo-credentials.json` ONLY)
- `demo.owner@demo.lab` (user `demo-owner`) — org creator = Lab Owner powers (owner bypass, audited).
- `demo.tech@demo.lab` (user `demo-tech`) — Technician role (see permission matrix).

## Guest permissions
Can: sign in, browse permitted modules, create/edit synthetic records allowed by their role (cases, tasks, notes, comments, inspections, receipts, shipments, invoices per role), experience real validation (422s) and authz (403s).
Cannot: reach Dev/Production (different DBs, unreachable ports), other tenants (403 blind), platform-admin (`platform.admin` grants nothing — verified in code), secrets/env, external service config, user management beyond invite (owner only).

## Credential safety
- 16-char random `Dm!`-prefixed passwords, generated per seed, printed once, stored outside version control. Never in source, never in logs (seed prints emails only).
- Rotation: re-run reset + seed (new passwords), or owner changes via Account page. Disablement: suspend membership (owner) or reset wipes all.
- Rate limiting (120/min auth windows) stays ON in Demo — brute force is throttled; the owner guide explains guest lockout recovery (wait + retry).
