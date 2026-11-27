# Release Candidate Build Manifest — Morvariz 1.0.0-rc.1 (Batch109)

**Version**: `1.0.0-rc.1` (release-candidate metadata for this manifest; source versions unchanged: frontend `package.json 0.4.0`, .NET 10, no central product version file — changing them is a separate versioning batch, not smuggled into RC evidence).

## Artifacts (built locally 2026-11-05, this worktree, uncommitted tree as-is)
- Backend: `dotnet build src/DentalLab.Api/DentalLab.Api.csproj -c Release` → **0 errors** (35 pre-existing warnings, listed in test gate doc). Publish output NOT produced (no publish profile in repo; `dotnet publish` would be the next step for a staging drop — recorded, not claimed).
- Frontend: `npm run build` → `frontend/dist/` green in 4.53s: `index.html` SHA256 `14866060…C2C88E` (full: 148660601FCD2CA1FAC7757168386D8ECC1CCC6885E6271C2C1E93F8B777CCE3), 9 asset files, 2,622,325 bytes total. `dist/` is gitignored build output, regenerated deterministically (`Deterministic:true` backend; vite content-hashed names).
- DB: 55/55 migrations applied on Demo; zero pending; additive-only tail.

## Configuration the RC was verified against
Development profile on isolated Demo (`DentalLabOs_Demo`, `:5399/:5390`): dev keys via env, same-origin proxy, local filestore, dev-inbox sinks. See release-configuration-audit.md for the full list and the staging deltas (TLS, Swagger, secrets, backups — owner/infra).

## What this manifest does NOT claim
No publish artifact, no container, no signed bits, no production deployment, no staging validation. The RC is the verified source tree + these build results + the evidence set.
