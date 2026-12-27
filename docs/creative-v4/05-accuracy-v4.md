# 05 — Dental Laboratory Accuracy Recheck, Creative V4 (Agent 05)

**Role:** Dental Laboratory Specialist. **Scope read in full:**
`Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs`
(episodes 001–008) and `case-room-data-extra.cjs` (009–018), every slide text
and all four captions per episode; prior verdicts in
`docs/creative-redesign/05-dental-accuracy.md`; motif/evidence visuals in
`compose-case-room.cjs` where a data string depends on them. Product ground
truth was re-checked in code this round (paths cited per claim below) — prior
doc claims were **not** taken on trust, and two are superseded (see 014 and
the baseline note). No data file was edited.

**Verdict key:** `SUPPORTED` = workflow + terminology + capability claim match
code evidence. `SOFTEN` = principle sound, wording asserts unverified product
behaviour — exact replacement given. `FALSE` = contradicted by code or lab
reality — must not ship as written, exact replacement given. Episode verdict
= highest-severity item. `SUPPORTED` below is subject only to the global
G1-V4 disclaimer line (still missing in all 18 episodes).

## Capability baseline re-verified in code (Creative V4)

| Claim area | Evidence (this round) | Status |
|---|---|---|
| Delivery lifecycle is exactly `Draft → Ready → HandedOver → Delivered`, terminal `Failed/Returned`; methods only `Pickup/HandDelivery/CourierManual`; `TrackingRef` operator-entered, **never a live carrier state** | `src/DentalLab.Domain/Dispatch/Shipment.cs:5-7,11-26,40-41`; method required + tracking optional at handover `src/DentalLab.Application/Dispatch/ShipmentService.cs:135-151`; receiver name (2–200 chars) required at delivered `:160-162,165-170` | SUPPORTED — still contradicts 006 EN/AR/DE captions + compose step label |
| Conditional acceptance/release: `quality.release`/`quality.override` permission, decision-maker ≠ inspector, future expiry, reason + restrictions, plan **and** org policy both enabled, critical failures never eligible; gate accepts conditionally-accepted only while unexpired, open NCR/holds block | `src/DentalLab.Application/Quality/QualityPlanInspectionService.cs:767,780-795,799-814`; `QualityPlanGateService.cs:35-36,45-49` | SUPPORTED only with all conditions named — 005 FA slides now do; captions (all languages) + bench still do not |
| Case status enum is only `Draft/Submitted/Accepted/Rejected/Cancelled/Completed`; production stages live on tasks (`Open/InProgress/Blocked/Completed/Cancelled`), **priority never gates transitions** | `src/DentalLab.Domain/Cases/Case.cs:13-21`; `src/DentalLab.Domain/Cases/Production.cs:9-16,24-25` | Stage words in 002/014/015 are task/customer-milestone descriptions, not case-status values |
| Rush priority: queue priority only, **no surcharge invented, no intake-completeness gate** | `src/DentalLab.Application/Cases/CaseService.cs:6-7,109`; `CasePriority` `Case.cs:23-27` | Directly contradicts 003 caption gate sentences (all languages) |
| Case revisions: immutable rows, actor + reason mandatory, diff payload; no revert-to-revision action found in `Application/Cases` | `src/DentalLab.Domain/Cases/Case.cs:134-145`; `CaseInvariants.cs:125-138` | Retention SUPPORTED; “قابل برگشت” (001 FA) is not |
| Shade: mandatory per case line, shade-system stored verbatim, **never converted between systems** | `src/DentalLab.Domain/Cases/Case.cs:94-98` | A→B gradient motif falsely implies one scale/conversion (004) |
| File versions are per-asset chains; linking a new version to a case is explicit only, never automatic; case↔asset link is explicit M2M with scan role (upper/lower arch…) | `src/DentalLab.Domain/Files/DigitalAsset.cs:22-29,35-51,57-58` | 017 “پیوست نسخهٔ فعال” conflates asset chain with case revision |
| Design approvals bind one **exact asset version**, rows immutable, pin is explicit and separate — approving never pins; pin surfaces in workspace/handoff, no production-start block evidenced | `src/DentalLab.Domain/Cases/DesignApproval.cs:1-6,22-23`; `frontend/src/pages/CaseDetail.tsx:2338-2339`; `CaseWorkspaceService.cs:518-547` | 016 caption “وارد تولید نمی‌شود” overstates (timing/mechanism) |
| Inventory: `StockMovement` carries `CaseId/Lot/LotId`; `Reservation` carries `CaseId/LotId/Lot`; declared expiry informational, **holds never expire automatically** | `src/DentalLab.Domain/Inventory/Inventory.cs:191-254` | 008/012 SUPPORTED; FA product term is «شماره دسته» (`frontend/src/i18n/advancedInventoryStrings.ts:872`) |
| Equipment: calibration records (approved/passed/failed/due/overdue), availability **derived, not a certification**; open downtime carries expected-end; planned allocations are **workcell-level, not equipment reservations** | `EquipmentService.cs:136-155`; `EquipmentAvailability.cs:89-103,210-262`; `EquipmentCenterService.cs:43,45,183-197,567` | 009 EN “flagging affected case records / dependent work side by side” still overclaims |
| Intake clarifications: **Submitted cases only**, clinic response is text (3–4000 chars), review sits in Clarification status while open/answered | `IntakeReviewService.cs:295-311,508-520`; `IntakeValidationService.cs:72-74` | 002 “holds production release” is not an evidenced production gate (episode is post-intake scan queue) |
| Portal tracking now exposes customer status/milestones **and a schedule-derived delivery estimate** (unavailable when schedule incomplete) | `src/DentalLab.Application/Portal/CaseTrackingService.cs:214-256,310-337` | **Supersedes prior doc 014-A** (“portal estimate unverified”): estimate now exists, but it is derived from the published schedule, not entered by reception |
| Cash forecast: read-only over live receivables, never a guaranteed balance, eligible-only, no outflows | `frontend/src/pages/Finance.tsx:1-3` | 007 boundary sentence now present in FA caption; «نقد» terminology still loose elsewhere |
| Rework: `ProductionTaskKind.Rework`, new task linked to failed inspection; costing `IsRework` flags on labour/material lines | `Production.cs:5,18-22`; `CostingModel.cs:522,565` | 011 FA supported; EN/AR captions still invent taxonomy/authoriser/CAPA linkage |
| Case 360 is a **read-only composition** over owning modules, no duplication | `src/DentalLab.Application/Cases/CaseWorkspaceService.cs:1-4,660` | “روی همان پرونده می‌ماند” must stay composition/linkage wording |

