# Morvariz — Instagram Content Strategy

**Prepared:** 2026-12-13  
**Source:** the live Demo app at `http://127.0.0.1:5390` (`1.1.5+af05433…`, the version reported by the running Demo API)  
**Data:** synthetic Demo records only. Every post must carry the disclosure **“Demo environment · synthetic case data”** in the caption or first comment.

---

## 1. Positioning

**Morvariz is the operating system for the modern dental laboratory: one auditable case record from prescription intake to delivery, with production, quality, files, finance, inventory, and clinic collaboration attached to the same case.**

The content should sell **control and traceability**, not “AI magic.” The strongest visual proof is:
- a real FDI dental chart derived from the case’s own lines;
- a release-readiness decision that keeps a warning visible;
- a live production control tower with honest source counters;
- a dispatch lifecycle with a real tracking reference;
- a cinematic brand world that makes dental technology feel precise, not clinical-cold.

**Audience:** dental laboratory owners and managers; dental technicians; dentists and clinic owners; dental-technology students and professionals.

**Tone:** calm, precise, accountable, quietly premium. No hype, no fake metrics, no “revolutionary AI.”

---

## 2. Content pillars

| # | Pillar | What it proves | Primary formats |
|---|---|---|---|
| 1 | **Product Experience** | The interface is real, domain-specific, and usable | Portrait posts, carousel slides |
| 2 | **Product in Motion** | A workflow actually runs end-to-end | Stories, raw video, Reels |
| 3 | **Industry Problems** | The team understands lab fragmentation | Carousels, text-led posts |
| 4 | **Brand Identity** | Morvariz has a distinct visual world | Hero posts, stories |
| 5 | **Technology & Innovation** | RTL-first, auditability, 3D review | Close-ups, educational carousels |
| 6 | **Education & Trust** | The product admits limits and explains decisions | Carousels, captions, stories |

---

## 3. The best five screenshots

Ranked by visual strength, distinctiveness, and honesty.

### 1. `raw/desktop-01-landing-hero.png` — Brand hero

- **Page:** `/welcome`
- **Shows:** the real landing hero: midnight stage, floating tooth, cyan ring, Persian headline, “Start” and “Enter workspace” actions.
- **Why it works:** it is the most cinematic and least generic asset. It says “dental technology” without showing a spreadsheet.
- **Best format:** portrait post cover / carousel cover / story.
- **Caution:** the product-gallery section below the hero contains stale “DentalLab OS” screenshots. Crop above it or use the composed `posts/post-01-one-record.png`.

### 2. `raw/desktop-10-case-dental-chart.png` — Clinical truth

- **Page:** `/org/{org}/cases/703f3c83-…` (C-2026-0004, DEMO-1004)
- **Shows:** the FDI chart with upper/lower arches, tooth 14 active, patient right/left labels, anatomy fixed against RTL mirroring, and the case file `bodyParts3D-teeth.stl`.
- **Why it works:** it is unmistakably a dental-laboratory product. A technician immediately understands what they are looking at.
- **Best format:** carousel slide 2 / portrait post / close-up story.
- **Caution:** the raw full frame includes English “Record inspection” above the chart. Use the composed crop `posts/post-02-tooth-truth.png` or crop above the chart.

### 3. `raw/desktop-11-quality-release.png` — Trust

- **Page:** `/org/{org}/quality-center?tab=release` (C-2026-0005)
- **Shows:** the 7/8 readiness ring, `ReadyWithWarnings`, `Pass` rows, and a visible production warning because no production task is recorded.
- **Why it works:** it is a real release decision, not a green-checkbox illustration. The warning is the story.
- **Best format:** carousel slide 3 / portrait post / story.
- **Caution:** the table keys and detail sentences are English. The composed post deliberately leads with the Persian summary and the 7/8 ring; the report flags the i18n gap.

### 4. `raw/desktop-14-control-tower.png` — Operations

- **Page:** `/org/{org}/control-tower`
- **Shows:** open work, waiting starts, in-progress, blocked, overdue, due-soon, completed-in-period, cases in production, data-quality caveats, and the production-flow bars.
- **Why it works:** it looks like a real lab command center, not a generic analytics dashboard.
- **Best format:** portrait post / carousel slide 4.
- **Caution:** it exposes `on-request`, `live-source-tables`, `ct-metrics-v1` and ISO dates. Crop to the KPI band and keep the caption focused on the operational question.

### 5. `raw/desktop-16-shipments.png` — Delivery

