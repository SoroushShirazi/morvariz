# Test Strategy & Evidence (Batch96 — actual commands)

- `dotnet build src/DentalLab.Api` → 0 errors (warnings pre-existing).
- `dotnet test Unit` → 113/113; `Architecture` → 8/8 (incl. new-table filter + no-cross-schema-FK posture preserved).
- `dotnet test Integration` → 559/559 (552 prior + 7 new `SaasPlatformTests`); `PartnerPlatformTests` 8/8 still green after entitlement enforcement (grandfathering).
- `npx tsc --noEmit` → clean; `vite build` → green; `npm run test:unit` → 27/27; `check-i18n` key-sets equal (2184×4; remaining FAIL lines pre-existing in Studio/Finance/Governance, untouched).
- Mocked E2E: `batch96.spec.ts` 2/2 (subscription + exports tabs) on `:5199/:5190`.
- Real E2E: `saas.spec.ts` 2/2 (provision→revise→usage→suspend→reactivate→export→UI) on isolated `:5299/:5290` (Test_E2E migrated via `setup-e2e-db.ps1`).
- DB changes: M88 `saas` schema (TenantRegistries, SaasSubscriptions, EntitlementOverrides, ExportManifests) + Respawn `saas`; E2E DB migrated; Dev untouched.