**Baseline discrepancy vs prior doc:** the prior audit’s “Modules 11–20 NOT
STARTED” baseline and its 014 portal-estimate caveat are stale against current
code (portal estimates/clarifications above; M146 costing, M147 inventory
traceability exist). Where prior SOFTEN replacements were already applied to
FA slides, this recheck marks them fixed and hunts what remains — mostly
non-FA captions, bench cards, and renderer motifs.

## Global findings

- **G1-V4 — slide-5 disclaimer still missing (all 18, minor).** Kicker rename
  `نقشهٔ علت → زنجیرهٔ اتفاق` **is applied in all 18 episodes** (verified).
  The disclaimer sentence was never added anywhere (grep: no matches).
  Exact addition per episode (slide 5 footer or caption):
  FA «این زنجیره علت ریشه‌ای تأییدشده نیست؛ فقط مسیر اتفاق تا خطا را نشان می‌دهد.»
  EN “This chain is not a verified root cause; it only shows how the error unfolded.”
- **G2-V4 — three different “versions” (001/016/017).** (a) case revision
  (`Case.cs:134-145`), (b) per-asset file chain (`DigitalAsset.cs:22-29`),
  (c) design-approval pin on an exact asset version (`DesignApproval.cs:1-6`).
  Slides must name the object; replacements below do so for 016/017.
- **G3-V4 — status vocabulary.** «در تولید / در انتظار / آمادهٔ تحویل» are
  not `CaseStatus` values (`Case.cs:13-21`). They remain acceptable as
  task-stage/customer-milestone shorthand **only** where wording does not
  present them as the case status itself (002 footer, 014 row 1 below).
  Terminology: «دسته (لات)» first mention in 008/012 (advisory);
  «پیش‌بینی دریافت» not «پیش‌بینی نقد» in 007; never copy product FA
  «انتشار» for ترخیص.

## Per-episode summary

| Episode | Verdict | Headline reason |
|---|---|---|
| 001 version | SOFTEN (minor) | FA “قابل برگشت” revert wording; revisions are retained, not revertible |
| 002 scan | SOFTEN | EN caption production-release gate; FA garbled gate sentence; waiting-state footer; arch motif |
| 003 urgent | SOFTEN | Caption hard gate “priority only on complete intake” in FA/EN/AR/DE — contradicted by code |
| 004 shade | SOFTEN (motif) | FA text fixed; shade-tab gradient still implies a colour guide; EN “attached to that version” |
| 005 release | SOFTEN | FA slide 8 fixed; captions + bench omit expiry/authority/non-critical conditions; ۷/۸ gauge |
| 006 delivery | **FALSE** | EN/AR/DE still teach “in transit”; compose step «در مسیر؟» remains; manual-tracking disclaimer FA-only |
| 007 invoice | SOFTEN (minor) | Boundary sentence fixed; «نقد/liquidity» first-use terms remain in captions + invoice motif label |
| 008 stock | SUPPORTED | Lot/reservation/case linkage matches code (advisories only) |
| 009 equipment | SOFTEN | EN “flagging affected case records”; dependent-work side-by-side claims; steps conflate calibration flag with status; machine motif |
| 010 price | SUPPORTED | Prior softening applied; rush fee is story dispute, not a product surcharge claim |
| 011 rework | SOFTEN (captions) | FA fixed incl. disclaimer; EN authoriser/taxonomy + AR classified-cause/CAPA linkage invented |
| 012 count | SUPPORTED | Reconciliation + lot↔case traceability supported (advisories only) |
| 013 new technician | SUPPORTED | Staff timeline/composition supported |
| 014 clinic status | SOFTEN (minor) | Portal estimate now real but derived, not reception-entered; “در تولید” presented as case stage |
| 015 shift handoff | SUPPORTED | Principle-only wording now correct (advisory on status words) |
| 016 signature | SOFTEN (minor) | Caption production-block claim; “نسخه” object unnamed (file version vs revision) |
| 017 files | SOFTEN (minor) | Attachments conflated with asset-version chain (“پیوست نسخهٔ فعال”) |
| 018 finale | SOFTEN (minor) | Principle supported; evidence steps show 4 stages vs 6 rows; literal-storage caption residue |

