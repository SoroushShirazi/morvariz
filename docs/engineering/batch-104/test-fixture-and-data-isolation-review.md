# Test Fixture & Data Isolation Review (Batch104)

Respawn per-test reset (Test, 20 schemas; history table untouched); TestScope tenant pinning; workers:1 (browser) + sequential collection (backend); run-tagged synthetics; seedOrg per spec (no shared fixtures); dev-inbox tokens (local gitignored); no global wipe; no shared-Test full runs; no foreign worktree interference (PID-verified). Ownership provable per record (org/user IDs in-test); cleanup = namespace + disposable DBs, never deletes of others' data. No fixture owns production/dev data (never connected).
