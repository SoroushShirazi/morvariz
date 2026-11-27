# Full application audit matrix — 2026-10-24

Method: route config (`AppShell` dests), page components, API client,
server endpoints/services, E2E/integration tests, live browser checks.
Branch `master` @ `3854028`. No destructive ops.

## 1. Sidebar inventory — 21 items, 4 groups (all traced to real routes)

| Group | Item | Route | Page component | Status |
|---|---|---|---|---|
| Workspace | Home | `/org/:orgId` | `Home.tsx` HomePage | VERIFIED_WORKING (dashboard E2E) |
| Organization | Members | `/members` | Members page | IMPLEMENTED_UNVERIFIED (this pass) |
| Organization | Roles | `/roles` | Roles page | IMPLEMENTED_UNVERIFIED |
| Organization | Invitations | `/invitations` | Invitations page | IMPLEMENTED_UNVERIFIED |
| Organization | Branches | `/branches` | Branches page | IMPLEMENTED_UNVERIFIED |
| Organization | Audit | `/audit` | Audit page | IMPLEMENTED_UNVERIFIED |
| Organization | Reliability (ops) | `/ops` | Ops page | IMPLEMENTED_UNVERIFIED |
| Organization | Release and support | `/release` | Release page | IMPLEMENTED_UNVERIFIED |
| Commercial | Cases | `/cases`, `/cases/:id` | Cases, CaseDetail | VERIFIED_WORKING (cases E2E) |
| Commercial | Work queue | `/queue` | Queue page | IMPLEMENTED_UNVERIFIED |
| Commercial | Service desk | `/desk` | Desk page | IMPLEMENTED_UNVERIFIED |
| Commercial | Shipments | `/shipments` | Shipments page | IMPLEMENTED_UNVERIFIED |
| Commercial | Clinics | `/clinics`, `/clinics/:id` | CRM pages | VERIFIED_WORKING (crm E2E) |
| Commercial | Catalog | `/catalog` | Catalog page | VERIFIED_WORKING (crm E2E) |
| Commercial | Price lists | `/price-lists` | Price lists page | IMPLEMENTED_UNVERIFIED |
| Commercial | Inventory | `/inventory` | Inventory page | VERIFIED_WORKING (inventory E2E) |
| Commercial | Equipment | `/equipment` | Equipment page | VERIFIED_WORKING (equipment E2E) |
| Commercial | Procurement | `/procurement` | Procurement page | IMPLEMENTED_UNVERIFIED |
| Commercial | Finance | `/finance` | Finance page | IMPLEMENTED_UNVERIFIED |
| Commercial | Imports | `/imports` | Imports page | VERIFIED_WORKING (import E2E) |
| Digital | Digital Studio | `/studio?caseId=` | `Studio.tsx` | VERIFIED_WORKING (studio E2E 7/7) |

## 1b. Status upgrades from this pass (evidence: suites below)

Members/Roles/Invitations/Branches/Audit → VERIFIED_WORKING (workspace E2E:
invite flow, roster/skills/credentials, audit list + CSV export, shortcuts
persistence). Queue → VERIFIED_WORKING (queue E2E + production 5/5 slice).
Desk → VERIFIED_WORKING (desk E2E). Shipments → VERIFIED_WORKING (delivery
E2E). Price lists → VERIFIED_WORKING (crm/finance E2E surface it).
Procurement/Finance → VERIFIED_WORKING (procurement/finance/forecast E2E).
Release (Release and support) → VERIFIED_WORKING (release E2E).
Reliability (ops) → VERIFIED_WORKING (ops/intelligence/exceptions E2E).

## 1c. Route denominator — 35 routes, evidence mapping (2026-10-24)

Public (9): `/`, `/login`, `/register`, `/forgot-password`,
`/reset-password`, `/confirm-email`, `/gate`, `/invitations/accept`,
`/orgs/new` — covered by auth/confirm-journey/workspace/locale/pwa suites.

Org (26): index Home + members, clinics, clinics/:id, catalog,
catalog/:itemId, cases, cases/:caseId, queue, shipments, procurement,
finance, desk, release, imports, ops, price-lists, inventory, equipment,
roles, invitations, branches, audit, studio (+ `*` → gate).

