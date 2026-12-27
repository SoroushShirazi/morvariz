# 05 — Dental Laboratory Accuracy Audit (Agent 05/20)

**Role:** Dental Laboratory Specialist, with authority to reject technically
inaccurate material. **Scope read:** `docs/creative-redesign/EXECUTION-PLAN.md`
(1–51); `README.md` “What it covers” (16–37); `docs/features/feature-01` …
`feature-10` (skimmed, headings + rules/boundaries) and
`docs/product-expansion/implementation-status.md` (1–62); all 18 episodes in
`Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs`
(episodes 001–008) and `case-room-data-extra.cjs` (009–018), plus motif and
evidence visuals in `compose-case-room.cjs` (310–570 motifs, 591–663 evidence
visuals). Spot code checks were made only where a slide-8/caption claim needed
ground truth (Dispatch, Finance, Equipment, CaseDetail design approvals,
i18n). No product facts beyond those files are asserted.

**Verdict key:** `SUPPORTED` = workflow + terminology + capability claim match
README/feature/code evidence. `SOFTEN` = story principle is sound but the
wording asserts a specific Morvariz behaviour that is unverified — reword to
the principle (exact replacement given). `FALSE` = contradicted by evidence or
by dental-lab reality — do not publish as written (exact replacement given).
Episode verdict = highest-severity item in that episode.

## Capability baseline (what may be claimed)

| Claim area | Evidence | Status |
|---|---|---|
| One case record, intake→delivery | `README.md:7,11-14` | SUPPORTED |
| Prescription intake, amendments as new immutable revisions, prior snapshot preserved | `docs/features/feature-03-smart-prescription-builder.md:57,125-129`; templates/shade lookups org-configurable `:53-55` | SUPPORTED |
| File versions immutable, `v{n}` badges; design approvals bind exact file versions, pin is explicit never automatic | `implementation-status.md:43` (Module 01), `frontend/src/pages/CaseDetail.tsx:2338-2339` | SUPPORTED |
| Clinic-visible case collaboration with attachments; internal messages blind-404 to clinic | `implementation-status.md:44` (Module 02) | SUPPORTED |
| Case 360 is a **read-only composition** over owning modules; portal strips internal data/identities | `docs/features/feature-04-case-360-workspace.md:28-33,74`; `implementation-status.md:46` | SUPPORTED — so “everything stored *on* the case” must be worded as linked/composed, not literally one table |
| Release readiness enforces design approval, task completion, NCR/CAPA/effectiveness, holds; dispatch re-checks gates | `docs/features/feature-07-advanced-quality-plans.md:13,27-28` | SUPPORTED |
| Conditional acceptance exists but requires policy + `quality.release`/`quality.override`, non-critical failures, valid future expiry | `feature-07…md:26,67` | SUPPORTED only with those conditions named |
| CAPA: problem ≠ proposed cause ≠ verified root cause ≠ completed action ≠ effective action; `Effective` can never be manually forced | `docs/features/feature-08-capa-root-cause-analysis.md:12,20-23,41-44` | SUPPORTED — and it forbids calling a story chain a “root cause” |
| Costing keeps estimated / actual / invoiced / paid / outstanding separate; labour entries carry a rework flag; materials valued from recorded lot costs | `docs/features/feature-09-job-costing-profitability.md:12,21,33,44` | SUPPORTED |
| Inventory: `StockMovements` = quantity authority, `Reservations` = allocation authority, FEFO/FIFO/specific-batch, lot↔case traceability, never fabricated | `docs/features/feature-10-advanced-inventory-traceability.md:10-12,19,21,38-43` | SUPPORTED |
| Equipment: availability derived from status/calibration/downtime (“not a certification”); calibration records with due/overdue/failed states; OutOfService status | `src/DentalLab.Application/Equipment/EquipmentCenterService.cs:43,183-197`; `EquipmentService.cs:115-117`; `feature-05…md:15-16` | SUPPORTED (baseline code). Expansion Module 12 is `NOT STARTED` (`implementation-status.md:54`) — do not claim expansion-level lifecycle features |
| Shipment lifecycle is exactly `Draft → Ready → HandedOver → Delivered`, terminal `Failed/Returned`; methods `Pickup/HandDelivery/CourierManual`; `TrackingRef` is operator-entered, **never a live carrier state** | `src/DentalLab.Domain/Dispatch/Shipment.cs:5-7,11-26,40-41`; `frontend/src/pages/Shipments.tsx:49-56` | SUPPORTED — contradicts episode 006 (see REJECT R1) |
| Cash forecast is read-only over live receivables, “never a guaranteed balance”, eligible-only, no outflows | `frontend/src/pages/Finance.tsx:1-3` | SUPPORTED with that scope |
| Price lists (effective-dated) and commercial contracts with pricing precedence exist in baseline code | `src/DentalLab.Domain/Catalog/Catalog.cs:1,25-38`; `src/DentalLab.Domain/Commercial/Commercial.cs:32,84` | SUPPORTED as existence; automatic invoice-to-agreement matching is **unverified** (expansion Module 14 `NOT STARTED`, `implementation-status.md:56`) |
| Modules 01–10 `COMPLETE/PASS`; Modules 11–20 `NOT STARTED` | `implementation-status.md:14-35,43-62` | Any slide-8 claim resting on Modules 11–20 (procurement, equipment lifecycle, smart dispatch, pricing workflow, advanced finance) must be softened to baseline behaviour or principle |