## Per-episode detail — exact replacements for every SOFTEN/FALSE

### CR-001 — version — SOFTEN (minor)
Prior 001-A/B replacements are applied (slide 8 rows, EN caption). Remaining:
FA revert implication — revisions are immutable and retained; no revert action
exists (`Case.cs:134-145`, `CaseInvariants.cs:125-138`).
- Rule «نگه دار»: «نسخهٔ قبلی پاک نمی‌شود؛ کنارش می‌ماند تا قابل برگشت باشد.» →
  «نسخهٔ قبلی پاک نمی‌شود؛ کنارش می‌ماند تا سابقه و دلیل تغییر معلوم باشد.»
- FA caption: «نسخهٔ قبلی هم کنارش می‌ماند تا برگشت به آن، اگر لازم شد، سخت نباشد.» →
  «نسخهٔ قبلی هم کنارش می‌ماند تا سابقه و علت تغییر معلوم باشد.»

### CR-002 — scan — SOFTEN
Cover title and slide 8 are fixed. Clarifications gate only intake review for
Submitted cases with a text response (`IntakeReviewService.cs:295-296,513-517`);
production tasks know `Blocked`, not a waiting-for-clinic status
(`Production.cs:9-16`); scan roles upper/lower arch exist as link metadata
(`DigitalAsset.cs:57-58`) — coverage judgement stays human.
- EN caption: “The case then stays in a waiting status until the reply arrives,
  and the answer is stored beside the question with the corrected file.
  Morvariz holds production release until that response is recorded on the
  case record.” →
  “The question stays open on the case record, with a named owner, until the
  reply arrives; the answer and the corrected file are stored beside it, and
  the team does not start production on the incomplete file in the meantime.”
- FA caption: «سؤال، پاسخ و اسکن اصلاح‌شده کنار هم روی پرونده می‌مانند؛ Morvariz
  لازم نمی‌گذارد حدس صبح در پایان کار توضیح داده شود.» →
  «سؤال، پاسخ و اسکن اصلاح‌شده کنار هم روی پرونده می‌مانند؛ تا پاسخ نیامده،
  تولید با همان فایل ناقص شروع نمی‌کند.»
- Rule «انتظار»: «وضعیت کار تا رسیدن پاسخ «در انتظار» بماند، نه «در جریان».» →
  «تا رسیدن پاسخ، کار با سؤال باز روی پرونده بماند و در جریان نشان داده نشود؛
  در صف تولید یعنی متوقف (Blocked)، نه در حال انجام.»
- Slide-8 footer: ««در انتظار پاسخ» یک حالت واقعی است، نه تأخیر پنهان.» →
  ««سؤال باز» یعنی کار عمداً متوقف است، نه اینکه جایی گم شده باشد.»
- Motif (arch, `compose-case-room.cjs:339`, eight tooth-like circles unchanged):
  mandatory handling text «شماتیک قوس ــ تعداد دایره‌ها تعداد دندان نیست؛
  ناحیهٔ ناقص با خط‌چین مشخص شده است.»

### CR-003 — urgent order — SOFTEN
Slide 8 is fixed (note-not-shipment row 4 included). The hard gate survives in
all four captions. Code: Rush is a priority field only (`Case.cs:23-27`);
“Rush affects queue priority only … so no surcharge is invented here”
(`CaseService.cs:6-7`); task priority “never gates a status transition,
assignment, or completion” (`Production.cs:24-25`).
- FA caption: «نسخهٔ تأییدشده و مرجع رنگ که روی پرونده باشند، Morvariz اولویت
  فوری را روی ورودی کامل باز می‌کند.» →
  «وقتی نسخهٔ تأییدشده و مرجع رنگ روی پرونده باشند، کار فوری با همان ورودی
  کامل جلو می‌رود؛ فوریت روی پرونده ثبت می‌شود، حدس نه.»
- EN caption: “Morvariz opens urgent priority only when intake information is
  complete on the case record.” →
  “With the approved version and shade reference on the case record, the
  urgent job moves forward on that complete intake; urgency is recorded on
  the case, guesses are not.”
- AR caption: «في Morvariz لا تُفتح الأولوية العاجلة إلا بعد اكتمال مدخلات ملف
  الحالة.» →
  «وفي Morvariz، متى اكتملت المدخلات على ملف الحالة تقدّم العمل العاجل على
  تلك المدخلات؛ تُسجَّل الاستعجال على الملف، لا التخمين.»
