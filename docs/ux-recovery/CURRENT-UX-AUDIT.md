# Current UX audit (observed, with evidence)

## A. Fixed in this cycle

1. **Workflow engine missing** — `Domain/Workflows` held only
   `WorkflowInsightReview`; no Definition/Version/Instance model. Any
   "workflow" UI could only show advisory automation. Fixed by real engine
   (backend + 4 pages).
2. **Org structure missing** — `Domain/Organization` held only
   Organization/Branch. No unit/team/position concept anywhere. Fixed by
   `OrgStructure` domain + migration + page + nav.
3. **No role-context affordance** — multi-role users had no way to signal
   active context; `MemberHomeLayout` had no `ActiveRoleId`. Fixed with
   display-only selector in `ShellControls` + `RoleContextEndpoints`.
4. **No global search** — command palette searched records per-module with N
   fan-out queries and no unified permission-aware contract. Fixed with
   `GlobalSearchService` + `/search` endpoint + page (bounded per-entity
   queries, server-authorized).
5. **Onboarding honesty** — `Home.tsx renderSetup` computed 4 items from
   totals. Fixed with 7-item `OnboardingService` + page + backend-driven URLs.
6. **i18n key collision** — new `wfTitle`/`wfTask` collided with
   workflow-intelligence keys (`strings.ts` TS1117). Fixed by renaming new
   keys to `wfeTitle`/`wfeTask` (workflow-intelligence keeps its meanings).
7. **Shell prop drift** — `TopBar`/`ShellControls`/`SidebarBody` prop
   contracts diverged; `setState` during render in role-context. Fixed:
   optional props, `useEffect` sync, no render-phase setState.
8. **Component API misuse** — new pages used `Button className`, `Dialog open`,
   unused imports (noUnusedLocals). Fixed by using `SecondaryButton`/plain
   buttons and conditional `Dialog` mounting.

## B. Pre-existing strengths (kept)

Central `ui.tsx` primitives, `useApi`+`useMutation` data pattern, `Page`/`Section`
layout contract, `Empty`/`Skeleton`/`ErrorBox` states on every surface, permission
gated nav (`visibleDests`), problem+json `interpretApiError`, Jalali/Gregorian
calendar policy, 4-locale parity gate.

## D. Fixed 2026-11-14 (user-reported: tips + navbar)

9. **Academy Learn was English-only prose** — lesson bodies/steps/mistakes,
   check questions and tour steps were hardcoded English with an "English
   only" badge on a Persian-first product. Rewrote all 18 lessons + 3 tour
   steps in fa (primary), en, ar, de via `LText`/`LList` (type-enforced 4
   locales); removed the badge; bumped `LEARN_CONTENT_VERSION` to 2 (old
   completions honestly flagged stale).
10. **Sidebar overview label wrong** — `overview` rendered `t.governance`
    ("راهبری") instead of `t.overview` ("نمای عملیات"). Fixed.
11. **New pages had no nav presence/active state** — `/tasks`, `/workflows`
    (and `/workflow-instances/:id`) matched no dest key, so clicking them
    left no highlight and opened no group. Added `tasks` + `workflows` dests
    (production group, permission-gated), `routeKeyOf` mappings
    (incl. `workflow-instances` → `workflows`), LANDING/destPath/recents
    registry updates.
12. **Group collapse did not survive reload** — `openGroups` was memory-only.
    Persisted via `readNavGroups`/`writeNavGroups` (validated, unknown ids
    dropped) + unit tests.
13. **Mobile drawer ("بیشتر") closed on any click** — a wrapper
    `onClick={close}` fired for group toggles, pins and the search field, so
    expanding a section instantly shut the menu. Removed the blanket handler;
    `onPick` is now wired explicitly to NavLinks only (navigation closes,
    controls keep the drawer open).
14. **Drawer opened as a 3,500px wall** — all 8 groups open by default (~60
    links). Drawer now opens focused on the active group (fallback:
    workspace); explicit toggles are still respected everywhere.
15. **Background scrolled behind the drawer** — no scroll lock. Added
    `overflow:hidden` on `documentElement` while open, restored on close.
16. **Stale drawer search** — query survived close and reopened into a
    filtered list. Cleared on close.

## C. Remaining defects (not hidden)

- Workflow Builder is a structural editor, not a drag-and-drop visual canvas
  with zoom/pan (see KNOWN-LIMITATIONS.md).
- Org-structure member assignment UI is read-only display of counts; full
  member picker is next.
- Task file upload / time tracking / help-request actions are not yet wired in
  the new task surfaces (backend production-task module owns them).
- E2E suite has 47 pre-existing stale-copy failures unrelated to this cycle;
  re-baselining is scheduled separately.