## Global findings (apply to all 18)

- **G1 — Slide 5 “نقشهٔ علت” is not a root-cause analysis (SOFTEN, all episodes).**
  Every episode’s slide 5 presents a four-node linear chain as the cause
  (`root.kicker: 'نقشهٔ علت'`, e.g. `case-room-data.cjs:60,182,308`). Morvariz
  CAPA requires investigation, evidence, independently verified root causes,
  and separate effectiveness verification (`feature-08…md:12,20,41-44`).
  A story chain is a *sequence of events*, not a verified cause, and no episode
  mentions containment, corrective action, or effectiveness — correctly so,
  because none is depicted. **Exact replacement (all episodes):**
  kicker `نقشهٔ علت` → `زنجیرهٔ اتفاق`; add to slide 5 or caption:
  «این زنجیره علت ریشه‌ای تأییدشده نیست؛ فقط مسیر اتفاق تا خطا را نشان می‌دهد.»
  EN: “This chain is not a verified root cause; it only shows how the error unfolded.”
- **G2 — “نسخه” conflates three distinct Morvariz objects (SOFTEN, 001/016/017).**
  (a) prescription submission revision (immutable snapshot, `feature-03:57,125-129`),
  (b) file/asset version `v{n}` (`implementation-status.md:43`),
  (c) design-approval pin (explicit, never automatic, `CaseDetail.tsx:2338-2339`).
  Slides must say which object they mean; never imply one generic “activate
  version” switch broadcasts shade/form values to the production queue.
- **G3 — Terminology alignment.** Dental-lab terms in the scripts vs product FA UI:
  - قالب — in product UI قالب = template/format (قالب کیفیت, قالب فایل); in lab
    slang قالب‌گیری = impression. Ambiguity is load-bearing in episode 002.
  - اسکن — SUPPORTED (اسکنر/اسکن مدل in product).
  - لات — industry-correct loanword; product FA uses «شماره دسته»
    (`frontend/src/i18n/advancedInventoryStrings.ts:872`) and lot/reservation
    concepts (`:916` رزروشده). Prefer «دسته (لات)» on first mention per episode.
  - رزرو — SUPPORTED (رزروها/رزرو شده).
  - ترخیص — correct lab term for quality release; product FA label
    `qc_release: 'انتشار'` (`frontend/src/i18n/strings.ts:8689`) is a
    mistranslation and must **not** be copied into lab-facing copy.
  - مغایرت — SUPPORTED for NCR (`qc_ncrs: 'مغایرت‌ها'`, `strings.ts:8597`);
    formal synonym عدم انطباق also used by product. A pending review
    (RequiresReview/Incomplete) is **not** yet a مغایرت/NCR — episode 005 must
    keep the distinction (see 005-A).
  - اقدام اصلاحی / اثربخشی — SUPPORTED terms
    (`frontend/src/i18n/capaStrings.ts:707,799,1137`), and episodes rightly do
    not claim them. Do not upgrade any episode’s lesson into a corrective
    action or an effectiveness claim.
  - پرداخت — ambiguous: polishing/finishing at the bench vs payment to finance.
    Episode 004 uses it for finishing; spell out «پرداخت و پرداخت‌کاری نهایی
    (فینیش)» → better: «دوباره ساخته شد» (see 004-C).
  - تحویل — delivery to clinic (006) vs shift handover (015) vs carrier handover
    `HandedOver` (006). Always qualify.
- **G4 — Motifs are schematics, not anatomy or instruments.** The renderer marks
  covers «سند مصور · دادهٔ نمایشی» (`compose-case-room.cjs:680`) and every slide
  «دادهٔ نمایشی · سناریوی ساختگی» (`:587`). That disclaimer must also cover the
  arch/shade/machine drawings specifically; alt-text/caption wording in the
  annex below is mandatory where a motif could be read literally.

---

## Per-episode audit

### CR-001 — version (data `case-room-data.cjs:7-127`, motif `compose:319-334`) — **SOFTEN**
- Workflow ✓: shade (A1→A2) + edge-form change by voice note/phone, production
  still on V1, rework follows. Plausible and well told.
- Capability: amendment-as-prescription-revision with prior snapshot preserved
  is SUPPORTED (`feature-03:125-129`). But slide 8 rows 3–4 claim a generic
  activation broadcast: «نسخهٔ ۲ ثبت و فعال شد» / «فقط نسخهٔ فعال دیده می‌شود»
  (`:93-94`) — no such single switch is evidenced (G2).
  - **001-A (SOFTEN, slide 8):** replace rows 3–4 text with
    «تغییر روی پرونده ثبت شد؛ نسخهٔ قبلی هم کنارش ماند» and
    «تولید از همان پرونده می‌خواند؛ سابقهٔ تغییر هم معلوم است».
  - **001-B (SOFTEN, caption):** replace «در Morvariz هر تغییر روی همان پرونده
    ثبت می‌شود تا همه یک نسخه را ببینند» with «در Morvariz تغییر سفارش به‌صورت
    اصلاحیهٔ ثبت‌شده روی همان پرونده می‌ماند و نسخهٔ قبلی پاک نمی‌شود؛ پس
    معلوم است تولید باید روی کدام تغییر کار کند.»
