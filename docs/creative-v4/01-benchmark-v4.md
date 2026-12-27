# 01 — International Benchmark V4: Glidewell, Dandy, National Dentex / SPEKTRA, Modern Dental Group

**Agent 06 — Dental Technology Researcher (Creative V4 refresh)**
**Date of inspection:** 27 December 2026 (live public pages; offers, stats and campaigns change without notice)
**Previous version:** `docs/creative-redesign/01-international-benchmark.md` (V3) — read first; this file verifies and updates it.
**Scope:** Public official websites only. No login-gated portal was entered, **no Instagram/TikTok/YouTube content was audited** (social links exist in footers — see each brand — but no post is claimed here), and **no competitor asset was downloaded or copied**. Photography is described from public page markup — image filenames, alt text, placement and surrounding copy returned by text fetch — not from a calibrated visual inspection sitting. Colour hexes are asserted only where public CSS/inline styles expose them; everything else is marked **Unverified**.
**Subject brands (the four in the brief):** Glidewell Dental, Dandy, National Dentex Labs (NDX, now transitioning to SPEKTRA), Modern Dental Group (group/IR site + Modern Dental Laboratory USA).
**Morvariz lens:** small premium lab-software brand, Persian-first. Every brand below is a large, mostly US corporate lab/platform; what transfers is *evidence structure* (how place, people, workflow and numbers are shown and footnoted), never their surface styling, names, numbers or claims.

> **Headline change since V3:** the systems are stable, but two things moved. (1) NDX's SPEKTRA transition is no longer an undated notice — it is a dated merger announcement (Spectrum Killian + NDX + Open Implants, 5 Oct 2026) with its own dark/blue design system sitting on top of the legacy light/yellow NDX site [12][13]. (2) Glidewell's typography, left Unverified in V3, is now verifiable from its public CSS: Sora = display/headings, Inter = body, IBM Plex Mono = eyebrow/meta [2]. Dandy's first-fit footnote also rolled forward to a new case window [4].

---

## 1. At-a-glance (verified 27 Dec 2026)

| Brand | Public site(s) used | Photography style (observed) | Typography (observed) | Colour restraint (observed) | How technology / precision / human expertise is presented |
|---|---|---|---|---|---|
| **Glidewell Dental** | glidewelldental.com, /education [1][2] | Category cards: one curated photo per solution family (`homepage-categories-restorative.jpeg` etc.); course cards pair a clinical subject image with a small named-clinician headshot [1] | **Verified in CSS:** Sora display/headings, Inter body, IBM Plex Mono eyebrow [2] | Slate text `#334155` on white; one red accent `#EA0029` rationed to buttons, bullets, active states; one navy-gradient section `#0A2540→#2C7BB6` [2] | 3-step human-in-the-loop sentence: "AI designs it. A technician approves it. We ship it." + numbered `— 01…04` proof claims + dated accreditation footnote [1][2] |
| **Dandy** | meetdandy.com, /labs [3][4] | Isolated product renders/photos per indication (PNG tiles); scanner-in-use photo; embedded lab-interior video poster; named doctor headshots [3][4] | bagoss (400/500) + Inter variable 100–900 loaded; `font-heading` class on headings — role strongly indicated, pixel-role **Unverified** [5] | Token system in markup: deep-teal surfaces, green links, citron accents on teal buttons, white/grey cards. Exact hexes **Unverified** in this pass [4] | Named places (Provo UT, Dallas TX) + "See inside our advanced labs" video; 7-step strip incl. DESIGN & APPROVE and 360° QUALITY CHECK; footnoted first-fit metric [4] |
| **National Dentex / SPEKTRA** | nationaldentex.com, /products/crown-bridge; spektrahealth.com announcement [6][7][12] | Legacy site: 360° spin hero with hotspots; one-thumbnail-per-product catalogue; 3 step illustrations. SPEKTRA overlay: animated logo-merge, no product photography [6][13] | Legacy NDX primary face **Unverified**. SPEKTRA overlay (verified in page CSS): Special Gothic family, mono top-bar [13] | Legacy: light ground, yellow CTA class `btn-yellow`, chevrons `#FFCF54`. SPEKTRA overlay: black `#0A0A0A` + blue `#0080FF` accent, grey `#A5A9B4` [6][13] | Legacy: network scale ("largest network", FIND A LAB). SPEKTRA: "documented, repeatable steps", "engineered digital manufacturing", "human-first partnership" [12] |
| **Modern Dental Group** | moderndentalgp.com (group/IR) + moderndentalusa.com [8][9][10] | Group: section banners, text-led. USA: promo banner carousel on top, solution tiles below; milling-machine photo + Michigan collage/photo on Digital Processing Center page [9][11] | **Unverified** in V4 pass (V3 noted a Fira Sans stylesheet reference on the group site; not re-verified) | Black USA wordmark (logo filename); homepage colour is promo-driven by design. No hexes asserted [9] | Capability list (CAD/CAM, milling, printing, digital QC, tracking) + named 20,000 sq ft centre + "team … guide you through every step"; group scale via subsidiary table (40+ facilities, 80+ service centres) [10][11] |