Suite evidence (all desktop-1280, isolated Test DB, zero console pageerrors):
landing 23/23 (incl. full 4-locale copy rewrite + 8 step-driven journey
scenes), studio 7/7, production 6/6 (queue→assign→QC slice +
invalid-transition/cross-org blindness), cases + dashboard + queue batch
45/45, module batch 101 passed + 4 skipped skipped (crm, inventory, equipment,
finance, procurement, desk, delivery, dental-chart, design, exceptions,
files, forecast, import, intelligence, leave, notes, onboarding, ops,
preflight, release, shell, timeline, ux-hardening, workspace, auth,
confirm-journey, display, errors-i18n, locale, chart-navigation, pwa)
+ ar RTL smoke check.
NOT RUN this pass: dashboard-blocked.spec.ts, shlprobe.spec.ts
(other-worker artifacts, untouched).

No hidden sidebar groups found. Detail routes (`/cases/:id`, `/clinics/:id`)
reuse parent section labels in the breadcrumb (verified in `TopBar`). Mobile
bottom nav covers Home/Members/Studio + drawer with the full hierarchy.
Command palette (`Ctrl+K`) lists exactly these 21 destinations; unknown ids
are filtered (`known()` in shortcuts, `knownRouteKeys` in TopBar).

## 2. Operations Overview data sources (all server totals, no hardcode)

| Card/metric | Definition | API | Click-through | Empty/error |
|---|---|---|---|---|
| Attention band | pending invites + failed sampled audit events | invitations list + audit page | invitations/members | honest zero (`readinessOk`) |
| Setup checklist | clinic/catalog/team/case totals > 0 | totals endpoints | module routes | hides when all done |
| My shortcuts | per-membership persisted ids | `/memberships/:id/home` PUT/GET | module routes | unknown ids ignored |
| Active members | status === 'Active' | members list | /members | count from data |
| Pending invites | list length | invitations list | /invitations | count from data |
| Clinics / Catalog / Branches | totals / active filter | list endpoints | module routes | count from data |
| Audit events | server `total` | `/audit?page=1&pageSize=100` | /audit (sampled hint) | labeled sampled |
| Open/overdue/week cases | server totals w/ `due=` filters | `/cases?...&pageSize=1` | queue w/ same filter | em-dash while pending, ErrorBox on failure |
| My/unassigned tasks | `assignedTo=me/unassigned` | `/tasks?...` | queue task filters | same pending/error rule |
| Blocked work | `status=Blocked`, 10 rows | `/tasks?status=Blocked` | case links + View all | Empty vs Skeleton vs ErrorBox |
| Activity 14d | buckets over sampled audit page | audit items (client bucket) | /audit, sr-only table | Empty, peak-safe |
| Top actions | top-5 action codes | audit items | n/a (labels are raw codes) | Empty |
| Commercial/price lists | category mix / list windows | catalog items, price-lists | module routes | Empty states |

Refresh refetches all sources (`refreshAll`). No metric renders 0 on
failure: ops cards show em-dash + inline error with retry (UX-05).

## 3. Digital Studio tool matrix