- Motif (stacked sheets, V2 badge): schematic, SUPPORTED; no anatomy claim.
- Terminology: «فرم لبهٔ تیزتر» is acceptable bench language for incisal/edge
  form; keep, but do not present shade+edge as one system field.

### CR-002 — impression/scan (data `:130-251`, motif arch `:335-345`, evidence scan `:607-617`) — **FALSE (title) + SOFTEN**
- **002-A (FALSE, title/bench):** cover title «قالب برگشتی» (`:138`) and bench
  «قبل از شروع با اسکن یا قالب» (`:224`) mislabel the story. The defect is an
  incomplete **scan** (missing arch coverage, `:139,147,159-160`), not a returned
  physical impression; a returned قالب would trigger impression retake workflow,
  not a scan-file queue. **Exact replacement:** coverTitle → «اسکن ناقص» (+ hook
  unchanged in substance); bench title → «قبل از شروع با اسکن، این چهار خط را چک کن.»
  If قالب must remain for analogue labs, split the check explicitly:
  «برای اسکن: کامل‌بودن پوشش قوس و لبه‌ها. برای قالب فیزیکی: کشش، حباب و
  کامل‌بودن اثر قالب بررسی شود» — never use one checklist for both.
- **002-B (SOFTEN, slide 8):** «آزادسازی تولید به پاسخ گره می‌خورد» (`:213`) and
  row «فقط پس از پاسخ آزاد شد» (`:218`) assert a system-enforced production gate.
  Evidenced product behaviour: clinic-visible questions/answers and attachments
  on the case (Module 02), prescription amendment with new uploads
  (`feature-03:125-129`), and holds that can block work — but no evidenced
  automatic “scan question blocks fabrication start” gate. **Replacement:**
  statement → «سؤال و پاسخ کنار همان پرونده می‌مانند؛ تا پاسخ نیاید، تولید با
  همان فایل ناقص شروع نمی‌کند.»; row 4 → «تولید تا رسیدن اسکن اصلاح‌شده صبر کرد».
  Caption sentence «تا تولید بی‌دلیل شروع نشود» is acceptable as principle if
  read with this replacement; soften to «تا شروع تولید روی حدس لازم نباشد».
- Motif/geometry (arch): the accent dashed segment + magnifier circle at the
  lower-left (`compose:340-342`; evidence `:612-614`) correctly *schematises* a
  missing-coverage zone. But the motif also draws **8 tooth-like circles**
  (`compose:339`, angles 205°+i·18.5°) along the arch — a full arch has up to 16
  teeth; “8” teaches a wrong count if read literally.
  - **002-C (SOFTEN, motif):** alt/caption must read «شماتیک قوس ــ تعداد
    دایره‌ها تعداد دندان نیست؛ ناحیهٔ ناقص با خط‌چین مشخص شده است.» Preferably
    remove tooth circles or scatter them irregularly so no count is implied.
- Cost/rule/bench principles ✓. «در انتظار پاسخ» as an explicit status is good
  practice; keep as principle, not as a named product state.

### CR-003 — urgent order (data `:254-377`, motif clock `:346-361`) — **SOFTEN**
- Workflow ✓: incomplete urgent intake (no approved version, “همان قبلی” shade,
  unanswered file questions, anonymous recipient) → mid-production changes.
- Capability: structured prescription submission does validate required fields
  and returns field-level 422s (`feature-03` via `implementation-status.md:45`),
  and scheduling has priority policies (Module 05). But slide 8’s hard gate —
  «سفارش فوری فقط وقتی وارد اولویت می‌شود که اطلاعات لازمش روی پرونده کامل
  باشد» (`:339`) / «اولویت فوری برای ورودی کامل آزاد شد» (`:343`) — is **unverified**:
  no evidenced rule that urgent priority unlocks only on complete intake.
  - **003-A (SOFTEN, slide 8 + caption):** statement → «در این پرونده، سفارش
    فوری تا کامل‌شدن اطلاعاتش صبر می‌کند؛ فوریت روی پرونده ثبت می‌شود، حدس نه.»
    row 3 → «ورودی کامل شد؛ کار فوری در صف جلو آمد». Caption EN/FA equivalents
    must drop “only opens when intake is complete” as a product gate.
- **003-B (SOFTEN, delivery sequencing):** row 4 «مسئول، روش و زمان ثبت شد»
  (`:344`) at 18:05 (intake evening) mis-sequences dispatch: shipment method is
  recorded at HandedOver and receiver at Delivered
  (`src/DentalLab.Application/Dispatch/ShipmentService.cs:146-152,166-170`).
  **Replacement:** row 4 → «تحویل‌گیرنده و روش ارسال برای زمان ارسال یادداشت شد»
  (a note, not the shipment record); or move the row after production.
