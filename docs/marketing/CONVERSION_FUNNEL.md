# Conversion Funnel — Morvariz public site

No third-party tracking SDK is installed and no visitor data leaves the
browser for analytics (verified: no analytics dependency in package.json).
The funnel below is a measurement *plan* plus the in-product paths that exist
today. No conversion lift is claimed (no before/after data).

## Primary conversion: account registration

- Path: any "Get started / Create account" CTA → `/register` → email
  confirmation → new organization → command center (Home) → intake wizard.
- Definition of done: organization exists AND at least one case is created.
  Registration alone is not a converted lab.
- CTA label rule: the button must say what happens ("Create account"), never
  "Book a demo", "Talk to sales", "Start free trial" — none of those flows
  exist. No sales email/phone invented anywhere.

## Secondary path: evaluate without signing up

- Path: hero secondary CTA → in-page product tour / Studio showcase / FAQ →
  journey section → footer register link.
- Definition of done: visitor reaches the Studio showcase or tour tabs and
  interacts (tab switch, preset click, tooth select). Measurable only with
  first-party instrumentation (not implemented — planned, privacy-preserving).

## Engagement events worth measuring (when instrumented)

- Preset/wireframe/tooth-select in the Studio showcase (viewer comprehension).
- Tour tab switches per chapter (which questions matter).
- Journey step selection (which workflow stage draws attention).
- FAQ opens (objection frequency; content-only, no PII).
- Language switches (audience mix fa/en/ar/de).
- CTA clicks by section (header vs hero vs roles vs closing).

## Error events that matter

- WebGL unavailable → fallback shown (must stay conversion-capable).
- Sample asset fetch failure → honest fallback panel (already implemented).
- Registration validation/transport failures → user can recover (existing).

## Privacy constraints (binding)

- No email, credential, patient identifier, case content, or file bytes in any
  analytics payload — even first-party.
- No cross-site tracking, no fingerprinting, no third-party SDK without a
  documented legal basis and opt-in. Current state: none installed, none
  planned in this task.

## Instrumentation status

NOT IMPLEMENTED. This document is the plan. Adding event logging requires:
first-party only, no PII, documented retention, and a test proving no patient
data leaves the browser. Until then, conversion is evaluated qualitatively
(support questions, signup completions in-app).
