# Environment Matrix (Status-Labelled; Nothing Invented)

Legend: VERIFIED (observed in-batch) | PROPOSED (designed, not built) | NOT CONFIGURED | EXTERNAL DECISION | BLOCKED.

| Aspect | Development | Automated Test | Scratch / Verification | Staging (proposed) | Production (future) |
|---|---|---|---|---|---|
| Purpose | Local dev + manual verification | Deterministic suites | Drills, probes, rehearsals | Deployment rehearsal (synthetic) | Real customers (NOT authorized) |
| Hosting status | VERIFIED (localhost) | VERIFIED (in-process host) | VERIFIED (Batch 58 runs) | PROPOSED (unprovisioned) | NOT CONFIGURED |
| App config | appsettings.json (dev defaults) + user-secrets | In-memory test config + env override | Env-injected per run | PROPOSED (env-only, per §C runbook) | NOT CONFIGURED |
| Database identity/access | `DentalLabOs_Dev`, read-only (VERIFIED: inventory/`COUNT` only) | `DentalLabOs_Test`, harness-migrated, Respawn reset (VERIFIED) | `DentalLabOs_BD58_*` (VERIFIED created/used) | PROPOSED (new isolated name; EXTERNAL host) | BLOCKED (no authorization, no infra) |
| Data classification | Dev residue (NOT customer evidence) | Synthetic fixtures | Synthetic only (VERIFIED) | Synthetic only (rule) | BLOCKED |
| Secrets strategy | User-secrets/dev (fail-fast observed) | Test-only constants in code (VERIFIED) | Scratch-only env values (VERIFIED, no real secrets exist) | PROPOSED (per-install RNG + ACL, Install.ps1 pattern) | EXTERNAL DECISION |
| Authentication | Full stack (verified paths) | Full stack via TestServer (366 green incl. auth) | Same code paths (in-process reads green) | PROPOSED (same code; Kestrel standalone quirk remains OPEN follow-up) | BLOCKED |
| Logging | Console + rolling file | Test output capture | Scoped TEMP logs (retained) | PROPOSED (explicit CWD + tail) | EXTERNAL DECISION (no APM) |
| Health checks | `/health/*` (VERIFIED live) | N/A (in-process) | VERIFIED via Kestrel loopback | PROPOSED (poll gates in runbook) | NOT CONFIGURED |
| Background workers | In-process, always on | Real workers, Test DB | Real workers, scratch DB (VERIFIED: outbox/job rows observed) | PROPOSED (same in-process model) | NOT CONFIGURED |
| File storage | `filestore/` (dev) / temp (tests) | Temp per-run (VERIFIED) | Scoped TEMP dirs + robocopy-verified restore (VERIFIED) | PROPOSED (new absolute root) | NOT CONFIGURED |
| Backup expectations | None (read-only) | None (Respawn) | Manual script + SHA record (VERIFIED) | PROPOSED (pre-migration backup mandatory) | EXTERNAL DECISION (scheduler/RPO/RTO) |
| Deployment method | `dotnet run` / test host | N/A | Manual per-run commands | PROPOSED (Publish+Install+Verify pattern) | BLOCKED |
| Allowed operations | Read-only probes | Harness-scoped writes | Scratch-scoped writes + verified restores | Synthetic-only rehearsal (when provisioned) | NONE (no authorization) |
| Forbidden operations | Writes, migrations, destructive SQL, prod data | Out-of-harness DBs, real data | Dev/Test/prod touch, real data, silent overwrites | Same + any production contact | EVERYTHING (until authorized) |
| Current limitations | No staging parity | Not a deployment target | Single-asset scope; no scheduler | Unprovisioned host; Kestrel smoke anomaly open | Unprovisioned; P1-01 open |
| Approval required | — | — (harness self-contained) | Approved cleanup pending (retain) | Host + Kestrel smoke resolution | Full commercial/legal/security stack |

No value above was invented: every VERIFIED cell cites an executed observation; every PROPOSED cell names its design doc; BLOCKED cells name the missing authorization.
