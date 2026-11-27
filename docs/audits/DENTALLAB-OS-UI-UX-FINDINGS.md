# Morvariz — UI/UX, Responsive, Accessibility & Localization Findings

**Audit date:** 2026-11-08  
**Evidence:** fresh runtime screenshots in `docs/audits/evidence/` (1440×900, 390×844) + source/CSS inspection + historical product evidence (corroboration only).  
**Baselines:** A = main checkout/Dev DB; B = installed feature worktree/Dev DB.

## 1. Overall visual verdict

Morvariz does **not** look like a generic admin template. The best surfaces have a distinct dental-lab identity: dark navigation rail, precise typography, clinical data density, 3D workbenches, measurement/review tools, and explicit provenance. However, the experience is **inconsistent end-to-end**: the newest AI/analytics pages are calmer and better structured than older operational lists, and navigation/personalization feel assembled rather than designed as one system.

**Premium surfaces:** Case Detail, Review Room, Design Workspace, Precision Measurement, Mesh Intelligence, Model Comparison, Clinic Portal, Analytics, Quality Intelligence, Forecasting, Copilot, CAD/CAM.  
**Still CRUD-like or weak:** Cases list, Production board (empty-state heavy), Job Pack, Clinic collaboration, Twin, generic settings/governance lists.

## 2. Page-by-page findings

### 2.1 Dashboard / Home

Routes: `/org/:orgId` (A and B). Screenshots: `current-home-1440.png`, `current-home-390.png`, `reload-after-7s-1440.png`, `dash-default-en.png` (historical).

- **Strengths:** real counts, permission-aware widgets, attention panel, onboarding hint, KPI cards, case-flow/stage/workload panels; responsive stacking; “As of” timestamp; per-widget error isolation.
- **Problems:**
  - Default order is not executive: **Needs Attention → Onboarding → Mobile sign-in → Setup → Shortcuts → KPIs**. “Mobile sign-in” is a setup task, not a dashboard KPI; KPIs are below the fold at 1440×900.
  - 28 `useApi` hooks/26 endpoints on one page → request fan-out, slower first paint, visible skeleton/blank during auth restore.
  - “Where should I begin?” card appears for returning users until dismissed.
  - Mobile 390 shows skeleton panels at ~4s after hard navigation; not a permanent failure, but slow.
- **Recommendation:** role-aware default order (attention/KPIs first), move OTP/setup to Settings or dismissible footer, lazy-load below-fold widgets, reduce fan-out.

### 2.2 Cases

Route: `/org/:orgId/cases`. Screenshots: `current-cases-1440.png`, `current-cases-390.png`, `base-cases-en.png`.

- **Strengths:** real filters (status/clinic/assignee/due/priority/sort), saved views, table/card responsiveness, clear status chips, new-case wizard steps.
- **Problems:**
  - The **new-case wizard is permanently expanded above the list**, consuming ~300 px; the primary object (case list) starts below the fold at 1440×900.
  - Duplicate page/section heading “Cases”; duplicate “Search” label (filter bar + search field); “Device saved views” + “Save current view” layout is visually bolted on.
  - At 390, the wizard + list + filters make the page very long; bottom nav overlaps content if safe-area is not exact.
  - The sidebar shows duplicate “Home”/“Cases” across Recent and grouped nav.
- **Recommendation:** wizard as primary action/modal or collapsible; single search; toolbar consolidation; keep list above fold.

### 2.3 Case Detail

Route: `/org/:orgId/cases/:caseId`. Screenshot: `current-case-detail-1440.png`.

- **Strengths:** professional density; status lifecycle/stepper, next action, operations overview, blockers, tabs for lines/production/service/invoices/shipments/status/files/design/review; real data.
- **Problems:** 12 top tabs overflow horizontally without a visible scroll affordance at 1440; tab labels are dense; long page (213.8 KB component) creates inconsistent section behavior; no breadcrumb.
- **Recommendation:** grouped tabs/overflow menu, sticky section nav, split into route-level subpages, breadcrumb.

### 2.4 Production

Route: `/org/:orgId/production`. Screenshot: `current-production-1440.png`, `base-production-en.png`.

