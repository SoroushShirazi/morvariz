# 05 — Frontend UX Remediation (Screenshot Audit)

Source: `frontend/screenshots/` (64 gitignored ad-hoc captures, other chat) + `Morvariz-Content-Studio/*/UX-AUDIT.md`
+ `SCREENSHOT-MANIFEST.md`. Method: direct image inspection + code trace. No running-app changes beyond fixes below.

## Findings + dispositions
1. **`studio-empty.png` blank white — NOT A PRODUCT BUG (capture artifact).** The empty state exists and is well built
   (`Studio.tsx:2234-2256`, `data-testid="studio-empty"` + `ViewerEmpty` with Load-sample/Local-file/Case-file actions).
   Proven by passing specs: e2e `studio.spec` "studio empty state…" + mock `studio76/screenshots76` asserting
   `studio-empty` visible. The PNG (pure white, 2 stray pixels) is a pre-hydration capture. Action: re-capture after
   `networkidle`; no code change. (Manifest separately logs `audit-studio-model-load-failure.png` "Studio crash after
   model load — Blocked": no code evidence found in this pass — needs a repro with trace before any claim; recorded as
   NOT VERIFIED, not as a confirmed defect.)
2. **Home readiness band contradiction — FIXED.** Calm state rendered eyebrow `t.attention` ("Needs attention") next to
   body `t.readinessOk` ("Everything is up to date") + members link (visible in fa mobile `dashboard-mobile.png`).
   Fix (`Home.tsx:1720,1734`): eyebrow/aria-label now `calm ? t.overview : t.attention`. Verified: typecheck clean.
3. **"1 items need action" grammar — FIXED.** `attentionItems` was plural-only in en/ar/de. Keys made number-neutral
   (`strings.ts`): en `items need action`→`needing action`; ar `عناصر تحتاج إلى إجراء`→`بحاجة إلى إجراء`;
   de `Einträge erfordern Maßnahmen`→`mit Handlungsbedarf`; fa already neutral (unchanged). No spec referenced the
   strings (grep); i18n parity holds (keys unchanged).
4. **Invitee raw email pill — mitigated.** Readiness band shows invitee emails (`Home.tsx:1764-1773`). Not a leak
   (members can view invitations), but truncated with no hover text. Fix: added `title={inv.email}`. Note: long test
   addresses (`dash-invite-…@lab.test`) in captures are seed data, not a product defect.
5. **Seed-data mojibake in UI (UX-AUDIT §5.12) — ROOT-CAUSED + FIXED.** Card showed mojibake: cause = BOM-less
   `scripts/demo/seed-demo-data.ps1` (6× U+2014) read as ANSI by Windows PS 5.1 → mojibake in .NET string → sent as
   UTF-8 → stored. (Transport was already UTF-8-explicit; the file decode was the hole.) Fix: all 6 em dashes →
   ASCII `-` (comments + 2 seed literals incl. the reported revision-request body). Pre-existing demo DBs seeded before
   this fix still carry the rows (idempotent re-seed skips existing) — re-seed or wipe Demo DB for clean captures.
6. **Doc mojibake tripping `verify` — FIXED (2 files).** `Morvariz-Content-Studio/{04-Content-Projects,06-Reports}/UX-AUDIT.md:150`
   contained literal mojibake, failing `check-encoding`. Rephrased to mojibake-free wording (meaning preserved). Files are
   other-chat untracked work — preserved, not deleted/moved.
7. **Cases `schedule` cell density ("2026-11-21 Unassigned") — BY DESIGN, minor label gap.** Cell intentionally combines
   due date + assignee (`Cases.tsx:1558-1562`); header `dueDate` only. Left as-is (used by CSV export + saved layouts);
   recorded as P3 label polish, not a defect.
8. **Production task-title placeholder truncation — COSMETIC, left.** 6-control grid squeezes title at 1280; placeholder
   ellipsis is standard behavior; field fully usable. P3 responsive polish at most.
9. **Sidebar "Automations" washed-out (single capture) — NO CODE EVIDENCE.** No matching state in `layout.tsx` (no
   disabled/loading nav state exists); likely skeleton shimmer mid-capture. Recorded as observation; no change without repro.
10. **auth-fa-390 (login RTL) — CLEAN.** Tabs, labels, password eye position, submit arrow direction, footer links all
    correct RTL. No action.

## Verification
`npm run verify` PASS after all edits (encoding clean incl. content-studio docs; i18n parity; tsc; unit; build 11.93s).
No E2E re-run for these (copy-only changes, no spec references the strings; visual proof = the captures themselves).
