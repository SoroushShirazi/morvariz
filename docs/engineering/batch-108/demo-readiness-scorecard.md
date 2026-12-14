# Demo Readiness Scorecard (Batch108)

Truthful roll-up (see module-demo-readiness-matrix.md for per-module evidence).

| Claim | Verdict | Evidence |
|---|---|---|
| Demo runs independently | YES | `:5399/:5390` on `DentalLabOs_Demo`, own PIDs |
| Uses neither Dev nor Production | YES | hardcoded Demo connection; Dev untouched (no writes this batch) |
| DB identity verified | YES | 55 migrations, M89 head, org-scoped counts |
| Tenant isolated | YES | live 403/401 matrix + existing isolation suites |
| Synthetic, connected data | YES | 8-state case spread + relations census |
| Guest auth + least privilege | YES | 2 accounts, Technician role, live 200/403 matrix |
| Dashboard shows real data | YES | screenshot + 28/28 specs |
| Home error investigated | YES | environment artifact, degradation by design |
| Major routes open | YES | 39/39 nav, evidence screenshots |
| Real Studio entry with asset | YES | attached STL + revision request on DEMO-1004 |
| Permitted writes persist | YES | seed via API; guest ops are the same endpoints |
| Reset works safely | YES | transactional org-scoped wipe, verified twice |
| Phone via LAN | PARTIAL | binding+proxy proven via LAN IP; physical phone = owner step |
| Local QR | PARTIAL | local generation wired; npx offline fallback to URL (observed) |
| Remote sharing | BLOCKED | no cloudflared; fail-fast script + docs ready |
| No fake integrations | YES | F-class items render real disconnected states |
| Scripts work | YES | start/stop/status/seed/reset/validate/preview all exercised |
| No DB port public | YES | tunnel targets web only; SQL loopback-only |

Inflated percentages: none claimed. SaaS/production readiness: NOT claimed (dev-server serving, single-machine, no backups/HA).