- DE caption: «In Morvariz rückt ein Eilauftrag erst in die Priorität, wenn die
  nötigen Angaben in der Fallakte stehen.» →
  «Sind die freigegebene Version und die Farbreferenz in der Fallakte, läuft
  der Eilauftrag mit diesen vollständigen Angaben weiter; die Dringlichkeit
  wird in der Akte vermerkt, nicht die Vermutung.»

### CR-004 — shade — SOFTEN (motif)
FA slide 8/caption fixes from prior round are applied («تأیید رنگ روی همان
پرونده ثبت شد», «پروتز دوباره ساخته شد»). Shade systems are stored verbatim,
never converted (`Case.cs:96-98`); photos attach to the case, design files
carry their own chain (`DigitalAsset.cs:22-29,35-48`).
- EN caption: “shade code on the valid version, reference photo attached to
  that version” → “shade code on the valid case revision, reference photo
  attached to the same case”.
- Motif (shades, `compose-case-room.cjs:364,621`, A1→B2 monotonic hexes
  unchanged): mandatory handling text «رنگ تب‌ها شماتیک است؛ رنگ واقعی
  شی‌ت‌رنگ به سیستم رنگ، نور و متریال بستگی دارد و این تصویر راهنمای انتخاب
  رنگ نیست.» These hexes must never be reproduced as shade guidance.

### CR-005 — release with warning — SOFTEN
FA slide 8 + rule point 2 now carry the full condition set. Conditions in
code: permission `quality.release`/`quality.override`
(`QualityPlanInspectionService.cs:767`), decision-maker ≠ inspector (`:780-781`),
future validity (`:783-784`), reason 10–1000 chars + restrictions (`:785-790`),
plan **and** org policy (`:793-795`), critical failures ineligible
(`:799-800,806-808`); gate honours conditional acceptance only until expiry
and stays blocked by open NCR/holds (`QualityPlanGateService.cs:35-36,45-49`).
Captions and bench card still omit expiry/authority/non-criticality.
- FA caption: «ترخیص می‌تواند با هشدار انجام شود، به شرطی که دلیلش نوشته شود و
  نام تصمیم‌گیرنده هم معلوم باشد.» →
  «ترخیص مشروط فقط با دلیل روشن، محدودیت‌ها، تصمیم‌گیرندهٔ مجاز (غیر از
  بازرس) و تاریخ انقضای آینده ثبت می‌شود؛ مورد بحرانی با ترخیص مشروط رد
  نمی‌شود.»
- EN caption: “Release with a warning can be recorded openly. The warning
  stays attached to the decision, the reason is entered on the case record,
  and the decision maker is named. If a corrective action is required, its
  owner should be recorded, so the open point remains visible after dispatch.” →
  “A conditional release is recorded openly only with a reason, restrictions,
  an authorised decision-maker other than the inspector, and a future expiry —
  and never for a critical failure. The outcome stays on the case record until
  that expiry; an open nonconformance or hold still blocks dispatch.”
- AR caption: «القرار السليم أن يُسجَّل الإفراج مع التنبيه المفتوح، وأن يبقى سبب
  القرار واسم صاحبه على ملف الحالة، وأن يُفتح **إجراء تصحيحي** عند الحاجة
  ويرتبط بالقرار نفسه.» →
  «القرار السليم أن يُسجَّل الإفراج المشروط مع التنبيه المفتوح، بسبب ومقيّدات
  وتاريخ انتهاء مستقبلي واسم صاحب القرار المخوّل، على ألا يكون المورد
  المفتوح بحرجًا.»
- DE caption: «Als Freigabe mit Warnung bleibt sie an der Fallakte
  nachvollziehbar – mit Begründung und mit der entscheidenden Person.» →
  «Eine bedingte Freigabe bleibt mit Begründung, Einschränkungen,
  berechtigter entscheidender Person und Ablaufdatum an der Fallakte
  nachvollziehbar.»
- Bench item 4: «نام تصمیم‌گیرنده مشخص است» →
  «نام تصمیم‌گیرندهٔ مجاز و تاریخ انقضا مشخص است»
- Evidence row: «یک مورد تولید» → «یک مورد بازِ بازبینی»
- Motif (release gauge, `compose-case-room.cjs:381,629`, «۷/۸» unchanged):
  mandatory handling text «گیج شماتیک است؛ آمادگی ترخیص درصدی نیست ــ مراحل
  اجباری یا کامل‌اند یا نیستند.»

### CR-006 — delivery — FALSE (remaining)
FA slides now use the correct lifecycle and the FA caption carries the
manual-tracking disclaimer. But EN/AR/DE captions still teach an in-transit
state Morvariz does not have (`Shipment.cs:11-19`), the renderer still draws
«در مسیر؟» (`compose-case-room.cjs:648`), and method/tracking optionality
(`ShipmentService.cs:135-151`) is overstated on FA rule/bench/slide 8.
- EN caption: “A shipment progresses from draft to ready, then to in transit
  and delivered, with returned or failed attempts entered on the same cycle.” →
  “A shipment progresses from draft to ready, then handed over to the courier
  or driver, and finally delivered, with returned or failed attempts entered
  on the same cycle.”
