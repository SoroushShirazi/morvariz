# Morvariz — UX / Visual Audit of the Running Application

**Audit date:** 2026-12-13  
**Application:** Morvariz `1.1.5+af05433c2c83e06be47fa870601a3c7402d0b227` (the version reported by the running Demo API)  
**Environment:** isolated Demo stack, `DentalLabOs_Demo` database  
**URL inspected:** `http://127.0.0.1:5390` (API `http://127.0.0.1:5399`)  
**Data:** synthetic Demo records only (`Demo Dental Lab`, `DEMO-1001 … DEMO-1008`). No patient, customer, or production data is present in this environment.

---

## 1. Method and evidence

- Real application launched from the current worktree with the repository's own Demo scripts.
- Browser: Playwright + system Chrome (the same browser family the repository uses for E2E).
- Viewports: **1440 × 1000** desktop, **1920 × 1080** wide desktop, and **390 × 844** mobile (`deviceScaleFactor 2`), `prefers-reduced-motion: reduce`.
- 39 genuine screenshots, 3 raw workflow recordings, and 16 composed Instagram assets were captured from the running app.
- Console errors and failed requests were recorded (`capture-run.json`); accessibility was scanned with axe-core (`axe-run.json`).
- No application source, CSS, database schema, or existing file was modified. The only application-adjacent actions were: provisioning the isolated Demo database with `scripts/demo/setup-demo-db.ps1`, starting the Demo stack, and seeding synthetic Demo data through the product's own API. A stale dev-inbox junction and two Demo seed-script defects had to be worked around outside the application source; see §10.

---

## 2. Executive verdict

Morvariz has a **genuine visual identity**. The landing page and sign-in screen are cinematic without looking like a generic SaaS template. The operational workspace is calm, readable, and clearly built around a dental case rather than a generic dashboard. The dental chart, quality-release readiness, and production control tower are the most distinctive surfaces; they look like a real dental-laboratory product, not a mock-up.

The product is **not yet visually finished**:

1. The Digital Studio crashes when a model is loaded, so the most important visual differentiator cannot currently be shown.
2. Persian screens still contain untranslated English actions, technical keys, and English explanatory sentences.
3. Mobile has several hard failures: the dental chart is clipped, the login form is pushed below the fold, and horizontal chip/tab rows have no visible overflow affordance.
4. The public marketing gallery still shows an old English **“DentalLab OS”** screenshot instead of the current Morvariz UI.
5. The home dashboard says “everything is up to date” while 2 cases await approval and 3 await inspection.

**Verdict:** strong product, strong brand, but **not ready for an unrestricted public launch or a “finished product” campaign**. It is ready for a curated, honest product-story package that shows only the verified screens and labels the demo data.

---

## 3. Screen-by-screen assessment

Scores are editorial judgements (1 = poor, 5 = strong), not benchmark metrics.

| Screen | First impression | Hierarchy | Desktop | Mobile | Use for Instagram? |
|---|---|---|---|---|---|
| Landing `/welcome` | 5/5 — cinematic, precise, distinctive tooth stage | Strong | Excellent | Strong; hero can push the next section below the fold | **Yes — best brand image** |
| Sign-in `/login` | 5/5 — premium split stage, clear form | Strong | Excellent | **Weak**: decorative tooth pushes the form fields below 844px | Header/visual only; not a UX proof |
| Home dashboard | 3.5/5 — clean but onboarding-heavy at first glance | Medium | Good below the first screen | Good, but first screen is mostly onboarding | Limited; use the operational cards, not the top |
| Cases list | 3/5 — the persistent “new case” wizard dominates | Weak | Table is visually clean but below the fold | Worse; the wizard is the first screen | Table rows only, not the full page |
| Case detail | 4/5 — strong case identity block and lifecycle | Strong at top | Clean header; later sections leak English | Clean first screen | Header crop only; full page has i18n leaks |
| FDI dental chart | 5/5 — the most distinctive clinical surface | Strong | Excellent | **Broken**: half the mouth is clipped horizontally | **Yes — best clinical image** (desktop crop) |
| Quality release | 4.5/5 — real evidence, 7/8 ring, warning retained | Strong | Strong, table is dense but readable | Summary is strong; tab row clips | **Yes — best trust image** |
| Finance | 4/5 — clear KPI band and honest forecast caveat | Strong | Good; invoice table sits low | Date range truncates with an ellipsis | Use KPI band, not the full mobile page |
| Production control tower | 4.5/5 — credible command center | Strong | Excellent | Not captured | **Yes — best operations image** |
| Production board | 2.5/5 — sparse, three empty columns | Weak | Looks unfinished with 2 cards | Not captured | **No** |
| Shipments | 4/5 — clean lifecycle card and real tracking reference | Strong | Good, lots of empty space | Good card; status chips clip | **Yes — best delivery image** |
| Inventory | 3.5/5 — honest counts, but visually thin | Medium | Sparse; one balance row | Not captured | Not a top-five image |
| Clinics | 3/5 — onboarding progress is interesting; the new-clinic form dominates | Weak | Form occupies the first screen | Not captured | Progress cards only |
| Digital Studio | 1/5 — error boundary after model load | n/a | **Blocked** | Not captured | **No — blocker** |
| Mobile sign-in | 2.5/5 — attractive, but the form is below the fold | Weak | n/a | Form requires scrolling | **No** |
| Mobile dental chart | 2/5 — only the left half of the mouth is visible | Weak | n/a | Horizontal scroll is required | **No** |
| Mobile quality release | 4/5 — the summary and 7/8 ring read well | Good | n/a | Tabs clip at the top | Summary crop only |
| Mobile shipments | 3.5/5 — the card is readable; chips clip | Medium | n/a | Horizontal clipping | Card crop only |

