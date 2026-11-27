# Landing Copy Inventory

Every public string on `/` mapped to its i18n key(s), placement, and claim
status (registry IDs in FEATURE_CLAIMS_REGISTRY.md). No hardcoded user-facing
strings: all copy below is dictionary-backed (verified by check-i18n audit).
E2E-pinned strings are marked; changing them requires updating the test with a
recorded reason.

## Header / nav (all locales, RTL/LTR verified)

`appName`, `navPlatform|navJourney|navWorkflow|navTour|navStudio|navAi|navIntegrations|navSecurity`, `more`, `login`, `walkthrough`(=register), `close`, `siteNav` — status: navigational, no factual claim. Pinned: More-menu behavior, sign-in/register hrefs.

## Hero

`heroBadge`, `heroTitle` ("operating system…", PINNED by e2e — keep exact), `heroSub` (mechanism list), `heroCtaPrimary` → `/register`, `heroCtaSecondary` → `/login`, `heroNote` (no-demo-data honesty), `heroChipCase`/`heroChipQc` (demo chips, synthetic by design), `hero3dLabel` (canvas label), `heroEyebrow`. Claims: C-CASE-01/02, C-PROD-01 (registry). No metrics invented.

## Product proof (demo board, section 2)

`demoBadge` ("Demo preview", PINNED), `demoCase` ("Case C-2026-0142", PINNED exact), `demoInProduction`, `demoToday`, `clinic`, `dueDate`, `tooth`, `material`, `shade`, `files`, `history`, `step{1..4}Title/Body`, `sc3Title` (viewport label). All synthetic labels present. Status: illustrative sample (C-STU-02).

## Problems / pillars / how-it-works

`probEyebrow/probTitle/probSub/prob{1..4}Title/Body` (pain hypotheses, no invented research); `pillarsTitle/Sub`, `pillarLabTitle/Body`, `pillarDigitalTitle/Body`; `howTitle/Sub`, `step{1..4}Title/Body`, `readMore`. Claims: C-CASE-01, C-PROD-01, C-FILE-01 (registry).

## Journey (8 steps, honest statuses)

`journeyEyebrow/Title/Sub`, `journeyCanvasNote`, `j{1..8}Title/Body`, `liveBadge/partialBadge/plannedBadge` (j8 = partial). Step 7 = C-STU-01 measurement claim (two surface points → persisted distance). 3D: ArchViewport marker rides the real sample arch.

## Showcases / tour

`scEyebrow/Title/Sub`, `sc{1..4}Title/Body` (sc3Body = C-FILE-01/02/03 + C-STU-01; PLY wording updated 2026-10-24), `tourEyebrow/Title/Sub`, `tourOpen`, `tour{1..6}Title/Body`. E2E pins tour tab behavior + Studio tab copy.

## Studio showcase

`navStudio`, `studioShowTitle` (PINNED heading), `studioShowSub` (sample honesty), presets (`iso/front/…` literal, non-lexical), `fit`, `wire`, `triangles`, `sampleNote` (PINNED exact), `sampleCredit` (CC-BY-SA attribution link), kind labels, jaw filters. Claims: C-STU-01/02/03, C-FILE-01/02/03.

## Integrations / AI / outcomes / roles / security

`intTitle/Sub/intAvailable/intImport/intPlanned/intNote` (intNote PLY wording updated 2026-10-24; table PLY row → Available), `aiEyebrow/Title/Sub`, `aiRulesTitle/Body` (C-AI-01, "not a language model"), `aiPreviewBadge`, `aiNoProvider`, `aiC{1..3}Title/Body` (concept-only), `aiNote`, `outTitle/Sub`, `out{1..3}Title/Body`, `rolesEyebrow/Title/Sub`, `role{1..5}Title/Body` (+ planned pin), `secTitle/Sub`, `sec{1..3}Title/Body` (C-AUTH-02/C-SEC-01, no cert claims).

## FAQ (PINNED Q1 accordion behavior; JSON-LD mirrors verbatim)

`faqTitle`, `faq{1..5}Q/A` — answers deny/qualify: CAD (C-GLB-01 NOT_SUPPORTED), portal (PLANNED), AI (concept), certs (never claimed).

## CTA / footer

`ctaTitle/Sub`, `ctaButton` (→/register), `heroCtaSecondary` (→/login), `footerTagline`, `footerNote`, `navLinks` (real anchors only), `LanguageSelect` labels.

## Metadata / SEO (code, not dictionary-visible)

`<title>` + meta description + OG tags + JSON-LD (SoftwareApplication, no offers/ratings; FAQPage from visible faqs) set per locale by `SeoHead` from `heroTitle/heroSub/faqTitle/faq{1..5}Q/A`, `appName`. No new dictionary keys were needed.
