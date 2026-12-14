# Test Evidence — MP11 Digital Dental Workbench

Scope: backend `src/DentalLab.Application` (1-line security fix) + frontend. Test DB is isolated (`DentalLabOs_Test`, Respawn reset). Dev `:5173` untouched; Test `:5199`/`:5190` used for browser runs.

| Suite | Command | Result |
|---|---|---|
| Backend (new) | `dotnet test -c Release --filter M07AssetTests` | 7/7 (incl. new `Suspended_Org_Blocks_Asset_Delete_Keeps_Reads`) |
| Backend neighbors | `--filter Manufacturing\|DesignApproval\|M10Studio\|AssetScanRole\|AssetLibrary` | 30/30 |
| TypeScript | `npx tsc --noEmit` | clean |
| i18n parity | `npm run check:i18n` | 2400 keys × 4, 0 problems (8 copy values corrected, 0 key changes) |
| Unit | 7 files (pager, notifications, locale, dataWorkspace, academyLearn, navMeta, dashboardWidgets) | 50/50 |
| Workbench E2E (new) | `playwright --config playwright.mock.config.ts e2e-mock/mp11.spec.ts` | 4/4 (real case→upload→render→preset; unsupported; empty; FA/EN mobile overflow) |
| Notification/regression E2E | `mp08 + notifications + mp10` | 12/12 + 8/8 (unaffected) |
| Evidence captures | real `playwright.config.ts` runs | 7 PNGs, all passing, all inspected |
| Full mocked suite | `playwright --config playwright.mock.config.ts` | 140/140 (incl. 4 new mp11; one mp08 mock-timing flake observed mid-pass, green in isolation and in full run) |

Debug build blocked by design: the running Test API locks Debug-bin DLLs; Release build used instead (documented, no process touched). Backend suites beyond the affected area not run.

Re-verified this pass with no code changes: `tsc` clean, `check-i18n` 2400×4 clean, vitest 50/50, backend M07 7/7, `mp11` 4/4.