---

## 4. Genuine strengths

1. **The brand is not generic.** The midnight stage, porcelain paper, deep teal, cyan material accent, and the floating tooth model create a distinct visual world. The landing page and login page feel art-directed rather than templated.
2. **The dental chart is a real product asset.** It uses the FDI system, labels the upper/lower arches, separates patient right/left, marks active and cancelled case lines, and states that the anatomical layout is fixed and must not mirror with RTL. This is a meaningful, domain-specific decision.
3. **Quality release is honest.** The 7/8 readiness ring, the visible `Warning` row, and the retained production warning are more convincing than a fake “all green” dashboard. The screen says what is missing instead of hiding it.
4. **The control tower is credible.** It exposes open work, waiting starts, blocked tasks, due-soon work, completed-in-period, and even a data-quality caveat. The visual hierarchy of large counts and thin flow bars is calm and operational.
5. **RTL is designed, not mirrored.** The sidebar, breadcrumbs, tables, and cards hold together in Persian. Persian typography has zero letter-spacing; Latin labels are kept LTR where they are codes.
6. **The English locale is not an afterthought.** The English landing and English home are well-written and visually consistent with the Persian versions. That is a real asset for international credibility.
7. **The interface admits uncertainty.** “History insufficient”, “no approved capacity source”, “forecast is an estimate, not a final balance”, and “no production task recorded” are the right tone for an auditable laboratory system.

---

## 5. Critical weaknesses

### 5.1 Digital Studio is blocked by a runtime crash (P0)

Loading either the case STL or the bundled sample produces:

```
RangeError: Maximum call stack size exceeded
at OrbitControls.renderOnce (src/studio/ModelViewport.tsx:248)
```

The route boundary catches the error but shows the raw message **“Maximum call stack size exceeded”** to the user. Evidence: `raw/audit-studio-model-load-failure.png` and `capture-run.json`.

Impact: no 3D model can be shown, no measurement workflow can be demonstrated, and any marketing claim about the Digital Studio is currently unsupported. This is the single largest blocker for both the product and the content plan.

### 5.2 Persian UI still leaks English (P0)

Confirmed on the live screens:

- Case detail: `Submit case — Only draft cases can be submitted`, `Accept or reject — Only submitted cases await decision`, `Upload source file`, `Create design handoff`, `Record inspection`, `Design`.
- Quality traceability: `No prescription revisions recorded…`, `No source scans or design files linked to this case…`, `No design handoff recorded…`, `No production jobs recorded…`, `No material consumption recorded…`.
- Quality release table: `case-identity`, `production`, `final-inspection`, `inspection-review`, `nonconformances`, `quality-holds`, `corrective-actions`, `capa-effectiveness`; detail sentences are English.
- Control tower: `on-request`, `live-source-tables`, `ct-metrics-v1`, ISO dates (`2026-12-13`) beside Jalali dates elsewhere.
- Quality center description includes the English word `downstream`.

This directly violates the repository's own rule: “All four locales; no raw keys, no lorem ipsum, no English-only Persian UI.” It makes otherwise strong screens look unfinished to a Persian-speaking lab owner.

### 5.3 Mobile dental chart clips half the mouth (P0 / clinical risk)

