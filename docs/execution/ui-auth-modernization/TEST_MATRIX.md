# Test matrix

Everything below was executed in this working tree. "Result" is the observed
output, not an expectation.

## Frontend gates

| Gate | Command | Result |
| --- | --- | --- |
| Encoding | `npm run check:encoding` | `~3.4k text files are valid UTF-8, 0 problems` (count varies with generated files; the gate also failed correctly on injected probes) |
| i18n parity | `npm run check:i18n` | `4351 base keys + assistant/automation keys × 4 locales, 0 problem(s)` |
| TypeScript | `npm run typecheck` | 0 errors |
| Production build | `npm run build` | `✓ built` (encoding + tsc + vite) |
| Unit (existing) | `npm run test:unit` | Not re-run in this pass; no unit files were touched |
| Encoding negative test | inject one mojibake file + one cp1252 byte | both rejected with exit code 1, then removed |

## Backend

| Gate | Command | Result |
| --- | --- | --- |
| Build | `dotnet build src/DentalLab.Api -c Debug --nologo -v q` | `Build succeeded. 0 Error(s)` after the five P0 fixes (BE-001…BE-005) |
| Host startup | `dotnet run --project src/DentalLab.Api --urls http://127.0.0.1:5199` | listens on 5199; DI validation passes |
| Served binary | `Get-CimInstance Win32_Process` on the 5199 listener | must be `src/DentalLab.Api/bin/Debug/net10.0/DentalLab.Api.exe`, not the installed `%LOCALAPPDATA%\Programs\DentalLabOS\app` copy (that one 404s newer routes) |
| Auth cookies | `POST /auth/login` then `POST /auth/refresh` with a cookie jar | login `200` + `Set-Cookie: dl.refresh=…; path=/api/v1/auth; samesite=strict; httponly`; refresh `200` |
| Rate limiting | runtime counters | `auth-login` / `auth-register` policies active (11–12 acquired leases observed) |

## Browser checks

| Area | Check | Result |
| --- | --- | --- |
| Landing `/` | `fa`, `en`, `ar`, `de` render; H1 56px; overflow 0 | pass |
| Landing `/` | 380px iframe: H1 41.6px, overflow 0 | pass |
| Login `/login` | no password-policy helper, no static lockout line | pass |
| Login `/login` | real credentials → lands on `/org/<id>` | pass |
| Workspace | breadcrumb present (`Start`), page H1, overflow 0, console errors 0 | pass |
| Routes swept | `/members`, `/cases`, `/clinics`, `/finance`, `/inventory`, `/studio`, `/analytics`, unknown route | routes resolve, error boundary untouched, no horizontal overflow |
| Session restore | reload while logged in | refresh rotates and the workspace is restored (after the cross-tab lock fix) |
| Reload sweep | full reload of `/queue`, `/desk`, `/production`, `/control-tower`, `/forecasting`, `/studio`, `/assets`, `/reports`, `/finance` | every route cleared the boot loader, rendered its H1, 0 console errors, 0 horizontal overflow |
| Boot loader | boot sheet measured at 320px and 1000px | `[data-slot=loading-screen]` 320×886 / full width, cube 48px, localized label, inside `<main aria-busy=true>` |
| Route loader | SPA navigation after a hard reload | content-column fallback; with cached chunks it stays below the 140ms fade threshold (intended, no flash) |
| Intro | reduced motion → no overlay; motion → 2.4s auto-dismiss / skip button | pass |
| Loader | `CubeLoader` geometry: 6 faces at ±size/2, sizes 32/48/72, animation off under reduced motion | pass |

## Not covered in this pass (honest gaps)

- Playwright/E2E suites were not executed.
- No automated axe/Lighthouse run was produced in this session.
- 320/430/768/1024/1920px were spot-checked via DOM measurements and iframes,
  not with full visual regression.
- OAuth providers are not configured in this environment, so that path was not
  exercised.