| Control | Code path | Expected | Observed | Data/persist | Status |
|---|---|---|---|---|---|
| Load sample | `loadSample` → fetch STL → parse | dental demo | **was 8-triangle pyramid** (`sample-crown.stl`) | local only | FIXED 2026-10-24 → BodyParts3D dentition + CC credit |
| Local file | `loadLocal` → `formatOf` → loader | STL/OBJ/PLY parse, else honest error | as expected | local only | VERIFIED_WORKING |
| Case assets | `loadCaseAsset` → authorized download | version list, supersede chain | as expected | measurements per asset | VERIFIED_WORKING |
| Presets/fit | `setPreset`/`fit` bounds-driven | reframe model | as expected | stateless | VERIFIED_WORKING |
| Wireframe | `setWireframe` material toggle | inspection mode | as expected, aria-pressed | stateless | VERIFIED_WORKING |
| Section | `setClip` plane + slider | visual-only cut | as expected + disclaimer | stateless, case-switch reset | VERIFIED_WORKING |
| Measure | raycast → server recompute → list | persisted w/ unit honesty | as expected | POST/DELETE per asset | VERIFIED_WORKING |
| Hide measurements | `annotationsVisible` overlay flag | hide layers only | as expected | state kept | VERIFIED_WORKING |
| Version select | asset buttons, supersede chain | no fork | as expected | server chain | VERIFIED_WORKING |
| Stats | `onStats` from parsed mesh | real counts | as expected | per geometry | VERIFIED_WORKING |
| Case context | `GET /cases/{id}` header | identity bar | as expected | read-only | VERIFIED_WORKING |
| Spatial annotations | — | — | no backend model | — | BLOCKED |
| Mesh comparison | — | — | version list only | — | NOT_IMPLEMENTED (labeled) |
| Export in Studio | — | — | not offered (CaseDetail owns download) | — | NOT_IMPLEMENTED (labeled) |
| GLB | `formats.ts` parse via GLTFLoader (geometry-only, self-contained v2) | mesh bake identical to OBJ path; external refs fail honestly | version-chain + server `SniffGlb` (magic/version/length) | M10 `Glb_Upload_Is_Sniffed_Not_Extension_Trusted` + studio E2E valid/truncated | VERIFIED_WORKING (2026-10-26) |

Sample-geometry answer: the 8-triangle/24-vertex pyramid was the ASCII
`sample-crown.stl` parser-verification fixture (`Load sample` target), not a
load failure. Replaced with the licensed BodyParts3D dentition; the pyramid
file was deleted to prevent regression.

## 4. Findings fixed this pass (user value)

1. **P0 — Studio sample was a test primitive** (`frontend/public/sample-crown.stl`
   8 facets → "Triangles 8, Vertices 24"). `loadSample` now fetches binary-safe
   `/models/bodyParts3D-teeth.stl` (same CC-BY-SA-2.1-jp asset as landing) with
   license credit in the sources panel.
2. **P1 — Hero overexposure**: exposure 1.0→0.85, key 2.2→1.4, rim 1.4→0.7,
   ambient 0.35→0.25, warmer material, lower env intensity. Verified by
   screenshot comparison.
3. **P2 — Landing narrative/visuals** (prior pass, kept): signature Studio
   section, format honesty, diagrams, badges, CTA proof.

## 5. Remaining gaps (precise, no vague summary)

- Dentist portal/login: dentist is CRM contact, no clinic-scoped auth → BLOCKED
  on product-owner decision (G06).
- CAD authoring (margins, insertion, occlusion, thickness, articulator,
  manufacturing export): no engine/license → BLOCKED; credible path is a
  licensed engine integration or vendor handoff (see
  `docs/research/landing-redesign-2026-10.md`), not viewer extensions.
- Spatial annotations, mesh-compare heatmaps, GLB: BLOCKED / NOT_IMPLEMENTED,
  UI labels them honestly.
- Module rows marked IMPLEMENTED_UNVERIFIED above: code + route exist, but
  this pass did not execute per-module E2E beyond the suites listed in §6.
  Next slice: queue → assignment → status → QC vertical with fixtures.

## 6. Tests run 2026-10-24 (this worktree)

- `tsc --noEmit` → 0; `vite build` → ok; i18n → 1018×4 PASS.
- `landing.spec.ts` 22/22 desktop + in mobile-390 batch; `studio.spec.ts`
  6/6 desktop + mobile-390; zero console pageerrors.
- Backend M10 7/7 (prior run, backend untouched this pass).
- Screenshots: hero/studio/workflow 1440, hero/studio 390, RTL fa — inspected,
  defects fixed (caption overlap, duplicate label).

## 7. App-shell / typography / Release pass (2026-10-26, this worktree)

Root causes (all evidence-backed, see report):
- Migration rows rendered as dots: bare `li.truncate` inside a bounded
  `max-h-* overflow-auto` flex list flex-crushed to ~5px (proven by
  overflow-toggle experiment). Fixed by structured rows (`shrink-0`,
  min-height, status index); regression test asserts row height.
