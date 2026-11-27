# Release Candidate Identity

Classification: VERIFIED | ASSUMPTION

- Source revision: `bacb4101e6c1c6be71565ce8061b77a7089ddc6a` (detached HEAD, `master` tip, Phase 76+). Rebuilt in-batch: `dotnet build DentalLab.slnx` 0 warnings / 0 errors (NuGetAudit gate active).
- Build configurations: backend `Release` publish VERIFIED Batch 50 (DLL/EXE/deps emitted to isolated TEMP, since removed); frontend `npm ci` + `tsc --noEmit` + `vite build` VERIFIED (Batch 50: 2.61s; `node_modules`/`dist` gitignored, tree unchanged).
- Lock files: `Directory.Packages.props` (central NuGet pins) + `frontend/package-lock.json` committed; `dotnet list package --vulnerable` 0, `npm audit --omit=dev` 0 (Batch 50; unchanged tree since).
- Migration version: chain M03–M43, latest `20261029161459_M43_TaskCommentAttachment`; Test `__EFMigrationsHistory` 54 applied rows; compat 150. No pending model changes (Batch 48/49 changes shape no schema).
- Required environment variables/keys (names only, no values): `ConnectionStrings__Default` (mandatory param), `Jwt__SigningKey` (per-install RNG 32B, ACL-locked file), `FileStorage__RootPath`, `Frontend__Path`, `Hosting__WindowsService`, `Kestrel__EndPoints__Http__Url`, `Otp__NationalCodePepper` (env/secret store, `ValidateOnStart` fail-fast), `ASPNETCORE_ENVIRONMENT`, `DevTools__Enabled` (dev only).
- External integrations: none (no versions to record). No Git tags/commits/pushes created; history unmodified.
- ASSUMPTION: `0.4.0` (frontend package) is a working designation, not a released version until tagged by an authorized release act.