- AR caption: «التسليم دورة كاملة: مسودة، جاهز للإرسال، في الطريق، تم التسليم،
  مع تسجيل الإرجاع أو تعذّر التسليم عند حدوثهما.» →
  «التسليم دورة كاملة: مسودة، جاهز للإرسال، سُلِّم إلى الساعي، تم التسليم، مع
  تسجيل الإرجاع أو تعذّر التسليم عند حدوثهما.»
- DE caption: «Eine Lieferung ist ein Ablauf mit Stufen: Entwurf, bereit,
  unterwegs, geliefert – dazu Rücksendung oder Fehlschlag.» →
  «Eine Lieferung ist ein Ablauf mit Stufen: Entwurf, bereit, an den Fahrer
  übergeben, geliefert – dazu Rücksendung oder Fehlschlag.»
- Manual-tracking disclaimer — add to EN/AR/DE captions (present in FA only):
  EN “The tracking reference is a manual reference entered by the operator, not
  live carrier tracking.”
  AR «رقم التتبع مرجع يدوي يُدخله المشغّل، وليس تتبعًا حيًّا لدى شركة الشحن.»
  DE „Die Sendungsnummer ist eine manuell erfasste Referenz, keine
  Live-Sendungsverfolgung des Versanddienstes.“
- FA rule «نشان»: «روش ارسال و کد رهگیری روی همان پرونده ثبت شود.» →
  «روش ارسال ثبت شود؛ کد رهگیری، اگر هست، به‌صورت دستی همان‌جا بماند.»
- FA bench item 2: «کد رهگیری به همان محموله وصل است» →
  «روش ارسال ثبت است و کد رهگیری دستی، اگر پیک است، روی محموله هست»
- FA slide-8 row 3: who «پیک» → «ارسال»; text «روش ارسال و کد رهگیری ثبت شد» →
  «تحویل به حامل ثبت شد؛ روش ارسال و کد رهگیری دستی نشست»
  (the lab operator records method + manual ref at handover,
  `ShipmentService.cs:145-152`; the courier enters nothing).
- FA root nodes (duplicate handover steps): node ۰۲ label «تحویل به پیک» →
  «تحویل به حامل (پیک)»; node ۰۳ label «تحویل به حامل» → «رسید», sub
  «خارج از پرونده» → «نام گیرنده ثبت نشد»
  (receiver name is the Delivered proof, `ShipmentService.cs:160-170`).
- Renderer shipping step (`compose-case-room.cjs:648`): «در مسیر؟» →
  «تحویل به حامل؟»
- Hashtags (minor): EN `#DeliveryTracking` → `#DispatchAndDelivery`;
  AR `#تتبع_الشحن` → `#الشحن_والتسليم`;
  DE `#Versandverfolgung` → `#VersandUndZustellung`.

### CR-007 — invoice — SOFTEN (minor)
Boundary sentence is now in the FA caption («این پیش‌بینی فقط دریافت‌های
پیش‌بینی‌شده را نشان می‌دهد؛ پرداخت‌های خروجی در آن نیست و ماندهٔ قطعی
حساب نمی‌شود») matching `Finance.tsx:1-3`. First-use terminology still says
liquidity/cash in captions and on the invoice motif (`compose-case-room.cjs:656`).
- FA caption: «پیش‌بینی نقد هم با ماندهٔ قطعی قاطی شده بود» →
  «پیش‌بینی دریافت هم با ماندهٔ قطعی قاطی شده بود»;
  «پیش‌بینی نقد بد نیست» → «پیش‌بینی دریافت بد نیست»
- EN caption: “while a cash forecast has been placed alongside the confirmed
  balance” → “while a receipts forecast has been placed alongside the
  confirmed balance”; insert after “keep it separate from the definite
  balance.”: “It covers expected receipts only — no outflows — and is never a
  guaranteed balance.”
- AR caption: «التوقع النقدي» (×2) → «توقّع المقبوضات»
- DE caption: «Liquiditätsplanung» (×2) → «Einnahmenprognose»
- Invoice motif label: «پیش‌بینی نقد» → «پیش‌بینی دریافت»

### CR-008 — stock/reservation — SUPPORTED
Lot + reservation ↔ case linkage matches `Inventory.cs:191-254`. Advisories
only: first mention «شمارهٔ دسته (لات)» to match product FA
(`advancedInventoryStrings.ts:872`); `root.verdict` is an empty string
(`case-room-data.cjs:943`) — fill editorially, e.g. «رزرو را روی پرونده ثبت
کن، نه در ذهن انباردار.»; EN caption’s “how long the reservation will stand”
asks for a duration the product deliberately does not auto-expire
(`Inventory.cs:248-250`) — harmless as a story question, do not upgrade it
into a Morvariz duration claim.