- Clock geometry ✓ SUPPORTED: `parseSceneTime` (`compose:312-316`) computes
  minute×6° and hour%12×30+minute×0.5° correctly; 17:50 → minute 300°, hour 175°.
  Scene clock hands lengths also follow convention (minute longer, `compose:119-121`).

### CR-004 — shade (data `:380-503`, motif shades `:362-376`, evidence `:619-622`) — **SOFTEN**
- Workflow ✓: A2 code on a slip, reference photo only in a personal gallery,
  warm-light photo, remake dispute. Shade code + reference image + lighting
  context + recorded approval is correct lab practice.
- Capability: org-configurable shade lookups and case attachments are SUPPORTED
  (`feature-03:55`; Module 02 attachments). A shade-specific “final approval”
  gate bound to the shade value is not evidenced; approvals evidenced are case
  collaboration / design approvals bound to file versions (G2).
  - **004-A (SOFTEN, slide 8):** row 4 «تأیید نهایی ثبت شد» (`:470`) →
    «تأیید رنگ روی همان پرونده ثبت شد» and statement keep conditional
    («اگر روی پرونده بود…», `:465`, already conditional ✓). Caption «در
    Morvariz این سه کنار هم روی یک پرونده می‌مانند» is SUPPORTED as attachment
    practice; keep.
- **004-B (SOFTEN, motif — reject literal reading):** five tabs A1 A2 A3 B1 B2
  with monotonic hex gradient (`compose:364,621`) falsely imply one lightness
  scale across A and B hue families and present invented colours as tab colours.
  **Replacement handling:** caption/alt must state «رنگ تب‌ها شماتیک است؛ رنگ
  واقعی شی‌ت‌رنگ به سیستم رنگ، نور و متریال بستگی دارد و این تصویر راهنمای
  انتخاب رنگ نیست.» Never use these hexes as shade guidance in any derivative.
- **004-C (SOFTEN, terminology):** «پروتز دوباره رنگ و پرداخت شد» (`:450`) —
  پرداخت reads as “payment” to lay readers. **Replacement:** «پروتز دوباره
  ساخته شد» (and delete «پرداخت دوباره» in caption `:492` → «ساخت دوباره»).
- Evidence row «نور عکس: زیر لامپ گرم» (`:411`) ✓ — lighting context matters; keep.

### CR-005 — release with warning (data `:506-627`, motif release `:377-390`, evidence gauge `:624-634`) — **SOFTEN (near-REJECT as written)**
- Workflow principle ✓ (record the decision; don’t hide the warning), but the
  episode never defines «هشدار تولید» (`:536,565`) and omits every condition
  Morvariz attaches to releasing with an open item: decision outcomes are
  Pass/Fail/Incomplete/RequiresReview/NotApplicable (`feature-07:24`);
  conditional acceptance needs `quality.release`/`quality.override`, eligible
  **non-critical** failures, future expiry, and both plan+org policy
  (`feature-07:26,67`); open NCR/holds block even dispatch after an approved
  release (`feature-07:28`). Slide 8 lets مسئول کیفیت simply declare «آماده با
  هشدار» (`:593`) — as a product claim that is incomplete to the point of being
  misleading.
  - **005-A (SOFTEN, slide 8 statement+rows):** statement → «در Morvariz ترخیص
    مشروط فقط با تصمیم ثبت‌شدهٔ مسئول مجاز، دلیل روشن و تاریخ انقضای مشخص
    انجام می‌شود؛ هشدار باز روی تصمیم می‌ماند.»
    Row 2 → «مدیر فنی: هشدار باز علامت خورد؛ علت و شدت مشخص شد».
    Row 3 → «پذیرش مشروط ثبت شد: دلیل، تصمیم‌گیرنده و انقضا روی پرونده ماند».
  - **005-B (SOFTEN, terminology):** replace every bare «هشدار تولید» with the
    precise state being depicted, e.g. «بازبینی تکمیلی باز است (RequiresReview)»
    or «یک مورد عدم انطباق غیربحرانی باز است و پذیرش مشروط دارد». If it is an
    NCR/hold, the caption must add: «با مغایرت باز، ارسال تا رفع گیت کیفیت انجام
    نمی‌شود» (`feature-07:28`).
  - **005-C (SOFTEN, caption/rule):** rule point «هشدار باقی‌مانده روی تصمیم
    بماند، حتی اگر تحویل فوری باشد» (`:583`) → add expiry/authority:
    «…بماند؛ ترخیص مشروط باید دلیل، تصمیم‌گیرندهٔ مجاز و تاریخ انقضا داشته باشد.»
- Motif: gauge «۷/۸ بررسی‌شده» (`compose:381,629`) implies percentage-scored
  readiness. Product gates are mandatory-stage gates, not 87.5% scores.
  - **005-D (SOFTEN, motif):** alt must read «گیج شماتیک است؛ آمادگی ترخیص
    درصدی نیست ــ مراحل اجباری یا کامل‌اند یا نیستند.» Prefer replacing ۷/۸
    with a checklist motif in the redesign.
