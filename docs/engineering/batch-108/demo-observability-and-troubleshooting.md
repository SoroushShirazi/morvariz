# Demo Observability & Troubleshooting (Batch108)

## status-demo.ps1 (read-only)
Prints: PID-file contents (or "none"), listening sockets for `:5399/:5390` with owning PIDs, Demo DB migration count + demo-org count, `/api/v1/info` + `/` health, current LAN URL. Exit nonzero on nothing — it reports, never fixes.

## Logs
API: Serilog console + file sinks (`$env:TEMP/opencode/demo-stack-api-*.log`); web: vite logs alongside. Correlation IDs flow in problem+json (`correlationId`/`traceId` on every seed error during development — how the 11 seed failures were diagnosed).

## Common failures → fixes
| Symptom | Cause | Fix |
|---|---|---|
| `start-demo` refuses (no migrations) | Demo DB missing/unmigrated | `setup-demo-db.ps1` |
| Port in use | stale stack or foreign occupant | stop own stack by PID file; never kill foreign PIDs |
| Seed 409 user + unknown password | partial run before cred persistence | reset + re-seed (now writes creds early) |
| Dashboard full-page error | API down (proxy 503) | start API; page Retry re-fires (graceful by design) |
| Phone can't open LAN URL | different Wi-Fi / firewall / DHCP IP change | same Wi-Fi, allow TCP port private, re-run script for IP |
| Guest login throttled (429) | rate limit tripped | wait out the window, retry (by design) |
| Tunnel script aborts | no cloudflared | install it; nothing was opened |

## Redaction
Logs may contain emails/org names (demo-synthetic) but never passwords (seed prints emails only; problem+json carries no secrets).