### CR-009 — equipment/calibration — SOFTEN
Calibration dates/records, derived availability and OutOfService are
supported (`EquipmentService.cs:136-155`; `EquipmentAvailability.cs:210-262`;
`EquipmentCenterService.cs:43,183-197`). But planned allocations are
workcell-level planning facts, **not equipment reservations**
(`EquipmentCenterService.cs:45,567`; views carry TaskId/CaseId at
`EquipmentCenterContracts.cs:131-133`), and no automatic affected-case
flagging is evidenced. Open downtime records an expected end
(`EquipmentAvailability.cs:89-103`) — no “return owner” field was found.
- FA slide-8 row 3: «از صف تولید و کارت دستگاه معلوم شد کدام کارها منتظر این
  دستگاه‌اند» →
  «از صف تولید و کارت دستگاه معلوم شد کدام کارها روی محدودهٔ کاری این
  دستگاه برنامه‌ریزی شده‌اند»
- FA caption: «وضعیت دستگاه کنار کارهای منتظرش دیده می‌شود و Morvariz مسئول
  برگرداندن آن به خط را همان‌جا مشخص نگه می‌دارد.» →
  «وضعیت دستگاه، تاریخ سرویس و کالیبراسیون و کارهای برنامه‌ریزی‌شدهٔ
  محدودهٔ کاری‌اش کنار هم دیده می‌شوند و زمان بازگشتِ موردانتظار روی رکورد
  توقف می‌نشیند.»
- EN caption: “Recording the out-of-service status, entering service and
  calibration dates, and flagging affected case records gives the team a
  firmer basis to re-plan the day. Morvariz places equipment status and
  dependent work side by side, with an owner for the return to production.” →
  “Recording the out-of-service status and entering service and calibration
  dates, then re-planning the day from the production queue, gives the team a
  firmer basis. Morvariz shows equipment status, calibration state, and the
  workcell's planned work together, with the expected return recorded on the
  downtime record.”
- AR caption: «في Morvariz تُرى حالة الجهاز وتاريخ الصيانة والمعايرة والأعمال
  التابعة في صفحة واحدة، فيتضح ما الذي توقف، وما الذي سيتأثر، ومن يتابع إعادة
  الجهاز إلى خط الإنتاج.» →
  «في Morvariz تُرى حالة الجهاز وتاريخ الصيانة والمعايرة وأعمال محدودة العمل
  المخطط لها في صفحة واحدة، مع توقّع العودة مسجلًا على سجل التوقف.»
- DE caption: «In Morvariz sind Gerätestatus und abhängige Arbeitsplätze
  gemeinsam sichtbar. So ist erkennbar, was stillsteht und wer die Rückkehr
  in die Produktion verantwortet.» →
  «In Morvariz sind Gerätestatus, Wartungs- und Kalibrierdatum und die
  geplanten Arbeiten des Arbeitsbereichs gemeinsam sichtbar; die erwartete
  Rückkehr ist im Stillstandsdatensatz vermerkt.»
- Evidence steps: `['فعال','کالیبراسیون گذشته','خارج از سرویس','بازگشت به خط']`
  → `['فعال','خارج از سرویس','بازگشت به خط']`
  (overdue calibration is a derived flag on the row below, not a lifecycle stage).
- Motif (machine, `compose-case-room.cjs:438-450`, generic cabinet + clock
  dial + wrench, unchanged): mandatory handling text «دستگاه ــ شماتیک؛ تصویر
  میلینگ دندان‌پزشکی نیست.»

### CR-010 — price after delivery — SUPPORTED
Prior 010-A softening is applied on slide 8 and in captions (invoice
*can be checked* against agreed lines = human checkability). Accept-time
price snapshots exist (`Case.cs:113-118`). Advisory only: the “rush fee” is a
story-specific disputed lab charge — the product invents no rush surcharge
(`CaseService.cs:6-7`) and no slide currently claims one; keep it that way.

### CR-011 — uncounted rework — SOFTEN (captions only)
FA slide 8, rule points and the FA disclaimer («هر دوباره‌کاری لزوماً مغایرت
ثبت‌شده نیست…») are fixed. Rework tasks + `IsRework` costing flags exist
(`Production.cs:5,18-22`; `CostingModel.cs:522,565`). EN/AR captions still
invent a taxonomy/authoriser field and a CAPA linkage.
- EN caption: “Each remake needs a defined cause, the additional time assigned
  to its stage, the material consumed, and the person who authorised the
  repeat. A repeated cause can then support a corrective action directed at
  the source. Morvariz logs rework on the case record in that form, making the
  true job cost visible in reports.” →
  “Each remake needs the reason written on the work, the additional time
  assigned to its stage, and the material consumed. Morvariz logs rework tasks
  and labour/material entries with the rework flag on the case record, making
  the true job cost visible in reports.”