At 390 × 844, the chart shows only teeth **21–28** and **31–38**; the right side is off-screen. A horizontal scrollbar exists at the bottom, but there is no visible “scroll to see the other side” affordance. For a clinical chart, this is not just a layout defect: a technician can misread which teeth are present.

### 5.4 Mobile sign-in hides the form below the fold (P1)

The decorative tooth stage occupies the first ~300px; the email field begins below the 844px viewport. The first screen shows the brand, the “ورود” heading, and the start of the form, but no input. A returning user must scroll before they can type.

### 5.5 The public product gallery is stale and off-brand (P1)

The `/welcome` product gallery currently shows an **English** screenshot with the old **“DentalLab OS”** wordmark and an older sidebar/dashboard. The page around it is Persian Morvariz. This is a visible brand inconsistency and a claim risk: the gallery is presented as “the software at work” but does not show the current product.

### 5.6 The home dashboard contradicts itself (P1)

The “needs action” region says **0 / everything is up to date**, while the same page later shows **2 cases awaiting approval**, **3 cases awaiting inspection**, **1 low-stock item**, and **1 shipment in transit**. The “needs action” card is not counting the same set as the operational cards. A lab manager will not trust a dashboard that says “all clear” while work is waiting.

### 5.7 Cases and clinics bury their primary lists (P1)

- Cases: the always-open “new case” wizard occupies ~460px at 1440 and the entire first mobile screen. The case table — the thing users return to every day — is below the fold.
- Clinics: the “new clinic” form occupies the first ~250px; the clinic list and onboarding progress are lower.
- This is a repeated “creation form first, browse second” pattern. It is acceptable for onboarding, not for a daily workspace.

### 5.8 Horizontal clipping on mobile chips and tabs (P1)

- Shipments: status chips are cut after “در مسیر تحویل”; the rest of the states are off-screen.
- Quality center: only the first three tabs are visible; the remaining tabs are off-screen.
- Finance: the date-range field truncates with `...`.
- These rows need a visible scroll affordance, wrapping, or a compact select on mobile.

### 5.9 The production board is not demo-ready (P2)

Four columns, three empty dashed boxes, two cards. The forecast card above it says “insufficient history”. The honesty is correct, but the screen looks like an unfinished module, not a product strength. Do not use it in social content until it has representative work or a deliberate “empty board” teaching state.

### 5.10 Technical metadata and raw identifiers are exposed (P2)

- Quality release input requires a raw UUID; the table repeats source UUIDs.
- Control tower exposes `on-request`, `live-source-tables`, `ct-metrics-v1`, and ISO dates.
- Quality traceability shows empty-state implementation sentences.
- These are useful for engineers, not for lab managers. They reduce the “finished product” feel.

### 5.11 Header preference cluster looks like developer controls (P2)

The top-left cluster (`DL`, `T`, a face icon, `fa`, a shield, a bell) reads as a debug toolbar. It is actually the account/preferences entry point, but it has no visible labels and competes with the page breadcrumb. This is especially noticeable at 1440.

### 5.12 Seed-data mojibake (P2, data not UI)

The home “open revision requests” card shows mojibake instead of an em dash in the seeded revision text. This comes from the Demo seed path, not from the React UI, but it is visible in screenshots and weakens trust. It should be fixed in the seed data before any public capture.

---

## 6. What is genuinely impressive

- **Landing hero / login stage** — the floating tooth, cyan ring, midnight field, and editorial typography. This is the strongest brand asset in the product.
- **FDI dental chart** — domain-specific, legible at desktop, and clearly derived from the case’s own lines.
- **Quality release readiness** — a real 8-check release decision with a visible warning; this is the best “trust” story.
- **Control tower** — a calm operational command center that shows real counts and admits data-quality limits.
- **Shipment lifecycle** — the progress stepper and manual courier reference are clear and credible.
- **English locale** — the English landing and home are polished, not machine-translated.

---

## 7. What should NOT be used for Instagram

| Asset / screen | Reason |
|---|---|
| `raw/audit-studio-model-load-failure.png` | It is an error page. Keep it as audit evidence only. |
| `raw/desktop-15-production-board.png` | Three empty columns make the module look unfinished. |
| `raw/desktop-19-clinics-top.png` / `desktop-20-clinics-list.png` | The creation form dominates; the list is secondary. |
| `raw/desktop-08-cases-table.png` (full frame) | The new-case wizard takes the top half; crop to the table rows if used. |
| `raw/mobile-03-login.png` | The form is below the fold. |
| `raw/mobile-09-case-dental-chart.png` | Half the mouth is clipped. |
| `raw/mobile-11-finance.png` | The date range is truncated with `...`. |
| Landing product-gallery screenshots | They show the old “DentalLab OS” branding and an older UI. |
| Quality traceability empty state | English implementation sentences and five empty sections. |

