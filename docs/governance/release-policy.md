# Release Policy — Morvariz

No release without explicit authorization. No gate may be bypassed or
silently weakened. Every release candidate passes, in order:

```text
Change Proposal (business justification + owner + acceptance criteria)
      ↓
Implementation Review
      ↓
Static Validation — cd frontend && npm run verify
      ↓
Build — cd frontend && npm run build
      ↓
Unit Tests — dotnet test tests/DentalLab.UnitTests (baseline: 604/604)
      ↓
Architecture Tests — dotnet test <in-repo bin>/DentalLab.ArchitectureTests.dll --no-build (baseline: 10/10)
      ↓
Integration Tests — dotnet test tests/DentalLab.IntegrationTests with isolated `-o` build (baseline: 849/849)
      ↓
Security Checks — npm audit --omit=dev (baseline: 0); no new packages without review
      ↓
E2E — scripts/run-e2e.ps1 -Tag <tag> (isolated DentalLabOs_Test_E2E; never Dev/Test/Prod)
      ↓
Database Migration Validation — explicit `--migrate` only; API never migrates on startup (governance test locked)
      ↓
Staging Verification → Release Approval → Controlled Deployment → Post-Release Monitoring
```

Compatibility: no breaking API behavior without a migration/compatibility
note; no destructive migrations, ever; tenant isolation re-verified per
release (`batch97` E2E-10 + `ai-grounding` cross-org 403).

Rollback: application rollback never implies database rollback. Each release
notes state what is (and is not) reversible.

Owners: Backend (unit/integration/architecture), Frontend (verify/build/E2E),
Security (audit + scope review), Product (proposal + notes + approval).