- **Page:** `/org/{org}/shipments`
- **Shows:** `SHP-2026-0001`, `C-2026-0005`, `Demo Kids Dentistry`, the progress stepper (draft → ready → in transit → delivered), manual courier method, address, and `TRK-DEMO-1`.
- **Why it works:** it closes the promise: the case is not done until it is delivered. The stepper is instantly readable.
- **Best format:** carousel slide 5 / portrait post / story.
- **Caution:** only one shipment exists in the Demo. Keep the frame tight; do not imply a fleet or volume.

---

## 4. Post concepts

### POST 01 — “One record. Every step.”

- **Screenshot:** `raw/desktop-01-landing-hero.png` / composed `posts/post-01-one-record.png`
- **Page:** `/welcome`
- **Demonstrates:** the brand promise and the one-record concept.
- **Why interesting:** it is a strong, non-generic visual; the tooth stage is a recognizable product signature.
- **Format:** portrait post (1080×1350), carousel cover.
- **Headline:** “One record. Every step.”
- **Caption (EN):**
  > A dental case is not a pile of messages, shades on paper, and files in email.
  >
  > Morvariz keeps one auditable case record from intake to delivery — with production, quality, files, finance, inventory, and clinic collaboration attached to the same case.
  >
  > Captured in the live Demo environment. Case data is synthetic.
  >
  > 3D tooth model: BodyParts3D (DBCLS), CC BY-SA 2.1 JP.
  >
  > Ask for a walkthrough → DM.
- **Caption (FA):**
  > پرونده‌ی دندان‌پزشکی، چند پیام پراکنده و یک فایل در ایمیل نیست.
  >
  > Morvariz یک رکورد قابل‌حسابرسی از پذیرش تا تحویل نگه می‌دارد؛ تولید، کیفیت، فایل‌ها، مالی، انبار و همکاری کلینیک روی همان پرونده می‌نشینند.
  >
  > تصویر از محیط دموی واقعی؛ داده‌های پرونده ساختگی است.
  >
  > مدل سه‌بعدی دندان: BodyParts3D (DBCLS)، CC BY-SA 2.1 JP.
  >
  > برای دیدن یک واک‌ترو، دایرکت بدهید.
- **CTA:** “Ask for a walkthrough.”
- **Hashtags:** `#Morvariz #DentalLabSoftware #DentalTechnology #DigitalDentistry #DentalLab #DentalTechnician #Prosthodontics #LabManagement #RTLDesign`

---

### POST 02 — “The tooth is the unit of truth.”

- **Screenshot:** `raw/desktop-10-case-dental-chart.png` / composed `posts/post-02-tooth-truth.png`
- **Page:** case detail, C-2026-0004.
- **Demonstrates:** FDI chart, tooth-linked case lines, active/cancelled states, fixed anatomical layout, case file.
- **Why interesting:** most dental software posts show dashboards; almost none show a real tooth chart that a technician can read.
- **Format:** carousel slide 2 or standalone portrait post.
- **Headline:** “The tooth is the unit of truth.”
- **Caption (EN):**
  > The chart is not decoration. It is derived from the case’s own lines.
  >
  > FDI numbering, upper and lower arches, patient right/left, active and cancelled lines, and a fixed anatomical layout that does not mirror when the interface switches to RTL.
  >
  > Swipe to see how the same case moves into quality release and delivery.
  >
  > Demo environment; synthetic case C-2026-0004.
- **Caption (FA):**
  > نمودار تزئینی نیست؛ از اقلام واقعی همان پرونده ساخته می‌شود.
  >
  > شماره‌گذاری FDI، فک بالا و پایین، راست و چپ بیمار، اقلام فعال و لغوشده، و چیدمان آناتومیک ثابت که با راست‌به‌چپ شدن رابط آینه‌ای نمی‌شود.
  >
  > سوایپ کنید تا همان پرونده را در ترخیص کیفیت و تحویل ببینید.
  >
  > محیط دمو؛ پرونده ساختگی C-2026-0004.
- **CTA:** “Swipe for the release decision.”
- **Hashtags:** `#FDI #DentalAnatomy #DentalTechnician #DentalLab #DigitalDentistry #Morvariz #DentalChart #Prosthodontics`

---

### POST 03 — “Release is a decision, not a checkbox.”

