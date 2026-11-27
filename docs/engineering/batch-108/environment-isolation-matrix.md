# Environment Isolation Matrix (Batch108)

| Environment | Database | API port | Web port | Writes allowed | Demo seed | Risk |
|---|---|---|---|---|---|---|
| Dev | DentalLabOs_Dev | — | 5173 (foreign worktree) | NEVER (read-only) | never | foreign process — never touch |
| Test | DentalLabOs_Test | 5199 | 5190 | harness only | never | shared with other worktrees |
| Test_E2E | DentalLabOs_Test_E2E | 5299 | 5290 | e2e fixtures only | never | isolated per design |
| **Demo** | **DentalLabOs_Demo** | **5399** | **5390/5391** | **demo scripts only** | **yes** | **owned by this batch (PIDs recorded)** |
| Production | (absent) | — | — | NEVER | never | no prod exists locally |

Enforcement mechanisms:
- `start-demo.ps1` hardcodes the Demo connection string (no parameter), refuses occupied ports, verifies migration count pre-boot, records its own PIDs.
- `stop-demo.ps1` stops ONLY PIDs from its PID file AND re-verifies command lines.
- `seed-demo-data.ps1` accepts loopback `-ApiUrl` only, rejects non-Demo seed tags, writes credentials outside the repo.
- `reset-demo-data.ps1` refuses any `-Database` ≠ `DentalLabOs_Demo`, verifies the org legalName, runs in one transaction, previews counts.
- Tenant isolation inside Demo: `Organization.OrgId` authority on every query (verified live — see demo-e2e-test-report.md: foreign org → 403, anon → 401).