- AR caption: «سجّل كل إعادة عمل على ملف الحالة مع سبب مصنف بوضوح، والوقت
  الإضافي على المرحلة نفسها، والمادة المستهلكة من المخزون. وعند تكرار السبب
  نفسه افتح **الإجراء التصحيحي** الخاص بهذا السبب واربطه بإعادات العمل
  المسجلة، لتصل إلى أصل المشكلة لا إلى نتيجتها فقط.» →
  «سجّل كل إعادة عمل على ملف الحالة مع كتابة السبب بوضوح، والوقت الإضافي على
  المرحلة نفسها، والمادة المستهلكة من المخزون. وإذا تكرّر السبب نفسه فابدأ
  تحقيقًا منفصلًا في السبب الجذري له، بدل ربطه مباشرة بإجراء تصحيحي.»

### CR-012 — stock count — SUPPORTED
Month-end count vs lot/reservation/consumption traceability matches
`Inventory.cs:191-254`; rule point 3 fix applied. Advisory only: first
mention «شمارهٔ دسته (لات)»; `rule.statement` duplicates the slide verdict
(editorial).

### CR-013 — new technician — SUPPORTED
Staff-side timeline/files/decisions over the read-only Case 360 composition
(`CaseWorkspaceService.cs:1-4,660`). Episode is lab-internal, so portal
identity-stripping does not apply. No replacement required.

### CR-014 — clinic status enquiry — SOFTEN (minor)
**Discrepancy with prior doc:** prior 014-A (“portal-visible delivery
estimate unverified”, hence the «(داخلی)» replacement) is superseded — the
portal now derives an estimate from the published schedule and exposes
customer status/milestones (`CaseTrackingService.cs:214-256,321-337`). What
remains wrong is the mechanism: the estimate is **derived**, not entered by
reception, and «در تولید» is a task stage (`Production.cs:12`), not a
`CaseStatus` (`Case.cs:13-21`).
- Slide-8 row 1: «مرحله به «در تولید» تغییر کرد» →
  «مرحلهٔ کار در تسک تولید به «در حال انجام» رفت»
- Slide-8 row 2: «برآورد تحویل روی پرونده ثبت شد (داخلی)» →
  «برآورد تحویل از برنامهٔ منتشرشده روی پرونده خوانده شد»
FA caption’s “estimate with update date” now matches `PublishedAtUtc`
sourcing (`CaseTrackingService.cs:335-336`) — keep.

### CR-015 — shift handoff — SUPPORTED
Slide-8 statement now claims only the shared queue/status principle.
Advisory: «منتظر تأیید / متوقف» are queue descriptions (tasks know
`Blocked`, `Production.cs:9-16`), not case-status values. Optional precision
swap, slide-8 row 2: «کار دوم به «منتظر تأیید» رفت» →
«کار دوم با برچسب منتظر تأیید در صف ماند».

### CR-016 — signature/approval — SOFTEN (minor)
Approval binds an exact **file** version; pinning is explicit and separate
(`DesignApproval.cs:1-6,22-23`). The pin surfaces in workspace/handoff
(`CaseWorkspaceService.cs:518-547`); no production-entry block is evidenced,
so both captions’ blocking claims overstate.
- Compare row «نسخه», column b: «به همان نسخهٔ فعال وصل» →
  «به همان نسخهٔ فایل وصل»
- Slide-8 row 1: «نسخهٔ ۲ ثبت شد» → «نسخهٔ ۲ فایل طراحی ثبت شد»
- Slide-8 row 2: «نسخهٔ ۲ را تأیید کرد» → «نسخهٔ ۲ فایل طراحی را تأیید کرد»
- FA caption: «تغییر بعدی هم تا وقتی تأیید تازه نگیرد، وارد تولید نمی‌شود.» →
  «تغییر بعدی، تأیید تازه روی نسخهٔ خودش لازم دارد؛ تأیید قبلی به آن وصل نیست.»
- EN caption: “Production can then pause a new change until its approval is
  entered.” →
  “A later change then needs a fresh approval tied to its own file version;
  the earlier approval does not cover it.”

### CR-017 — files on phones — SOFTEN (minor)
Prior 017-A (row 4 absoluteness) is applied. Remaining conflation: assets
carry their own version chains and link to cases explicitly
(`DigitalAsset.cs:22-29,35-48`) — there is no “case active version” attachment
object in the wording’s sense.
- Compare row «عکس رنگ», column b: «پیوست نسخهٔ فعال» →
  «پیوست همان پرونده؛ فایل طراحی با نسخهٔ مشخص»
- Rule «نسخه»: «هر فایل به نسخهٔ مشخصی از پرونده وصل شود.» →
  «فایل طراحی به نسخهٔ مشخص خودش وصل شود؛ پیوست‌ها به خود پرونده وصل‌اند.»
- FA caption: «پیوست‌ها به نسخهٔ مشخص پرونده وصل می‌شوند و فایل درست جلوی
  سازندهٔ کار قرار می‌گیرد؛ Morvariz این نظم را روی خود رکورد نگه می‌دارد.» →
  «پیوست‌ها به خود پرونده وصل می‌شوند و فایل طراحی با نسخهٔ درستش جلوی
  سازندهٔ کار قرار می‌گیرد؛ Morvariz این نظم را روی خود رکورد نگه می‌دارد.»