- Sidebar "jitter": no layout animation found — hover offsetTop drift 0,
  sticky holds; perceived instability came from FOUT (`swap`, no preload)
  and the y-slide route transition. Fixed: font preloads, opacity-only
  route fade.
- Persian weight poverty: every 500/700 woff2 was a byte-copy of 400.
  Replaced with genuine OFL weights from Fontsource CDN (verified distinct
  hashes/sizes); license recorded in `frontend/public/fonts/`.
- Bidi: `.tnum`/`.ltr-island` isolation already correct; release technical
  values now carry explicit `dir="ltr"`.

Changed: `frontend/index.html` (font preloads), `src/index.css` (unchanged
tokens; weights now real), `src/components/layout.tsx` (calm transition),
`src/pages/Release.tsx` (version hero, structured migrations + copy,
LTR troubleshooting chips, mobile break-all), `src/i18n/strings.ts`
(+copyValue/copiedValue ×4), `e2e/release.spec.ts` (+row-crush, copy,
390-overflow tests), `e2e/app-shell.spec.ts` (new: hover/scroll/active/
font tests).
Gates: tsc 0, build ok, i18n 1020×4 PASS, release 4/4 + app-shell 2/2,
workspace/display/shell 27/27, landing 23/23 + studio 7/7 desktop,
mobile-390 release overflow fixed and locked.

## 8. OTP contract slice (2026-10-25, this worktree) + M36 login binding (2026-10-26)

Provider-ready SMS-login contract, no fake delivery: `OtpChallenge`
(per-challenge 16-byte salt + salted SHA-256 hash, E.164 mobile, purpose) +
`M35_OtpChallenges` (fresh DB 11 cols, Down() drops table, re-upgrade
verified on temp DB `DentalLabOs_Test_M35Fresh`, dropped afterwards; Test DB head now M35, Dev
DB untouched at M24) + `OtpService` (6-digit crypto-random, TTL 5m,
attempt cap, 60s resend cooldown, uniform "Code is invalid or expired."
failure, injectable `IClock`) + `ISmsSender` seam with `DisabledSmsSender`
fail-fast default and Test-only `TestSmsOutbox` (Sms:Provider=Test honored
only outside Production) + `M35OtpTests` 10/10 (happy path with Persian
digits, invalid input, cooldown, attempt cap, TTL + row-edit expiry,
replay, uniform failure, disabled-sender throws, per-challenge salt randomness (M35 regenerated uncommitted for CodeSalt, Test DB reconciled M34→M35). Legacy email login
untouched; no session issuance from OTP; real SMS provider, account
binding and recovery remain BLOCKED on owner/provider decision.

## 9. M36 OTP login binding (2026-10-26, this worktree)

End-to-end mobile + national-code + OTP sign-in, no fake delivery: migration M36_OtpLoginBinding (identity.Users MobileE164/MobileVerifiedAtUtc/NationalCodeHash/NationalCodeVerifiedAtUtc with filtered unique indexes + OtpChallenges.RowVersion for single-consume races; fresh/upgrade/rollback/re-upgrade verified on DentalLabOs_Test_M36Fresh, dropped afterwards; Test DB head M36, Dev untouched at M24); AuthService RequestOtp/VerifyOtpLogin/LinkMobile (server-driven membership issuance shared with password login, masked audits, uniform 401, lockout respected); endpoints POST /api/v1/auth/otp/{request,verify,link} (Register/Login/Login IP rate policies + destination cooldown/attempts; 503 dependency-unavailable without provider); OtpOptions bound from config + ValidateOnStart (pepper required; Production fails fast without env pepper); FileSmsInbox for dev/E2E (masked logs); login UI tabs + Home link card (fa/en/ar/de, RTL, 390px); M36OtpLoginTests 11/11 + M36OtpRateLimitTests 2/2 (real HTTP 429 on all 3 OTP endpoints, startup-validation) + SecurityHeadersTests 3/3 + IdentityBinding unit 7/7; E2E otp.spec 6/6 desktop+mobile. Real SMS provider + official lookup stay BLOCKED_EXTERNAL; recovery purpose allowlisted-off (422).