- Bench card ✓ as principle once 005-A conditions are added to slide 8.

### CR-006 — dispatch/delivery (data `:630-753`, motif parcel `:391-406`, evidence shipping `:644-651`) — **FALSE**
- **006-A (FALSE, lifecycle — REJECT R1):** rule/caption/motif define the cycle
  as «پیش‌نویس، آماده، در مسیر، تحویل‌شده» (`:682,707`; caption `:742`;
  `compose:646-649`). Product lifecycle is `Draft → Ready → HandedOver →
  Delivered` (+ terminal `Failed/Returned`) (`Shipment.cs:11-19`;
  `Shipments.tsx:49-56`). «در مسیر» collapses HandedOver (handed to
  courier/driver) into an in-transit state Morvariz does not have, and omits
  HandedOver entirely. **Exact replacements:**
  - compare note → «پیش‌نویس، آماده، تحویل به حامل، تحویل‌شده؛ به‌اضافهٔ برگشت یا ناموفق.»
  - rule «چرخه» → «وضعیت ارسال حرکت کند: پیش‌نویس، آماده، تحویل به پیک/حامل، تحویل‌شده.»
  - evidence visual steps → `پیش‌نویس | آماده | تحویل به حامل؟ | تحویل`
  - slide 8 row 3 tag `در مسیر` → `تحویل به حامل`; text «روش ارسال و کد رهگیری
    ثبت شد» keep only with 006-B.
- **006-B (FALSE if read as live tracking — REJECT R1b):** «کد رهگیری» throughout
  (`:660,677,719,729`) implies carrier tracking. Product `TrackingRef` is an
  operator-entered manual reference, “never a live carrier state”
  (`Shipment.cs:5-7,40-41`); methods are only Pickup/HandDelivery/CourierManual
  (`Shipment.cs:23-25`). The episode’s courier-with-code scene is therefore
  allowed only as *manual* tracking. **Exact replacement (caption):** «کد رهگیری
  در Morvariz مرجع دستیِ ثبت‌شده توسط اپراتور است، نه رهگیری زندهٔ شرکت پیک.»
  Slide 8 footer «پرونده تا تحویل ثبت‌شده بسته نمی‌شود» (`:722`) → «تا دریافت
  با نام گیرنده ثبت نشود، ارسال تحویل‌شده حساب نمی‌شود.» (receiver name is
  required at Delivered, `ShipmentService.cs:166-170` ✓).
- Also distinguish shipment number (SHP-…, `Shipment.cs:32-33`) from
  TrackingRef when «کدی» is mentioned on the cover (`:639`): replacement hook
  wording «نه شمارهٔ ارسال، نه روش، نه نامی» is more accurate.
- Otherwise SUPPORTED: shipment linked to case (`Shipment.cs:34`), Failed/
  Returned as recorded exceptions ✓ (once relabelled per 006-A).

### CR-007 — invoice (data `:756-877`, motif ledger `:407-421`) — **SOFTEN (minor); core SUPPORTED**
- Workflow/capability core ✓: issued invoice vs personal-sheet balance,
  partial payment on the invoice, forecast kept separate from definite balance.
  Product forecast is over live receivables and explicitly not a guaranteed
  balance, eligible-only, no outflows (`Finance.tsx:1-3`); invoiced/paid/
  outstanding stay separate (`feature-09:44`); draft invoices never returned
  to clinics (`feature-01:43-46`).
  - **007-A (SOFTEN, scope of «پیش‌بینی نقد»):** slide 8/caption must not imply
    full cash-flow forecasting. **Replacement (caption):** «پیش‌بینی دریافت از
    صورت‌حساب‌های صادرشده» for «پیش‌بینی نقد», and add boundary sentence:
    «این پیش‌بینی فقط دریافت‌های پیش‌بینی‌شده را نشان می‌دهد؛ پرداخت‌های
    خروجی در آن نیست و ماندهٔ قطعی حساب نمی‌شود.»
- Motif ledger with «مانده؟» ✓ schematic. Bench/rule ✓.

### CR-008 — stock/reservation (data `:880-1001`, motif shelf `:422-437`) — **SUPPORTED**
- Workflow ✓ (zirconia block physically present but lot/reservation unrecorded;
  urgent job blocked or second block opened wastefully).
- Capability ✓✓: receipt→lot, reservation per case, issue with owner/time, and
  lot↔case traceability are exactly Module 10 (`feature-10:19,21,42-43`).
  Slide 8 rows (`:965-968`) match reservation/issue facts; omission of
  FEFO/expiry policy is a simplification, not an error.
- Terminology advisory (G3): first mention «شمارهٔ دسته (لات)» to match product
  FA «شماره دسته» (`advancedInventoryStrings.ts:872`); «رزرو» ✓.
- Motif shelf with LOT/ZR boxes and «رزرو؟» dashed box ✓ schematic; ZR =
  zirconia abbreviation acceptable, do not label it a specific brand/blank size.