---

## 8. Accessibility observations (automated)

axe-core was run on eight screens (`axe-run.json`). It found:

- **Landing, 2 color-contrast failures** (small text inside the 3D stage card and a dotted-underline element). Impact: serious.
- **Desktop shell, repeated `label-content-name-mismatch`** on the language and account buttons (visible text is not part of the accessible name). Impact: serious.
- **Case detail, one additional name mismatch** on a hover/focus button.
- **No violations** reported for mobile home or mobile login in this automated pass.

This is not a full WCAG audit. Keyboard-only traversal, focus order, chart alternatives, and screen-reader announcements for the dental chart were not exhaustively tested. The chart’s tooth buttons do have accessible names (`FDI 14 · …`), which is a good start; a textual table alternative should be verified before claiming accessibility.

---

## 9. Console and network findings

- Two console errors, both from the Digital Studio stack overflow; no other console errors were recorded across the captured pages.
- Failed requests were limited to aborted `bodyParts3D-teeth.stl` / `.mapping.json` loads during navigation and locale reloads. No business API failures were observed.
- No layout shift was observed during the captured interactions; motion is disabled for captures via reduced motion.

---

## 10. Environment and seed blockers (not application code)

The Demo stack was provisioned from the repository's own scripts. Three environment defects were encountered and worked around without editing source:

1. `scripts/demo/setup-demo-db.ps1` sets `ConnectionStrings__Default`, but the EF design-time factory reads `DENTALLAB_DESIGN_CONNECTION`. The script's `dotnet ef database update` therefore targeted the design database, not `DentalLabOs_Demo`. The Demo database was migrated explicitly with `DENTALLAB_DESIGN_CONNECTION` set to `DentalLabOs_Demo` (additive, isolated).
2. `src/DentalLab.Api/bin/Debug/net10.0/dev-inbox` was a stale junction to a deleted temp directory, which crashed API startup. The target directory was created; no source was changed.
3. `scripts/demo/seed-demo-data.ps1` has two idempotency/ordering bugs: it reads confirmation/invitation files before the delivery worker has written them, and its `As-Items` helper wraps arrays in a way that makes `$techRole` the entire role list. A temporary copy outside the repository was used to finish the seed. The original scripts were not modified. The seed also completes `DEMO-1006` before a final inspection, so the scripted shipment step can never pass the new quality-release rule; the shipment was completed on `DEMO-1005` instead, through the real API. These are Demo-script defects, not product UI defects, but they make the documented one-command Demo setup falsely “ready”.

---

## 11. Priority recommendations

### P0 — fix before any public campaign

1. Fix the Studio `OrbitControls` render loop and replace the raw error message with a calm, recoverable state.
2. Remove every English action/sentence from Persian case detail, quality traceability, quality release, and control tower; localize check keys and source labels or present them as intentional codes with a Persian label.
3. Fix mobile dental-chart overflow with a clear two-arch layout or an explicit pan affordance and a textual alternative.
4. Replace the stale “DentalLab OS” product-gallery screenshots with current Morvariz captures.

### P1 — fix before a sales demo

5. Reconcile the home “needs action” count with the operational cards.
6. Collapse the new-case/new-clinic forms behind a primary action; show the list first.
7. Make mobile chip/tab rows wrap or expose a visible horizontal scroll affordance.
8. Move the mobile sign-in form above the decorative stage (or reduce the stage to a compact header).
9. Fix the seed-data mojibake and the Demo script ordering/encoding defects.

### P2 — polish

10. Replace raw UUID inputs with case search/select.
11. Hide technical metadata (`on-request`, `ct-metrics-v1`, source IDs) behind an “audit details” disclosure.
12. Give the header preference cluster labels or move it into the account menu.
13. Add representative work to the production board or design a deliberate empty-board state.
14. Verify keyboard focus order and screen-reader text for the dental chart.

---

## 12. Honest conclusion

The product has a real point of view and several screens that are genuinely worth showing. It should be marketed as **a careful, auditable dental-laboratory system**, not as a fully autonomous AI platform or a complete CAD engine. The current build is strong enough for a curated product-story package, but it is not yet strong enough for an unrestricted “finished product” campaign. Fixing the Studio crash and the Persian/mobile leaks would change the verdict substantially.