- **Strengths:** clear board (Open/In progress/Blocked/Completed), My Work/Deadlines/Workload, priority/rework filters, task cards, waiting-on/dependencies.
- **Problems:** empty board dominates the page (four large empty cards); no capacity/forecast on the board; no drag/drop; mobile board is intentionally partial (one stage + select); no realtime.
- **Recommendation:** empty-state guidance + compact columns, capacity strip, saved filters, mobile stage switcher with sticky header.

### 2.5 Digital Studio / Workbench

Route: `/org/:orgId/studio`. Screenshots: `current-studio-1440.png`, `current-studio-390.png`, `wb-*`.

- **Strengths:** strong dark 3D stage, clear empty state, source panel, display/measure controls, local-only/sample disclosures, responsive layout, touch-friendly orbit/pinch.
- **Problems:** empty state is very large; controls dense (many 36px); mobile authoring limited; no case/model context header beyond “Assets”; no server thumbnail/version preview; no per-tooth mapping.
- **Recommendation:** compact toolbar, model selector with versions, mobile tool drawer, persist scene if collaboration needs it.

### 2.6 Inventory / Equipment / Quality / Analytics

Routes: `/inventory`, `/equipment`, `/quality-center`, `/analytics`. Screenshots: `current-inventory-1440.png`, `current-quality-1440.png`, `current-analytics-1440.png`, historical equipment/quality evidence.

- **Strengths:** domain-specific command centers, clear definitions/sources/limits, tabs, filters, cards, provenance; Analytics is honest about currency/units/denominators.
- **Problems:**
  - Quality Center’s Genealogy requires manually typing a **case ID**; no search/picker.
  - Inventory/Equipment are dense and use many 36px controls; mobile tables become cards only on some pages.
  - Analytics “Active cases: NoData” while Home shows 30 open cases → semantic inconsistency/confusing status.
  - Production/Quality pages have many tabs (hand-rolled) and inconsistent tab styles.
- **Recommendation:** entity pickers instead of raw IDs; shared tab/pager primitives; reconcile metric definitions/readiness labels.

### 2.7 Copilot / Intake / Workflow / Forecasting / Document / Quality Intelligence / CAD/CAM

Routes (B): `/copilot`, `/intake`, `/workflow`, `/forecasting`, `/documents`, `/quality-intelligence`, `/cadcam`. Screenshots: `feature-*.png`.

- **Strengths:** honest deterministic labels; clean card hierarchy; readiness/limits/denominators; clear empty states; responsive; professional typography. Copilot explicitly says “local deterministic / no external model / session-only”; Forecasting says “deterministic baseline”; Quality says “association is not causation”.
- **Problems:**
  - Sidebar duplicates Copilot/Intake across Recent/Workspace/Dental Cases (visual repetition).
  - Many pages are empty in a fresh org; no guided demo data for first-run.
  - Copilot composer is large and empty; capabilities panel long.
  - CAD/CAM filters overflow/truncate at narrow widths (“All prioriti…”).
  - Document inventory filters use many equal-weight fields; long horizontal toolbar.
- **Recommendation:** dedupe nav, add first-run sample/tour, responsive filter drawers, shorten labels, group filters.

### 2.8 Clinic Portal / Prescription / Presentation

Routes: `/portal`, `/portal/order`, `/portal/cases/:id`, `.../presentation` (B). Screenshots: `qa49-fa-portal-1280.png`, `qa49-fa-order-1280.png`, `feature-presentation-1440.png`, historical portal evidence.

- **Strengths:** clean, focused, RTL-aware, real wizard/stepper, responsive; presentation is polished and audience-scoped.
- **Problems:** portal looks generic (no clinic branding); clinic status is coarse; no design approval/notifications; presentation is authenticated-only (no share link); print only.
- **Recommendation:** branding (feature 40), milestone/delay communication, design approval, print/PDF.

### 2.9 Twin / Job Pack / Collaboration

- **Twin (A):** 500 error state shown in `current-twin-1440.png`; even with data, it is a physical tree, not a spatial view. Needs migration merge and spatial UI.
- **Job Pack:** good readiness summary but no operations/PDF/print styling; dense print view.
- **Clinic collaboration:** notes/files only; no shared design approval or threads.

## 3. Navigation / information architecture