- **Screenshot:** `raw/desktop-11-quality-release.png` / composed `posts/post-03-release-decision.png`
- **Page:** quality center, product-release tab, C-2026-0005.
- **Demonstrates:** 7/8 checks, `ReadyWithWarnings`, live source facts, retained production warning.
- **Why interesting:** it is a trust story with a visible imperfection. A lab owner recognizes the difference between a real release check and a fake green dashboard.
- **Format:** carousel slide 3 or standalone portrait post.
- **Headline:** “Release is a decision, not a checkbox.”
- **Caption (EN):**
  > This case is 7/8, not 8/8.
  >
  > The release check reads live case, production, inspection, NCR, hold, and CAPA facts. One warning remains visible because no production task was recorded. The screen does not hide it to look finished.
  >
  > That is the point: a release decision should be auditable, not decorative.
  >
  > Demo environment; synthetic case C-2026-0005. One production warning retained.
- **Caption (FA):**
  > این پرونده ۷ از ۸ است، نه ۸ از ۸.
  >
  > آمادگی ترخیص از واقعیت‌های زندهٔ پرونده، تولید، بازرسی، مغایرت، توقیف و CAPA خوانده می‌شود. یک هشدار باقی می‌ماند، چون هیچ تسک تولیدی ثبت نشده است. صفحه آن را برای زیباتر شدن پنهان نمی‌کند.
  >
  > ترخیص باید قابل‌حسابرسی باشد، نه تزئینی.
  >
  > محیط دمو؛ پرونده ساختگی C-2026-0005. یک هشدار تولید حفظ شده است.
- **CTA:** “Ask how the release check is evaluated.”
- **Hashtags:** `#QualityControl #DentalLab #DentalTechnology #Traceability #Audit #Morvariz #DentalLaboratory #QualityAssurance`

---

### POST 04 — “See the whole lab, not a pile of tabs.”

- **Screenshot:** `raw/desktop-14-control-tower.png` / composed `posts/post-04-whole-lab.png`
- **Page:** control tower.
- **Demonstrates:** open work, waiting starts, blocked, due-soon, completed-in-period, cases in production, data-quality caveats, production flow.
- **Why interesting:** it shows operational breadth in one calm frame. The caveats make it credible.
- **Format:** carousel slide 4 or standalone portrait post.
- **Headline:** “See the whole lab, not a pile of tabs.”
- **Caption (EN):**
  > Open work. Waiting starts. Blocked tasks. Due-soon work. Completed in the period. Cases in production.
  >
  > Counted from source tables, not from a decorative chart. If the data is insufficient, the screen says so.
  >
  > Demo environment; synthetic counts, 2026-12-13.
- **Caption (FA):**
  > کار باز. در انتظار شروع. مسدود. نزدیک سررسید. تکمیل‌شده در بازه. پرونده در تولید.
  >
  > همه از جدول‌های مرجع شمرده می‌شوند، نه از یک نمودار تزئینی. اگر داده کافی نباشد، همان را می‌گوید.
  >
  > محیط دمو؛ شمارش‌های ساختگی، ۲۲ آذر ۱۴۰۵.
- **CTA:** “See the operations view.”
- **Hashtags:** `#LabOperations #DentalLabManagement #ProductionControl #DentalTechnology #Morvariz #DentalLab #OperationalExcellence`

---

### POST 05 — “A case is not done until it is delivered.”

- **Screenshot:** `raw/desktop-16-shipments.png` / composed `posts/post-05-until-delivered.png`
- **Page:** shipments.
- **Demonstrates:** explicit dispatch lifecycle, manual courier, real tracking reference, case link.
- **Why interesting:** most software stops at “completed”; Morvariz keeps going to the courier.
- **Format:** carousel slide 5 or standalone portrait post.
- **Headline:** “A case is not done until it is delivered.”
- **Caption (EN):**
  > Production complete is not the end of the story.
  >
  > Dispatch is a separate lifecycle: draft → ready → in transit → delivered. The courier method and tracking reference live on the same case record.
  >
  > Demo environment; synthetic shipment SHP-2026-0001.
- **Caption (FA):**
  > تکمیل تولید، پایان ماجرا نیست.
  >
  > ارسال یک چرخهٔ جداگانه است: پیش‌نویس ← آماده ← در مسیر ← تحویل‌شده. روش تحویل و کد پیگیری روی همان پرونده ثبت می‌شوند.
  >
  > محیط دمو؛ مرسوله ساختگی SHP-2026-0001.
- **CTA:** “Ask for the delivery workflow.”
- **Hashtags:** `#DentalLab #Dispatch #DentalTechnology #LabManagement #Morvariz #DentalLaboratory #PatientCare`

---

## 5. Story concepts

### STORY 01 — Brand / cinematic

- **Asset:** `stories/story-01-operating-system.png`
- **Visual:** the real 3D tooth stage from the mobile landing.
- **Headline:** “The operating system for the modern dental lab.”
- **Sticker/CTA:** “See the case record →”
- **Why:** a 3-second brand statement that does not look like a dashboard ad.
- **Use:** launch week, profile highlight cover, paid story.