### CR-009 — equipment/calibration (data extra `:7-131`, motif machine `:438-451`) — **SOFTEN**
- Workflow ✓ in principle: mill faults/shuts down; service date only on a label;
  dependent jobs unknown. Baseline product does record calibrations
  (approved/passed/failed/overdue/due-soon), derived availability, and
  OutOfService (`EquipmentCenterService.cs:43,183-197`; `EquipmentService.cs:115-117`).
  - **009-A (SOFTEN, dependency claim):** slide 8 row «کارهای وابسته علامت
    خوردند» (`:97`) and caption EN “dependent workcells are visible together”
    assert an auto-flagging behaviour not evidenced; equipment is linked to
    workcells and tasks exist in queues/planning (Module 05), but no evidenced
    automatic dependent-case marking on outage. **Replacement:** row →
    «از صف تولید و کارت دستگاه معلوم شد کدام کارها منتظر این دستگاه‌اند»;
    statement → «وضعیت دستگاه، کالیبراسیون و صفِ وابسته کنار هم دیده می‌شوند تا
    توقف قابل پیگیری باشد.»
  - **009-B (SOFTEN, calibration conflation):** scene/caption imply overdue
    calibration *caused* the power-on shutdown (`:22,120`). Overdue required
    calibration affects derived availability/eligibility; it is not evidenced as
    a machine interlock. **Replacement (scene lead):** «میلینگ روشن می‌شود، خطا
    می‌دهد و خاموش می‌شود. آخرین کالیبراسیون هم گذشته است؛ معلوم نیست کدام
    سفارش‌ها منتظر همین دستگاه‌اند؛ جواب بین دو نفر پخش است.» (fault and overdue
    calibration as coexisting facts, not proven cause/effect.)
- **009-C (SOFTEN, motif — reject literal machine reading):** the drawing is a
  generic cabinet with a clock-like dial and a diagonal wrench (`compose:440-448`)
  — no spindle, tool changer, blank holder, or axes; the dial suggests a timer,
  not calibration state. **Handling:** alt/caption must read «دستگاه ــ شماتیک؛
  تصویر میلینگ دندان‌پزشکی نیست.» In the redesign, redraw with spindle/tool/
  blank-holder cues or keep deliberately generic with that disclaimer.
- Rule/bench ✓ as principles (status, service/calibration date, return owner).

### CR-010 — price after delivery (data extra `:134-256`, motif tag `:452-464`) — **SOFTEN**
- Workflow ✓: base price in a personal message; material-change and rush lines
  disputed at invoice.
- Capability: price lists + clinic/contract pricing precedence exist
  (`Catalog.cs:25-38`; `Commercial.cs:84`), and case-line snapshot prices feed
  costing revenue (`feature-09:44`). But slide 8’s «فاکتور با ردیف‌های قابل
  تطبیق صادر شد» as an enforced match to the agreement (`:223`), and a standard
  rush-fee line, are **unverified**; expansion Module 14 (pricing workflow) is
  `NOT STARTED` (`implementation-status.md:56`).
  - **010-A (SOFTEN, slide 8 + caption):** statement → «قیمت پایه از فهرست قیمت
    یا قرارداد روی پرونده می‌آید و تغییرها پیش از شروع تأیید می‌شوند؛ آن‌وقت
    فاکتور را راحت‌تر می‌توان با توافق تطبیق داد.» Row 4 → «فاکتور بر اساس
    همان ردیف‌های توافق‌شده صادر شد». Caption «در Morvariz قرارداد، قیمت و
    تغییرهای تأییدشده کنار همان پرونده می‌مانند تا فاکتور قابل تطبیق باشد»
    keep only with “قابل تطبیق” as human checkability, not system enforcement.

### CR-011 — uncounted rework (data extra `:259-381`, motif loop `:465-477`) — **SOFTEN**
- Workflow ✓: three remakes (verbal change / bad file / unknown cause) with no
  time/material record; hidden cost eats margin.
- Capability: labour rework flag, material valuation from lot issues, and
  rework-cost analytics are SUPPORTED (`feature-09:21,33,60`); NCR-driven
  rework tasks exist (`feature-07:27`). But a structured costing field literally
  named “علت دوباره‌کاری با دستهٔ مشخص” (`:336`) is not evidenced, and not every
  remake is an NCR/rework task — verbal-change and bad-file remakes here are
  intake defects, not inspection failures.
  - **011-A (SOFTEN, slide 8 rows 1–2):** row 1 → «برگشت کار ثبت شد؛ علت در
    توضیح کار نوشته شد»; row 2 keep «زمان اضافه روی مرحله ثبت شد» only as
    labour capture. Rule point «علت» → «علت دوباره‌کاری به‌صورت روشن روی کار
    ثبت شود» (drop «با دستهٔ مشخص» as a system taxonomy claim).
  - **011-B (SOFTEN, terminology):** caption must not equate دوباره‌کاری with
    corrective action. Add: «هر دوباره‌کاری لزوماً مغایرت ثبت‌شده نیست؛ اگر از
    بازرسی ناموفق بیاید، در قالب مغایرت و تسک بازسازی پیگیری می‌شود.»