- EN caption: “Morvariz stores attachments on the case record in that way,
  linked to the appropriate version.” →
  “Morvariz stores attachments on the case record, with design files carrying
  their own version chain.”

### CR-018 — finale/one record — SOFTEN (minor)
Headline principle and slide-8 composition sentence are correct
(`CaseWorkspaceService.cs:1-4`). Remaining: evidence strip shows 4 stages
against 6 rows/title, and caption residue still literalises storage.
- Evidence steps: `['پذیرش','طراحی','تولید','کیفیت']` →
  `['پذیرش','طراحی','تولید','کیفیت','تحویل','مالی']`
- FA caption: «پرونده از ثبت سفارش تا صورت‌حساب، تصمیم‌هایش را همان‌جا نگه
  می‌دارد و نفر بعدی از خود رکورد می‌خواند؛ Morvariz این مجموعه را روی همین
  ایده سوار می‌کند.» →
  «پرونده از ثبت سفارش تا صورت‌حساب، تصمیم‌هایش را کنار هم نشان می‌دهد و
  نفر بعدی از خود رکورد می‌خواند؛ Morvariz این مجموعه را روی همین ایده سوار
  می‌کند.»
- EN caption: “One case record from intake to delivery keeps decisions, files,
  statuses, and approvals attached to the work itself.” →
  “One case record from intake to delivery shows decisions, files, statuses,
  and approvals together — each read from its owning module.”

## Motif annex (renderer, `compose-case-room.cjs` — unchanged since prior audit)

| Motif | Ruling |
|---|---|
| arch `:335-345` (8 circles `:339`) | **SOFTEN** — disclaimer in CR-002 above is still absent |
| shades `:362-376`, evidence `:621` | **SOFTEN** — A→B hex gradient; disclaimer in CR-004; never a shade guide |
| release gauge `:377-390`, evidence `:624-633` («۷/۸») | **SOFTEN** — disclaimer in CR-005; gates are binary, not percentages |
| shipping `:644-651` («در مسیر؟» `:648`), invoice `:656` («پیش‌بینی نقد») | **FALSE label** / SOFTEN — replacements in CR-006/CR-007 |
| machine `:438-450` | **SOFTEN** — generic cabinet/dial/wrench; disclaimer in CR-009 |
| clock `:346-361`, scene clock `:312-316` | **SUPPORTED** — `minuteRot = m×6`, `hourRot = (h%12)×30 + m×0.5` verified this round |
| version/shelf/ledger/tag/loop/tally/notes/phone/sign/filephone/record | SUPPORTED as schematics (generic «دادهٔ نمایشی» rail `:587,680` present) |

Adjacent, out of episode scope but same defect class:
`templates/compose.cjs:230` still reads “draft → ready → in transit →
delivered … a real tracking reference” — fix with the CR-006 wording if that
composer ships anywhere.

## Rejection list (must not ship as written)

- **R1-V4 (006):** “in transit / في الطريق / unterwegs” lifecycle in EN/AR/DE
  captions + renderer «در مسیر؟»; any live-tracking reading of «کد رهگیری»
  outside FA. Use HandedOver wording + manual-reference disclaimer.
- **R2-V4 (003):** “urgent priority only on complete intake” gate in all four
  captions — contradicted by `Production.cs:24-25` and `CaseService.cs:6-7`.
- **R3-V4 (002):** EN “Morvariz holds production release until…” + FA garbled
  gate sentence — no evidenced production gate (clarifications are
  intake-only, text-only).
- **R4-V4 (004 motif):** shade-tab hex gradient presented as actual shade
  colours or a selection guide, in any derivative.
- **R5-V4 (009):** “flagging affected case records” / dependent-work
  side-by-side as Morvariz behaviour — allocations are workcell-level
  planning facts (`EquipmentCenterService.cs:45,567`).

## Priority for main-agent integration

1. Fix R1-V4–R5-V4 (006 lifecycle/tracking everywhere incl. renderer step,
   003 gate sentences ×4, 002 gate sentences FA+EN, 004 shade disclaimer,
   009 flagging/dependent-work sentences FA+EN+AR+DE).
2. Apply remaining exact replacements above: 001 (×2), 002 (rule/footer/
   arch disclaimer), 005 (captions ×4, bench, evidence row, gauge disclaimer),
   006 FA rule/bench/row/root/hashtags, 007 terminology ×5, 009 steps +
   slide-8 row, 011 EN/AR captions, 014 rows 1–2, 016 (×5), 017 (×4),
   018 (steps + captions ×2).
3. Add the G1-V4 disclaimer line to all 18 episodes (slide 5 or caption).
4. Terminology/advisories: «دسته (لات)» first mention (008/012), 008 blank
   `root.verdict`, 012 duplicated rule statement, 015 optional row-2 swap.
5. Clean to ship on text as written (subject to G1-V4 + advisories):
   008, 010, 012, 013, 015. Everything else ships only after its replacements.