### STORY 02 — Quality / trust

- **Asset:** `stories/story-02-seven-checks.png`
- **Visual:** the mobile release summary, 7/8 ring, “Ready with warnings” chips.
- **Headline:** “Seven checks before release.”
- **Sticker/CTA:** “Swipe up →”
- **Why:** a single number with a visible warning is more credible than a wall of green checks.
- **Use:** carousel companion, “quality” highlight.

### STORY 03 — Clinical / educational

- **Asset:** `stories/story-03-tooth.png`
- **Visual:** the FDI chart close-up.
- **Headline:** “Every case starts with a tooth.”
- **Sticker/CTA:** “Explore the record →”
- **Why:** the chart is the most recognizable product surface; it earns a pause.
- **Use:** technician audience, “product” highlight.

---

## 6. Hashtag sets

**Core (use 6–8):**
`#Morvariz #DentalLabSoftware #DentalTechnology #DigitalDentistry #DentalLab #DentalTechnician #Prosthodontics #LabManagement`

**Quality / traceability:**
`#QualityControl #Traceability #Audit #DentalLaboratory #QualityAssurance #DentalTech`

**RTL / design / product:**
`#RTLDesign #ProductDesign #HealthTech #PersianUI #SaaSDesign #DentalCAD`

**Education:**
`#DentalEducation #DentalStudents #DentalTechnologyStudents #CADCAM #DentalAnatomy`

Do not use `#AI` or `#Automation` unless the specific deterministic feature is being shown and accurately described.

---

## 7. What not to post

- The Studio error page (blocker).
- The production board with three empty columns.
- The full cases page with the new-case wizard dominating.
- The full clinics page with the new-clinic form dominating.
- The mobile dental chart with half the mouth clipped.
- The mobile finance screen with the truncated date range.
- The landing product-gallery screenshots showing “DentalLab OS.”
- Any claim of AI, full CAD authoring, certification, customer counts, ROI, or “real-time” beyond what is actually shown.
- Any real patient data. This package contains none.

---

## 8. Four-week starting calendar

| Week | Post | Story | Pillar | Objective |
|---|---|---|---|---|
| 1 | POST 01 — One record | STORY 01 — Brand | Brand Identity | Awareness |
| 2 | POST 02 — Tooth chart | STORY 03 — Clinical | Product Experience | Technician credibility |
| 3 | POST 03 — Release decision | STORY 02 — Seven checks | Education & Trust | Qualified demo requests |
| 4 | POST 04 — Control tower | Behind-the-scenes: “how the counts are sourced” | Product in Motion | Consideration |

Post cadence: 1 feed post + 1 story per week for the first month; add a carousel only when all five slides are from verified captures. Do not publish the same screenshot twice in one week.

---

## 9. Content backlog (12 ideas)

| ID | Idea | Pillar | Format | Status |
|---|---|---|---|---|
| C-001 | One record. Every step. | Brand | Post | Composed |
| C-002 | The tooth is the unit of truth. | Product | Post | Composed |
| C-003 | Release is a decision. | Trust | Post | Composed |
| C-004 | See the whole lab. | Operations | Post | Composed |
| C-005 | Until it is delivered. | Product | Post | Composed |
| C-006 | Seven checks before release. | Trust | Story | Composed |
| C-007 | Why a warning is a feature. | Education | Carousel | Draft — needs 3 more verified slides |
| C-008 | Intake → preflight → case record. | Product | Carousel | Draft — intake screens not captured |
| C-009 | The RTL-first lab. | Brand / Technology | Carousel | Draft — needs mobile fixes |
| C-010 | What “auditable” means in practice. | Trust | Carousel | Draft — needs audit screen capture |
| C-011 | A day in the lab queue. | Product in Motion | Reel | Blocked — video edit not produced |
| C-012 | Digital Studio review loop. | Technology | Reel | **Blocked — Studio crashes** |

---

## 10. Caption disclosure rule

Every published asset must include, in the caption or first comment:

> **EN:** Demo environment · synthetic case data. No patient or customer data.
>
> **FA:** محیط دمو · داده‌های پرونده ساختگی است. هیچ داده بیمار یا مشتری واقعی نمایش داده نمی‌شود.

This is not optional. It protects the brand and keeps the content honest.

---

## 11. Approval status

All 16 composed assets and all 3 raw recordings are **pending human approval** and **not published**. The content is ready for review, not for automatic posting.
