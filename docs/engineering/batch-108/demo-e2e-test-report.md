# Demo E2E Test Report (Batch108)

Working directory for all commands: `frontend/`. Stack: Demo `:5399/:5390` unless noted.

## New/adjusted coverage
- `demo evidence` (temp spec, since removed): owner dashboard shows real counts, seeded cases list, FA mobile tech login — **3/3** on Demo stack. Screenshots kept in `evidence/`.
- Isolation probes (temp script, since removed; zero-pollution — no records created): owner-token vs foreign org → **403**; tech (Technician) own-org cases → **200**; tech members list → **200** (granted `users.read`); anonymous → **401**. All four as designed.
- Seed idempotency: run1 `created=47+`, run2 `created=0 reused=48` — **pass**.
- Reset: full wipe + reseed cycle executed twice during development (incl. diagnosing the silent-success sqlcmd bug) — **pass**; Demo org re-seeded cleanly after.

## Regression (unchanged product behavior)
- Mocked full suite **102/102** (Batch107 close).
- Real Test stack (`:5199/:5190`): app-shell + nav-scope + command-search **18 passed / 8 pre-existing skips**; dashboard trio **28/28**; batch106 scan-role **2/2**.
- Backend suite NOT re-run in Batch108: 559 green per Batch106 checkpoint; re-running integration tests would `ResetAsync` the shared Test DB used by other worktrees. Re-run ownership belongs to a backend batch with a disposable DB.

## Not run (honest)
Physical-device tests, public-tunnel reachability (no cloudflared), PWA install prompt capture — owner steps with procedures in OWNER-DEMO-GUIDE.md.