- Motif loop ✓ schematic.

### CR-012 — stock count (data extra `:384-506`, motif tally `:478-491`) — **SUPPORTED** (one wording fix)
- Workflow/capability ✓: physical count matching system while lot→case
  consumption is untraceable; Module 10 reconciliation + bidirectional
  lot↔case traceability (`feature-10:21-22,46`) directly support slide 8.
- **012-A (SOFTEN minor, rule point 3):** «نه فقط سالانه» (`:463`) contradicts
  the month-end story. **Replacement:** «عدد شمارش با رزرو و مصرف روزانه مقایسه
  شود، نه فقط در شمارش دوره‌ای.»
- Terminology advisory as 008 (دسته/لات). Cost claim «اختلاف همیشه دزدی نیست»
  (`:453,495`) ✓ responsible wording; keep.

### CR-013 — new technician (data extra `:509-631`, motif notes `:492-501`) — **SUPPORTED**
- Workflow ✓. Capability ✓ staff-side: Case 360 read-only timeline/files across
  modules (`feature-04:28-33,74`), collaboration history (Module 02). Slide 8
  («آخرین تصمیم و تأییدکننده‌اش را دید», `:596`) is within staff visibility;
  note portal timelines strip staff identities (`implementation-status.md:46`) —
  episode is lab-internal, so no change needed. Knowledge-management framing ✓;
  do not upgrade to “knowledge assistant” claims (not depicted).

### CR-014 — clinic status enquiry (data extra `:634-757`, motif phone `:502-511`) — **SOFTEN**
- Workflow ✓ including design approval as a stage: release readiness enforces
  design approval (`feature-07:13`) and approvals bind file versions
  (`CaseDetail.tsx:2338-2339`). Evidence steps «ثبت سفارش، تأیید طرح، در تولید،
  آمادهٔ تحویل» (`:662`) are a fair simplification.
- **014-A (SOFTEN, portal visibility of estimate):** slide 8 rows imply the
  clinic reads stage + delivery estimate directly (`:722-724`). Portal exists
  (Module 01) but portal views strip internal data (`feature-04` via
  `implementation-status.md:46`), and a portal-visible delivery-estimate field
  is unverified. **Replacement:** row 2 → «برآورد تحویل روی پرونده ثبت شد
  (داخلی)»; row 3 → «کلینیک وضعیت پرونده را در پورتال دید و سؤال را همان‌جا
  مطرح کرد»; statement keep «همکاری با کلینیک روی همان پرونده قابل پیگیری است».
  Caption EN should drop any implication that internal stage names/estimates are
  clinic-visible verbatim.

### CR-015 — shift handoff (data extra `:760-882`, motif shift `:512-525`) — **SOFTEN**
- Workflow ✓: unfinished work, pending-approval item, ambiguous verbal handover.
- Capability: shared task queue/status and workforce shifts exist (Modules 05/06),
  but a formal shift-handoff record/artifact is unverified. Slide 8 «صف کار و
  وضعیت هر مرحله مشترک است» (`:844`) is SUPPORTED as principle; the implied
  handoff workflow is not a named product feature.
  - **015-A (SOFTEN, slide 8):** statement → «صف کار مشترک است؛ شیفت عوض می‌شود
    ولی وضعیت و قدم بعدیِ هر کار روی پرونده می‌ماند.» (principle, no handoff
    module claim.) Caption «در Morvariz صف و وضعیت کارها مشترک است» ✓ keep.
- Terminology: qualify تحویل as «تحویل شیفت» everywhere (already mostly done);
  never bare «تحویل» where delivery could be read. Clock geometry ✓ (same
  `parseSceneTime` correctness as 003).

### CR-016 — signature/approval (data extra `:885-1007`, motif sign `:526-541`) — **SOFTEN**
- Workflow ✓ and well aimed: unnamed/undated signature, approval not bound to a
  version, unauthorised change enters production.
- Capability: design approvals bind exact file versions with actor+timestamp and
  immutable history (`CaseDetail.tsx:2338-2349`); pinning is explicit — approving
  never pins (`:2339`). Slide 8 row 4 «تغییر جدید تا تأیید تازه متوقف ماند»
  (`:974`) asserts an automatic production stop not evidenced as automatic.
  - **016-A (SOFTEN, slide 8 row 4 + statement):** row → «تغییر تازه روی نسخهٔ
    پین‌شده نمی‌نشیند؛ تأیید تازه لازم دارد». Statement keep
    («هر تأیید به همان نسخه و زمان وصل است…») ✓. Caption «هر تغییر بعدی باید
    تأیید تازه بگیرد» ✓ keep as approval principle.
- Motif (form + pen scribble + check circle) ✓ schematic; scribble must not be
  presented as a wet-signature feature — product approval is a recorded decision.