- 8 groups, ~40 destinations in A, ~43 in B; one long sidebar; at 1440×900 the list exceeds the viewport.
- Duplicate destinations across **Recent**, **Pinned**, and grouped nav: Home, Cases, Copilot, Intake visually repeat. Some duplication is intentional (recents/pins), but there is no visual separation/clear rationale; users see the same label 2–3 times.
- Two search entry points: sidebar module search and global command palette trigger; both say “Search modules…”/“Search modules and records…”; visually ambiguous.
- No breadcrumbs (deferred by product); deep pages rely on “Back to case/Studio” links.
- Mobile: bottom nav 4 destinations (Home/Members/Studio/More) + drawer; good focus return, but no skip link and drawer doesn’t fully trap Tab.
- **Recommendation:** one primary global search; collapsible groups; distinct “Pinned”/“Recent” sections with counts; collapse long groups; add skip link; breadcrumb for case/design/review.

## 4. Responsive findings

| Viewport | State | Findings |
|---|---|---|
| 1440×900 | Verified fresh (A/B) | Sidebar too long; Cases below fold; tab overflow; dashboard KPI order |
| 1280×800 | Historical + CSS | Rail/sidebar breakpoint at 1280; long labels; table scroll |
| 1024×768 | CSS/code | Topbar mode; no full route screenshots |
| 768×1024 | Historical (dashboard/studio/design) | Tablet layouts work for key pages; some dense toolbars |
| 390×844 | Verified fresh (A) | Bottom nav; cards; skeleton; wizard long; Studio toolbar wraps |
| 360×640 | Not verified | Risk of toolbar/control overflow; no fresh screenshots |

- **3D viewport:** `ResizeObserver`, DPR cap, touch action only on canvas, context-loss overlay, reduced-motion static render — strong.
- **Tables:** only Inventory/Members/Governance use `table-scroll` + mobile card fallback; Cases/Queue use cards; inconsistent adaptation.
- **Dialogs:** bottom sheet on mobile, `max-h-[92dvh]`, okay; focus trap incomplete.
- **Touch targets:** 214 `min-h-[36px]` occurrences; dense Studio/admin forms below 44px.

## 5. Accessibility

**Strong:** semantic headings, focus-visible ring, `aria-current`, `aria-expanded`, `aria-pressed`, dialog roles, Escape/focus return, `role=status`/`alert`, skeleton labels, reduced motion, RTL logical properties, axe tests on login + core routes.

**Gaps:**
- No skip-to-content link (`main#main-content` exists but nothing targets it).
- Dialog/drawer not full Tab traps; background remains focusable.
- Command palette lacks `role=combobox`/`aria-activedescendant`/`aria-controls`.
- Some icon-only buttons lack accessible names; some hardcoded English `aria-label` (e.g., Precision Measurement “Computed section profile”).
- 36px dense controls; color contrast not exhaustively measured.
- Academy hand-rolled tablist lacks roving tabindex/arrow keys.
- RTL accessibility not screen-reader tested.

## 6. Localization

- **Locales/keys:** A 3,171 ×4; B 4,329 ×4; parity gate 0 problems. Good.
- **RTL:** correct `dir`, logical properties, drawer slide, arrows rotate; Persian fonts; German long-text overflow tested.
- **Dates:** Jalali for fa, Gregorian for en/ar/de; localized count/date/time.
- **Gaps:**
  - No pre-paint language/direction: English/German/Arabic users can flash Persian/RTL.
  - API client reads unscoped `dl.lang` while app writes user-scoped `dl.lang:<sub>` → backend `Accept-Language` may be stale after language switch.
  - Backend validation/domain details/email/SMS/PDF labels remain English.
  - Currency raw `{amount} {CODE}`, no Intl formatting/conversion; numeric input parsing not localized.
  - Hardcoded English/forced `en-US` in Studio/Finance/Governance/Precision/Mesh; lesson/tour bodies English.
  - Unknown notification/status/category codes fall back to raw codes.
- **Recommendation:** pre-paint boot, unified locale key, translate content/backend, explicit currency policy, string scan/lint.

## 7. Design system consistency

**Strengths:** single `index.css` token owner; light/dark/system; 3 accents; density/font scales; script-aware fonts; focus ring; motion/reduced motion; `ui.tsx` primitives; skeletons/empty/error/timeline.