---

## 2. Glidewell Dental — glidewelldental.com

**Sources:** homepage, Education hub, public base CSS [1][2]. Social links present in footer (Instagram `glidewelldental`, TikTok, YouTube, LinkedIn) — **not audited**.

### What's real / observed
- **Photography style:** strictly one-image-per-category editorial. Homepage category cards pair a single restorative/preventive/in-office/lab-services/consumables photograph (`homepage-categories-restorative.jpeg`, `…-preventive.jpeg`, `…-lab-services.jpeg`, `…-consumables.jpeg`) with one workflow claim each [1]. Education cards pair a clinical subject image with a small named headshot + credentials (e.g. Michael McCracken, DDS, PhD) [1][2]. No factory-interior photography was verified on the fetched pages, and none is claimed here.
- **Typography (V3's open question, now closed):** public CSS assigns `--display`/h1–h6 to **Sora** (display 800 at `4rem/-0.025em/1.04`; h1 700), body/lead/micro to **Inter** (`#334155`, body `.96875rem/1.65`), and the eyebrow style to **IBM Plex Mono** (fallback JetBrains Mono) at `.9rem`, `letter-spacing:.18em` [2]. That is why the "— SINCE 1970" / "— 01…04" meta-labels read as a mono furniture system: they literally are.
- **Colour restraint:** near-monochrome slate-on-white with a *single* rationed accent. Primary buttons and list bullets are `#EA0029` (hover `#C00022`); active subnav dilutes the same red to a pale tint `#FCEBED`; body text `#334155`, micro text `#64748B`; dark sections use white/`#7BB4E0` footer links and one inline navy gradient (`#0A2540→#2C7BB6`) [2]. The discipline is: accent = action + numbering only, never decoration.
- **Technology / precision / human expertise:** hero promise is workflow freedom ("No new hardware. No contracts. Connect any major intraoral scanner…") [1]. The human check is a named sentence pattern — "Scan with what you have → **AI designs it. A technician approves it.** We ship it." → "Seat with confidence" — repeated as the HOW IT WORKS spine [1]. Proof is numbered (`— 01` Innovation, `— 02` Rapid Turnaround, `— 03` Flexible Workflow, `— 04` Full-Service Partner) and credentialed precisely (PACE Provider ID# 216789, approved 3/1/2024–2/29/2028) [1][2]. Scale stats (56 years, 4,700 employees, 80,000 annual customers, 100M cases, 209 patents) are Glidewell's own [1].

### Principles to adopt (Morvariz)
- Eyebrow + numbering grammar ("— LABEL", "— 01") in a mono meta-face, fixed position, every surface — validates a CASE ROOM volume/episode furniture system.
- The technician-approval sentence as a *content pattern*: name the human check that actually happens in Morvariz's workflow, in Morvariz's own true steps.
- Dated, ID-carrying credential footnotes wherever Morvariz states accreditation/approval.
- One accent colour, spent only on actions and step numbers (see Rule 2).

### Traps to avoid
- Restating any Glidewell scale number, symposium/*Chairside*/Glidewell TV branding, product names (BruxZir®, glidewell.io™, FastMill.io), instructor portraits or the red-gradient trade dress [1][2].
- Promo-led blocks (no-charge implant programme, `$4,996` planning tiers) as a premium small brand's hero language — Glidewell can carry offer furniture; Morvariz's premium claim collapses if it copies it.

---

## 3. Dandy — meetdandy.com

**Sources:** homepage, Labs page, public CSS chunk [3][4][5]. (`dandy.com` was not used; all findings are from the official meetdandy.com lab site.) Social links present (Instagram `meet.Dandy`, Facebook, LinkedIn) — **not audited**.

### What's real / observed
- **Photography style:** product-as-hero. Each indication gets one isolated render/photo tile on a clean ground — Posterior/Anterior Crown & Bridge, Full/Partial Dentures, Implant Restorations, Surgical Guides, Clear Aligners, Splints/Guards/TMJ, Sleep Medicine — each with a one-line outcome claim [4]. Around that: a scanner-in-use photograph (`…_DANDY_VISION_SCANNER_…jpg`), a "straight-on" Fusion denture family shot, smile/clinical photos, case-film thumbnails, and named doctor headshots with practice names on the homepage [3][4]. Photography proves the *object and the step*, not a lifestyle scene.
- **Typography:** public CSS loads **bagoss** Regular/Medium (400/500) and **Inter** variable 100–900 [5]. Headings carry a `font-heading` class and display sizes (e.g. "See inside our advanced labs" at 42px) [4]; bagoss-as-heading is therefore strongly indicated but marked **Unverified** as a pixel-level role claim in this text-fetch pass.
- **Colour restraint:** token names in the markup tell the system even without hexes: `bg-dandy-teal-900` dark header, `text-dandy-teal(-900)` headings, `text-dandy-green` links/eyebrows, teal buttons with `text-citron` labels, `bg-white`/`bg-gray`/`bg-light-gray` cards [4]. Pattern: one deep corporate ground + one bright accent reserved for button labels/links; product imagery then carries all the colour. Exact hex values: **Unverified**.
- **Technology / precision / human expertise:** the strongest "show the lab" pattern in the set — a dedicated "See inside our advanced labs" video section, "No middleman here", and two *named* US labs with specialisms (Provo, UT — zirconia/implants/Polychromatic Shade™; Dallas, TX — Fusion™ dentures/removables) [4]. The workflow strip is seven fixed verbs: PREP & SCAN → REVIEW → DESIGN & APPROVE → MANUFACTURE → 360° QUALITY CHECK → TRACK → DELIVER [4], reinforced by "Collaborate with technicians in real-time… chat… video calls… scans reviewed chairside" [3] and an old-way/new-way comparison table [4]. Metric discipline: the labs-page first-fit claim carries a full footnote — definition (shipped, not returned for refabrication within 45 days), denominator and window (1,490,009 cases, 1 Sep 2025–27 Jul 2026), and confidence interval (±0.3 points at 95%) [4]. **Currency warning:** the homepage concurrently displays a different first-fit figure (98%) without that footnote in fetched text [3] — treat as a live-surface inconsistency to learn from, not a number to quote either way.

### Principles to adopt (Morvariz)
- Named-place manufacture: Morvariz's own bench/lab, photographed by Morvariz, captioned with place + specialism — the single most transferable trust device found.
- Fixed workflow strip with the human verbs kept in (DESIGN & APPROVE, QUALITY CHECK): clinicians de-risk AI/CAD when a person is visibly in the chain.
- Per-indication isolated product image + one-line outcome claim, reused identically everywhere.
- Footnoted-metric method (definition + denominator + window + interval). If Morvariz cannot footnote a number that way, the number does not ship — and homepage/page figures must be reconciled before publish (the 98%/94% lesson).

### Traps to avoid
- Dandy trade names and guarantee mechanics (DANTE™, Polychromatic Shade™, Fusion™, Perfect Fit Guarantee™), the free-scanner placement offer (its own footnote ties it to minimum lab spend [3][4]) — a small premium software brand must not mimic free-hardware economics.
- Superlative stack ("world's most advanced/smartest", "without compromise") without Morvariz-grade evidence; borrowed case films, doctors, or any of the practice/patient/fit statistics above.

---

## 4. National Dentex Labs (NDX) → SPEKTRA — nationaldentex.com / spektrahealth.com

**Sources:** NDX homepage + Crown & Bridge page, SPEKTRA splash CSS in page source, SPEKTRA launch announcement [6][7][12][13]. Social links present (Instagram `ndxlabs`, Facebook, LinkedIn) — **not audited**.

### What's real / observed
- **Two systems, one transition (the key V4 update).** The legacy NDX site is light-ground, catalogue-like: product thumbnail grid, "It's Easy to Submit Your Case" 3-step illustration set (Choose a Lab → Request a Welcome Kit → Send a Case), a partner video, and yellow CTAs (`btn-yellow`; chevron icons inline `color:#ffcf54`) [6][7]. On top of it sits an animated SPEKTRA transition splash: three legacy logos merge into one mark on a black `#0A0A0A` card with blue `#0080FF` accent, grey `#A5A9B4` body text, a mono 10.5px top-bar, and the tagline "REDEFINING ORAL HEALTH" letterspaced `0.24em` in **Special Gothic Condensed One**, headline in **Special Gothic Expanded One** (embedded `@font-face` verified in page source) [13]. The legacy site's own primary typeface remains **Unverified** — no name is asserted for it.
- **Photography style:** legacy = useful, plain catalogue. The hero is an interactive 360° spin of a denture with hotspot callouts ("High-impact Resin", "Highly Aesthetic", "Break-resistant Teeth", "Designed According to Anatomy for Accurate Fit") — precision argued by annotation, not by people [6]. Crown & Bridge is four thumbnails (Zirconia, Full Ceramic, Porcelain-Fused-to-Metal, Full Metal Crown) with truncated clinical-history blurbs [7]. No named-lab interior photography was verified on fetched pages.
- **Technology / precision / human expertise:** legacy positioning is network scale — "North America's largest network of advanced dental labs", FIND A LAB, and a portal login that lists dozens of named member labs [6]. That changed with the merger (announced 5 Oct 2026): Spectrum Killian + NDX + Open Implants unite as SPEKTRA around "engineered digital manufacturing", restorative work "engineered into a precise, repeatable science" through "documented, repeatable steps" (Spectrum Killian, California Centers of Excellence), NDX's local-lab reach, and Open Implants' FDA-registered components; the footer promise is to "pair engineered precision with a genuine, human partnership" [12]. Note the rhetorical move: from *scale* (legacy) to *repeatability + human partnership* (SPEKTRA) — the vocabulary a small premium brand can actually earn.

### Principles to adopt (Morvariz)
- Annotation-as-proof: hotspot/caption callouts that state what to notice (fit, material, anatomy) — directly adaptable to Morvariz case imagery captions.
- "Documented, repeatable steps" as a claim structure: precision shown as a written step sequence, not asserted as an adjective.
- Onboarding-as-education: welcome-kit/scan-quality support content that removes submission friction (NDX Education menu: iOS training, Lunch & Learn, video/document libraries [6]) — Morvariz bench-card/checklist territory.
- Transition lesson: if V4 changes Morvariz's look, change it systemically. NDX currently shows two full systems at once (light/yellow legacy + black/blue SPEKTRA); a small brand cannot afford that split-brain.

### Traps to avoid
- NDX/SPEKTRA/Spectrum Killian/Open Implants names and marks, the logo-merge artwork, "largest network" scale claims, member-lab lists, guarantee/welcome-kit wording, and product thumbnails/blurbs [6][7][12].
- Borrowing the mass-market signals (all-yellow CTAs, network finder) that would contradict a small premium Persian-first brand — Morvariz has named people and one real bench, not a network.

---

## 5. Modern Dental Group — moderndentalgp.com + moderndentalusa.com

**Sources:** group Products & Services and Profile pages; USA homepage and Digital Processing Center page [8][9][10][11]. Social links present (Instagram `moderndentalusa`, X, Facebook, LinkedIn) — **not audited**. Domain caution from V3 stands: `moderndentalgroup.com` is an unrelated Erie, PA practice site and is **not** used here; the lab group is Modern Dental Group Limited (HKEX: 3600) via moderndentalgp.com / moderndentalusa.com [8][9].

### What's real / observed
- **Photography style — two registers.** Group site: investor-relations austerity — full-width section banners (`section1_banner.jpg`, `section2_banner.jpg`) over dense prose; the "photography" is essentially corporate signage [8][10]. USA site: the opposite — a promo banner carousel leads the homepage (ZenSplint™, TrioClear™ "Let Your Smile Shine", ZiRneer, EVO Fusion, milled denture, Digital Support Services, seasonal closure) [9]. Below it, four solution tiles (Implants / Crown & Bridge / Full-Arch / Sleep) and icon-row photography. The one verified manufacturing image set is on the Digital Processing Center page: a milling-machine photograph (alt: "Dental milling machine.") and a Michigan facility photo collage [11]. Bench/hands imagery on the USA homepage exists by filename (`handworking1.png`, `digtal-picture.jpg`) but its photographic content is **Unverified** from text fetch and is not described further here.
- **Typography:** **Unverified**. No brand typeface standard is asserted for group or USA properties in this pass (V3 recorded a Fira Sans stylesheet reference on the group Products page; carried forward as unverified only).
- **Colour restraint:** the USA wordmark is black (logo filename `_MDN_USA_Logo_Black@4x.png`) [9]; homepage colourfulness comes from the promo banners themselves, i.e. restraint is low *by design* at the top and tighter in the tile/icon sections. No hexes are asserted for Modern in this report.
- **Technology / precision / human expertise:** the Digital Processing Center page is the clearest statement: a named, sized place ("technologically advanced 20,000-square-foot production center"), a six-item capability list — CAD/CAM Design, Cutting-Edge Milling Systems, Treatment Planning/Consultation, Digital Printing, Digital Quality Control, Electronic Tracking — and the human wrap ("our exceptional team… to support and guide you through every step of the fabrication process") [11]. Homepage compresses this into a Quality / Precision / Scale / Support icon row under "High Quality. Fewer Remakes. Higher Case Acceptance." [9]. At group level, precision is organisational: >40 production facilities, >80 service centres, >35,000 customers, and a long subsidiary table (incl. 2025 acquisitions Hexa Ceram and Digital Sleep Design; MicroDental's 21 US labs) [10]. Testimonials under "Proven Results" are first-name + state only ("Dr. Holley, AZ") — thinner attribution than Glidewell/Dandy's full-name + practice pattern [9].

### Principles to adopt (Morvariz)
- Tangible capability list, six items max, each a noun a clinician can verify (design, milling/printing, QC, tracking) — Morvariz's true list only, in Persian-first wording with Latin terms as labels where the lab actually uses them.
- Named-and-sized place: one real facility page with machine/bench photography and plain alt text ("Dental milling machine." is the right register).
- Fixed/removable/other-devices taxonomy for service pages; Quality/Precision/Scale/Support *slot structure* as a checklist for what Morvariz must be able to evidence before using a slot — with Morvariz's own words filling it.

### Traps to avoid
- Promo-carousel homepage identity (seasonal/product banners stacked above the promise) — it reads as a storefront, the opposite of premium restraint, and it ages in weeks.
- All Modern trade/product names (TrioClear™, Ecodont™, ZiRneer, ZenSplint™, EVO Fusion, iVotion, "Your Restorative Edge™"), facility/customer counts, centre lists, banner artwork and the thin-attribution testimonials [8][9][10][11].
- Generic superlatives ("state-of-the-art", "most sophisticated", "build your legacy") without a footnoted fact attached — Modern gets away with them at 40-facility scale; Morvariz will be read as inflating.

---

## 6. Cross-benchmark synthesis (what the four agree on)

1. **Monochrome base + one rationed accent.** White/slate (Glidewell `#334155`/`#EA0029`), teal/citron tokens (Dandy), light + yellow (legacy NDX), black wordmark + banner colour (Modern USA). In every case the *product photography* supplies the colour; the UI mostly doesn't.
2. **Three type voices, never four:** a display/headline sans, a neutral text sans, and a mono (or mono-like) meta voice for eyebrows, numbers and footnotes. Glidewell is now the verified exemplar [2]; Dandy's bagoss + Inter pairing points the same way [5].
3. **The workflow strip is the spine.** Glidewell 3 steps [1], Dandy 7 steps [4], NDX 3 steps [6] — same verbs, same order, everywhere the brand appears. Repetition, not novelty, is the point.
4. **A human verb sits inside the technology chain.** "A technician approves it" [1]; DESIGN & APPROVE + 360° QUALITY CHECK [4]; "guide you through every step" [11]; "human-first partnership" [12]. None of the four sells unsupervised automation.
5. **Precision is shown as place + steps + footnotes**, not adjectives: named labs (Provo/Dallas [4]; Michigan centre [11]), documented step lists [11][12], and at least one fully footnoted metric (Dandy [4]) and dated credential (Glidewell [2]).
6. **Education is a retention system, not a blog:** Glidewell's seven-door hub [2], Dandy's Learning Center + case films [3][4], NDX's training/support libraries [6], Modern's World Dental Academy/webinars [9] — magazine/editorial, live, on-demand and support doors kept distinct.

---

## 7. Ten concrete V4 design rules for Morvariz (derived from the benchmark)

1. **One accent, spent only on actions.** Base = ink/paper neutrals (≥85% of any canvas); the single Morvariz accent appears only on CTAs, step numbers and the active state — never on body text, backgrounds or decoration. *Check:* in any exported slide/page, count accent-coloured elements; if it isn't a button, a number or an eyebrow, recolour it. (Glidewell's `#EA0029` rationing [2]; Dandy's citron-on-teal [4].)
2. **Three type voices, Persian-first.** Display (headlines), text (body), mono/meta (eyebrows, `— 01` numbering, footnotes, Latin labels). The Persian display/text faces must be chosen for fa glyph quality first; Latin display/mono faces are for Latin strings only and must never fake Persian. *Check:* any Latin eyebrow set in the fa display face, or any fa headline in a Latin face, fails QA. (Glidewell's verified Sora/Inter/mono split [2].)
3. **Fixed eyebrow grammar.** Every section/slide opens with the same mono eyebrow pattern — `— LABEL` or `— 01` — letterspaced, same size, same position. Vary the evidence, never the furniture. *Check:* cover the content; the eyebrows alone must read as one system. (Glidewell [1][2].)
4. **One isolated product image per indication, clinically captioned.** Clean ground, object centred, caption = material + indication + what to notice (fit/gradient/margin). No smile-stock, no lifestyle scenes. *Check:* caption answers "what am I looking at, and what proves it?" (Dandy tiles [4]; NDX hotspot/product thumbnails [6][7].)
5. **Show the real place once, properly.** One named Morvariz bench/lab sequence — machine, hands working, QC bench — with plain factual captions and alt text. No stock factory, no competitor interior, no AI "lab". *Check:* a clinician could find the room from the caption (city/room/bench). (Dandy Provo/Dallas [4]; Modern Michigan mill photo [11].)
6. **Name the human approval in every workflow visual.** Any AI/CAD step is drawn with its human verb attached — approve / review / check — and the person-role named. AI is never shown unsupervised. *Check:* delete the human verb from a draft; if the slide still "works", the slide is wrong. (Glidewell [1]; Dandy [4].)
7. **One workflow strip, verbatim everywhere.** Morvariz's true end-to-end steps, same words, same order, on site, slides and decks — repeated, not reinvented per asset. *Check:* grep production files; any paraphrase variant of a step verb is a defect. (Dandy 7-step [4]; Glidewell 3-step [1]; NDX 3-step [6].)
8. **Footnote every number and credential.** Definition + denominator + date window (+ interval where relevant; provider ID + validity window for credentials). Reconcile homepage vs. detail-page figures before publish; unfootnotable numbers are cut, not rounded. *Check:* every digit on the page traces to a footnote on the same page. (Dandy first-fit footnote [4]; Glidewell PACE line [2]; Dandy 98%/94% inconsistency as the cautionary case [3][4].)
9. **Small-brand scale honesty.** Replace network/employee/customer counts with provenance: named people, one named place, per-case step evidence. Never rent a scale structure (lab finder, facility counts, "largest…") that requires numbers Morvariz doesn't have. *Check:* every scale-flavoured claim survives the question "where exactly, and who?" (NDX legacy scale [6] vs. SPEKTRA repeatability language [12]; Modern subsidiary table [10].)
10. **Dark sections and offers are rationed furniture.** At most one dark "inside the lab" surface per story/page (system-level, not per-slide), and no promo/banner carousel above the promise — offers live in secondary slots. Any synthetic/AI-assisted visual is labelled on-slide. *Check:* first screen = promise + proof image; count dark slides (≤1) and banner promos (0 above the fold). (Dandy teal system [4]; SPEKTRA black overlay as a *launch* device, not a template [13]; Modern USA carousel as the anti-pattern [9].)

---

## 8. Explicit non-copyables (all four brands)

Morvariz must not reproduce, trace or closely paraphrase as its own: any logo/wordmark (Glidewell, Dandy, NDX, SPEKTRA™, Spectrum Killian, Open Implants, Modern Dental Group/Laboratory/USA and its subsidiary brands); product/line names (BruxZir®, glidewell.io™, FastMill.io, DANTE™, Polychromatic Shade™, Dandy Fusion™, Perfect Fit Guarantee™, TrioClear™, Ecodont™, ZiRneer, ZenSplint™, EVO Fusion, iVotion, "Your Restorative Edge™"); photography, renders, video stills, banners, icons and illustrations (including lab interiors, scanner-in-use shots, product tiles, the SPEKTRA merge artwork, Modern USA promo banners); statistics and scale claims (Glidewell employment/case/patent counts, Dandy practice/patient/fit/CapEx figures, NDX network claims, Modern facility/customer counts); people (testimonials, instructor/doctor portraits and names as Morvariz endorsements); offer mechanics (free-scanner placement, no-charge implant credits, guarantee/remake/lifetime-warranty wording, welcome-kit contents, pricing tiers); and editorial assets (magazine/course/eBook titles and artwork, workflow-step copy). Commercially licensed typefaces observed (e.g. bagoss, Special Gothic) must not be copied into Morvariz's system. **General rule: structure, sequencing, footnoting and labelling transfer; assets, names, numbers, people and promises do not.**

---

## 9. Method, limits & unverified register

- **Method:** direct fetch of the official public pages listed in Sources on 27 Dec 2026 (markdown/text extraction for content; HTML/CSS fetch where typography/colour tokens are cited). No assets downloaded; no portal login; no social-media audit.
- **This pass supersedes V3 where they conflict:** Glidewell type roles (now verified [2]); SPEKTRA merger date and positioning (now dated/sourced [12]); Modern group scale figures and subsidiary table (refreshed [10]); Dandy first-fit window (rolled to Sep 2025–Jul 2026 [4]). V3's 3Shape/Ivoclar sections are not re-verified in V4 and are not relied on for any rule above except where explicitly framed as V3 carryover in the previous file.
- **Unverified register:** Dandy exact colour hexes and bagoss pixel role [4][5]; NDX legacy primary typeface [6]; Modern Dental typeface standard and homepage handworking-image content [9]; Glidewell/NDX specific factory-interior photography on fetched pages; SPEKTRA splash-to-site design migration timeline beyond the announcement [12][13].
- **Fetch note:** `moderndentalgp.com` root returned no content in this pass; group findings use its canonical `/en/…php` pages [8][10]. All live marketing surfaces carry currency risk — re-verify any structural borrowing against the live page at production time; never carry over a borrowed fact.

---

## Sources

[1] Glidewell Dental homepage — positioning, eyebrows/`— 01…04`, HOW IT WORKS human-approval steps, category card images, scale stats: https://glidewelldental.com
[2] Glidewell Education Hub + public base CSS — seven-route education taxonomy, PACE Provider ID# 216789 (3/1/2024–2/29/2028); Sora display/headings, Inter body (`#334155`), IBM Plex Mono eyebrow (`letter-spacing:.18em`), `#EA0029` accent: https://glidewelldental.com/education · https://glidewelldental.com/etc.clientlibs/gdl/clientlibs/clientlib-base.lc-e6177a8a6ba5da1224952d8225bc7bc4-lc.min.css
[3] Dandy homepage — "Dentistry without compromise", healthcare pillars, Learning Center routes, doctor headshots, homepage first-fit figure: https://meetdandy.com
[4] Dandy Labs page — lab-interior video, Provo UT / Dallas TX, per-indication product tiles, old/new-way table, 7-step workflow strip, first-fit footnote (1,490,009 cases, 1 Sep 2025–27 Jul 2026, ±0.3): https://meetdandy.com/labs
[5] Dandy public CSS — bagoss 400/500 + Inter variable 100–900 `@font-face`: https://meetdandy.com/_next/static/immutable/chunks/12y2j5z_h8azd.css
[6] National Dentex homepage — network positioning, 360° hotspot hero, 3-step submission, `btn-yellow` CTAs, `#FFCF54` chevrons, SPEKTRA transition splash: https://www.nationaldentex.com
[7] NDX Crown & Bridge page — product thumbnail catalogue (Zirconia / Full Ceramic / PFM / Full Metal): https://www.nationaldentex.com/products/crown-bridge
[8] Modern Dental Group Limited — Products & Services (fixed/removable/other; TrioClear™; Ecodont™; facilities statement), EN/繁/简 IR structure: https://www.moderndentalgp.com/en/bus_overview.php
[9] Modern Dental Laboratory USA homepage — promo banner carousel, Quality/Precision/Scale/Support row, centre list, "Your Restorative Edge™", testimonials: https://moderndentalusa.com
[10] Modern Dental Group profile — >80 service centres, >35,000 customers, >40 production facilities, subsidiary/brand table: https://www.moderndentalgp.com/en/about_profile_2.php
[11] Modern Dental USA Digital Processing Center — 20,000 sq ft centre, milling-machine photo, Michigan collage, six-item capability list: https://moderndentalusa.com/about-us/modern-digital-processing-center
[12] SPEKTRA launch announcement — Spectrum Killian + NDX + Open Implants unite; "documented, repeatable steps"; "human-first partnership" (5 Oct 2026): https://spektrahealth.com/Spectrum-Killian-and-National-Dentex-Labs-Join-Forces-Under-Spektra/
[13] NDX page source — SPEKTRA splash CSS: Special Gothic family, `#0A0A0A` ground, `#0080FF` accent, `#A5A9B4` text (via https://www.nationaldentex.com)
