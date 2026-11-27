# Demo Seed & Reset Safety (Batch108)

## Seed (`scripts/demo/seed-demo-data.ps1`)
- Guards: loopback `-ApiUrl` only (regex-refuses anything else); `-SeedTag` must not suggest dev/test/prod; every write is a real API call with real validation (422s fail loudly — 11 such failures were fixed during development, never bypassed).
- Idempotency: check-by-stable-key before every create; lifecycle steps run only from expected prior states; PUT-based convergence for roles; opKey on receipt. Proven: run1 `created=47+`, run2 `created=0 reused=48`.
- Encoding lesson: `Invoke-WebRequest` string bodies need explicit UTF-8 bytes (fixed a JSON-bind 422 on non-ASCII demo text).
- PowerShell 5.1 constraints honored: no `-Form` (used inbox `curl.exe` for the STL multipart), BOM-less file writes (`Out-File -Encoding utf8` writes a BOM that breaks `JSON.parse` — used `UTF8Encoding($false)`), comma-operator on single-element array returns (unrolling made `.Count` null and broke skip-logic).

## Reset (`scripts/demo/reset-demo-data.ps1`)
- Refuses any `-Database` ≠ `DentalLabOs_Demo`. Verifies org by legalName. Interactive `DEMO` confirmation unless `-Force`. Single transaction with TRY/CATCH rollback.
- Deletes exactly the org's rows: dynamic FK-quiescent loop over ALL OrgId-bearing tables + `PriceListItems`/`MembershipRoleGrants` via parents + `AuditEvents` via `TenantId` + org row + demo-only users (kept iff no memberships remain anywhere).
- Tooling lessons (documented so nobody re-learns): `sqlcmd` needs `-b` (else exit 0 on error — caused a silent no-op reset), `-I` (parse-time QUOTED_IDENTIFIER for indexed views), bracketed schema names (`identity` is reserved), schema-qualified tables (domain schemas, not dbo).

## Credential hygiene
Passwords exist in exactly one place: `$env:TEMP/demo-credentials.json`. Written early (before data seeding) so partial runs stay resumable; rewritten BOM-less. Never in repo, never in logs, never in docs/evidence.
