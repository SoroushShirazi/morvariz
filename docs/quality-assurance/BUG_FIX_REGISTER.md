# Bug Fix Register — verified fixes only

| ID | Area | Finding | Root cause | Fix + files | Regression test | Status |
|---|---|---|---|---|---|---|
| QA-001 | Landing journey | Inactive step labels unreadable in dark app theme (white-on-cream) | `text-[var(--ink)]` (app token) on marketing rail | `text-[var(--m-ink)]` in `Landing.tsx` | `landing-theme.spec.ts` 2/2 both themes | VERIFIED (browser, installed build) |
| QA-002 | Landing footer | Footer lost all entry links after CTA-row dedup | Over-removal in prior cleanup | Compact sign-in/create-account links in footer meta bar | `landing.spec.ts:600` green | VERIFIED |
| QA-003 | Login spec | `login validation` spec clicked empty submit; native `required` blocks submit so no inline alert | Stale spec vs touched-validation design | Spec rewritten to focus+blur (touched path) in `shell.spec.ts` | Suite green | VERIFIED |
| QA-004 | Landing routes | 8× `/#section` gotos + `realRoutes` set missed `/welcome` after entry change | Route move without spec sweep | `landing.spec.ts` retarget + `/welcome` allowlist | 46/46 with shell+theme specs | VERIFIED |
| QA-005 | Auth memberless | Investigated: 401s on `dotnet <dll>`-hosted test stack | Environmental (same build works via `dotnet run`; installed app 201s) — documented, does NOT indict product code | None (no code change) | Installed-app first-org create 201; spec suite uses `dotnet run` path | VERIFIED (product behavior intact) |
| QA-006 | Blueprint journey labels | (New surface) contrast risk on stepper | — | Built with `--m-ink` from the start + `landing-theme` pattern | `automation-blueprint.spec.ts` 2/2 | VERIFIED |

Triage backlog (from running suite; app-bug vs stale-spec decided at landing):
- cases.spec `P25-0` strict-mode duplicates (desktop table + hidden mobile card) — likely STALE SPEC (container scoping), verify then fix.
- chart-navigation, command-search 1-min timeouts — diagnose at landing (selector vs data vs perf).
