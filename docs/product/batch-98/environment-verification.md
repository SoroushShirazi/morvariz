# Environment Verification (Batch98 — live checks 2026-11-05)

- Development (loopback): CONFIGURED (launchSettings) but not started this batch; never a pilot target.
- Test (`DentalLabOs_Test`): PROVISIONED + REACHABLE (`:5199` earlier stacks; integration suite target). Isolated synthetic-only.
- Staging: NOT CONFIGURED / NOT PROVISIONED / UNREACHABLE — no evidence anywhere (no config, no DNS, no pipeline). UNAVAILABLE.
- Production: NO EVIDENCE — treated as absent. READ-ONLY by rule; never contacted.
- Dedicated Pilot: DOES NOT EXIST — no infra, no URL (no fake URL created).
- Isolated E2E (`DentalLabOs_Test_E2E`, `:5299` pid-verified 18200, vite `:5290` pid-verified 18948, both this worktree): PROVISIONED + REACHABLE + ISOLATED. Live proof: `/api/v1/info` → `1.0.0+bacb410…Development`; `/health/live` → 200 Healthy. DB target `DentalLabOs_Test_E2E` (from stack launcher, Test_E2E only). Filestore: per-launch isolated root (dev default under `bin/Debug/net10.0/filestore`), never shared with Dev.
- Separation: Test creds cannot reach Prod (no Prod connection exists); dev config loopback-only; jobs/webhooks point at the launch DB only; logs carry correlation IDs, secrets redacted (Batch95 evidence).