### CR-017 — files on phones (data extra `:1010-1132`, motif filephone `:542-558`) — **SOFTEN (minor)**
- Workflow/capability ✓: shade photo/scan/form scattered across personal
  channels; case attachments + versioned files + staged prescription uploads
  supported (Modules 01–03).
  - **017-A (SOFTEN, absoluteness):** slide 8 row 4 «فقط نسخهٔ فعال و
    پیوست‌هایش را دید» (`:1099`) — staff history versions remain viewable;
    “only active” overstates. **Replacement:** «نسخهٔ فعال و پیوست‌هایش را از
    همان پرونده دید؛ سابقهٔ نسخه‌ها هم کنارش ماند.»
- Motif (phone photo + folder) ✓ schematic; no anatomy claim.

### CR-018 — finale/one record (data extra `:1135-1262`, motif record `:559-570`) — **SUPPORTED principle / SOFTEN wording**
- Headline claim is verbatim product positioning: “One auditable case record …
  from prescription intake to delivery” (`README.md:7,11-14`) ✓.
  - **018-A (SOFTEN, literal storage):** «همهٔ تصمیم‌هایش را روی خودش نگه
    می‌دارد» (`:1223`) / caption «همهٔ تصمیم‌ها، فایل‌ها، وضعیت‌ها و تأییدها روی
    همان کار می‌مانند» literalise what is a read-only composition over linked
    owning modules (`feature-04:28-33`). **Replacement:** «یک پرونده از پذیرش تا
    تحویل، تصمیم‌ها و فایل‌هایش را کنار هم نشان می‌دهد ــ هر بخش از ماژول خودش
    خوانده می‌شود.» Row 4 (delivery+finance on same case, `:1228`) is SUPPORTED
    as linkage (shipment CaseId, finance facts per case `feature-09:33`), keep.
- Minor internal inconsistency: evidence steps list 4 stages (`:1163`) while
  rows list 6 (`:1165-1170`) — align counts in redesign (editorial, not dental).

---

## Motif annex — geometry/anatomy rulings

| Motif (compose lines) | Ruling |
|---|---|
| arch `:335-345` + evidence scan `:607-617` | **SOFTEN** (002-C). Dashed missing-coverage zone ✓; 8 circles must not teach tooth count. Disclaimer mandatory. |
| shades `:362-376`, `:619-622` | **SOFTEN** (004-B). Invented monotonic A→B gradient is not a shade guide; never reproduce as colour reference. |
| clock `:346-361`, shift `:512-525`, scene clock `:119-121,707` | **SUPPORTED.** `parseSceneTime:312-316` math correct (minute×6°, hour wraps %12 with minute drift); hand lengths follow convention. Decorative weekday ticks fine. |
| machine `:438-451` | **SOFTEN** (009-C). Generic cabinet + clock dial + wrench ≠ milling machine; dial must not be read as calibration gauge. Disclaimer or redraw (spindle/tool/blank holder). |
| release gauge `:377-390`, `:624-634` | **SOFTEN** (005-D). ۷/۸ must not imply percentage readiness; gates are binary per mandatory stage. |
| parcel `:391-406`, shipping steps `:644-651` | **FALSE labels** (006-A/B). Relabel per HandedOver lifecycle; no live-tracking iconography (the parcel motion arrow is fine, tracking semantics are not). |
| version `:319-334`, shelf `:422-437`, ledger `:407-421`, tag `:452-464`, loop `:465-477`, tally `:478-491`, notes `:492-501`, phone `:502-511`, sign `:526-541`, filephone `:542-558`, record `:559-570` | **SUPPORTED as schematics.** No anatomy/instrument claims; keep «دادهٔ نمایشی» disclaimer (`compose:587,680`). Shelf «ZR» = zirconia abbreviation only. |

## Rejection list (must not ship as written)

- **R1 (006-A/B):** «در مسیر» as a Morvariz shipment state, and any live-tracking
  reading of «کد رهگیری». Use HandedOver wording + manual-reference disclaimer.
- **R2 (002-A):** «قالب برگشتی» title / combined scan-or-impression checklist for
  a scan-coverage story.
- **R3 (005-A/B/D):** generic “release with warning” by unnamed authority with no
  expiry/criticality, and the ۷/۸ percentage gauge as readiness.
- **R4 (004-B):** shade-tab hex gradient presented (in any derivative) as actual
  shade colours or a selection guide.
- **R5 (009-C, 002-C):** machine drawing labelled/alt-texted as a dental milling
  machine; arch circles presented as a tooth count.

## Priority for main-agent integration

1. Fix R1–R5 (006 lifecycle/tracking, 002 title, 005 conditional-release
   conditions, 004 shade disclaimer, 009-C/002-C motif disclaimers).
2. Apply G1 slide-5 kicker rename + disclaimer to all 18 episodes.
3. Apply SOFTEN replacements 001-A/B, 003-A/B, 005-A–C, 007-A, 009-A/B, 010-A,
   011-A/B, 012-A, 014-A, 015-A, 016-A, 017-A, 018-A verbatim.
4. Terminology pass (G3): دسته (لات) first mention in 008/012; پرداخت fixes in
   004; qualified تحویل شیفت in 015; never copy product FA «انتشار» for ترخیص.
5. Episodes 008, 012, 013 may proceed on workflow/capability as written
   (subject only to G1 + advisories above); 007/017/018 proceed after their
   minor SOFTEN replacements.