**Inconsistencies:**
- 13 hand-rolled tablists vs `SegmentedControl`.
- 10+ hand-rolled pagers vs shared `Pager` (only Notifications).
- Only 3 `.table-scroll` pages; most lists are custom cards.
- 214 36px controls vs 238 44px.
- Hardcoded Studio/marketing colors; no icon tokens.
- Two personalization stores; two saved-view systems.
- Page-specific CSV builders; inconsistent CSV headers/caps.

## 8. Prioritized UI/UX defects

| Priority | Defect | Feature/route | Action |
|---|---|---|---|
| P1 | Duplicate nav/search + long sidebar | 1,2 / shell | Dedupe, collapse groups, single search, skip link |
| P1 | Cases wizard above list; duplicate labels | 1,7 / Cases | Wizard on demand; single search; toolbar |
| P1 | Twin 500 + no spatial view | 18 / Twin | Merge migration; spatial model |
| P1 | Dashboard KPI hierarchy/OTP card | 4 / Home | Reorder widgets; move OTP to settings |
| P1 | Auth 401 flash on reload | 1/2 / all | Fix bootstrap order; retry/queue |
| P2 | Tab/pager/table inconsistency | 9 / all | Migrate to shared primitives |
| P2 | Pre-paint locale flash | 6 / all | Boot script for lang/dir |
| P2 | Currency/raw codes/English literals | 6 / Finance/Studio/Governance | Intl/format + translate |
| P2 | Quality genealogy raw case ID | 34/44 / Quality | Entity picker |
| P2 | Job Pack print/layout | 31 / JobPack | Print CSS + PDF |
| P2 | 36px controls | 10 / Studio/admin | 44px floor |
| P3 | Empty-state guidance on AI pages | 21–26 | Sample/demo/tour |

## 9. Screenshot inventory (fresh)

| File | Route | Viewport | State | Related feature |
|---|---|---|---|---|
| `current-home-1440.png` | `/org/:id` | 1440 | Real counts | 4 |
| `current-home-390.png` | `/org/:id` | 390 | Skeleton/partial | 4,10 |
| `current-cases-1440.png` | `/cases` | 1440 | List + wizard | 1,7 |
| `current-cases-390.png` | `/cases` | 390 | Cards/wizard | 1,10 |
| `current-case-detail-1440.png` | `/cases/:id` | 1440 | Details/tabs | 11,12,31 |
| `current-production-1440.png` | `/production` | 1440 | Empty board | 29 |
| `current-studio-1440.png` | `/studio` | 1440 | Empty viewer | 11 |
| `current-studio-390.png` | `/studio` | 390 | Mobile viewer | 11,10 |
| `current-inventory-1440.png` | `/inventory` | 1440 | Empty balances | 33 |
| `current-quality-1440.png` | `/quality-center` | 1440 | Genealogy empty | 34 |
| `current-analytics-1440.png` | `/analytics` | 1440 | Metric rows | 44 |
| `current-twin-1440.png` | `/twin` | 1440 | **500 errors** | 18 |
| `feature-copilot-1440.png` | `/copilot` | 1440 | Chat empty | 21 |
| `feature-intake-1440.png` | `/intake` | 1440 | Empty queue | 22 |
| `feature-workflow-1440.png` | `/workflow` | 1440 | Metrics/map | 23 |
| `feature-forecasting-1440.png` | `/forecasting` | 1440 | Readiness | 25 |
| `feature-quality-intel-1440.png` | `/quality-intelligence` | 1440 | Empty stats | 26 |
| `feature-documents-1440.png` | `/documents` | 1440 | Inventory empty | 24 |
| `feature-cadcam-1440.png` | `/cadcam` | 1440 | Empty jobs | 19 |
| `feature-presentation-1440.png` | `/cases/:id/presentation` | 1440 | Real case | 20 |
| `reload-after-7s-1440.png` | `/org/:id` | 1440 | Recovered after reload | 4 |

**Caveat:** all screenshots use synthetic E2E/demo data; no real patient data. Historical screenshots from `docs/product/*/evidence` were produced by prior product runs and are not fresh proof; they are cited only as corroboration.
