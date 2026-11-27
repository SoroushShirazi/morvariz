# Windows Demo Scripts (Batch108)

All under `scripts/demo/`, PowerShell 5.1-compatible (no `-Form`, no `pwsh`-only syntax; BOM-less writes; `-b -I` sqlcmd discipline).

| Script | Purpose | Safety |
|---|---|---|
| `setup-demo-db.ps1` | create-if-missing Demo DB + EF migrations | never drops/alters; idempotent |
| `start-demo.ps1` | boot API `:5399` + web `:5390` on Demo DB, health-gate, record PIDs | hardcodes Demo DB; port-conflict refusal; pre-boot migration check |
| `stop-demo.ps1` | stop ONLY recorded PIDs after command-line re-verification | refuses foreign PIDs |
| `status-demo.ps1` | read-only: PIDs, sockets, DB identity, health, LAN URL | changes nothing |
| `seed-demo-data.ps1` | idempotent API-driven synthetic seed + early credential persistence | loopback-only; stable keys; check-before-create; real validation |
| `reset-demo-data.ps1` | transactional wipe of exactly the Demo org | refuses other DBs; legalName check; `DEMO` confirm; rollback on error |
| `start-mobile-preview.ps1` | second web on `:5391` @ 0.0.0.0 + LAN URL + local QR | requires Demo API up; owns only its web PID |
| `start-demo-tunnel.ps1` | fail-fast Quick Tunnel (cloudflared) | opens nothing unless all preconditions hold |
| `validate-demo-environment.ps1` | see below | read-only gates |

`validate-demo-environment.ps1` runs the full gate chain without starting anything: worktree-root check → sqlcmd present → Demo DB exists + migrations ≥1 + demo org present → ports free/owned → API+web healthy → credentials file present → prints GO/NO-GO per check (exit 1 on any NO-GO).
