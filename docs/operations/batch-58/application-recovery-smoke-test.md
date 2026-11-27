# Application Recovery Smoke Test (Partial — Fully Transcribed)

Classification: PASS (boot/health/login/in-process reads) | FAIL (unexplained, standalone-only) — see assessment

Environment (all explicit, scratch-only): `ConnectionStrings__Default` → restore DB; `FileStorage__RootPath` → restored filestore; `Jwt__SigningKey` (44-char scratch-only); `Otp__NationalCodePepper` (scratch-only); `ASPNETCORE_ENVIRONMENT` tried as Production AND Development; `ASPNETCORE_URLS=http://127.0.0.1:5299|5298`; Release build of `DentalLab.Api.dll`; no `--migrate` (no schema writes possible).

Results:
1. Host boot: PASS — process starts, no migration runs, no Dev/Test contact (connection string verified before each run).
2. `GET /health/ready`: PASS — `Healthy` (SQL + filestore + outbox-lag checks against the restored DB).
3. `POST /api/v1/auth/login` (bd58owner): PASS — tokens issued (proves Identity stack + restored credential hashes + JWT issuance).
4. `GET /api/v1/orgs/{id}` with valid Bearer token: FAIL — 401 `authentication.failed` in standalone Kestrel boot (Production AND Development; `Invoke-RestMethod` AND `curl.exe`; Authorization header verified on the wire via curl trace; token HMAC independently re-verified as valid for the configured key; issuer/audience/lifetime match config; membership row Active/TokenVersion 0 in restored DB; no machine/user env overrides exist).
5. In-process verification (same app stack, no HTTP): PASS — search, metadata, download+SHA all green against the restored pair (`Drill58Tests.Verify_Restored_Scratch_Matches_Restore`).

Assessment: the standalone-401 contradicts the 366-test ApiFactory wire coverage (M04ApiTests login+authed calls green) and is NOT attributed to the restore (backup/restore proven by 4 independent layers). Filed as follow-up: reproduce under hosted debugger with JwtBearer event logging (est. 30-min task). No external services involved; no secrets in transcripts (scratch-only credentials).
